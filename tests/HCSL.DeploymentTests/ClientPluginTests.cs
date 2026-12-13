using System.Security.Cryptography;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Storage;

internal static class ClientPluginTests
{
    internal static async Task Run()
    {
        if (!OperatingSystem.IsWindows()) { Console.WriteLine("SKIP client plugins: Windows required"); return; }
        var root = Path.Combine(Path.GetTempPath(), "hcsl-client-plugins-" + Guid.NewGuid().ToString("N"));
        var workspace = new WorkspaceRequest(Path.Combine(root, "settings"), Path.Combine(root, "data"), Path.Combine(root, "library"));
        string Source(string relative, string value)
        {
            var file = Path.Combine(root, "steam", "game", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, value); return file;
        }
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        try
        {
            var exe = Source("bin/win64/cs2.exe", "fixture executable");
            Source("csgo/maps/de_dust2.vpk", "fixture archive");
            Source("csgo/cfg/autoexec.cfg", "fixture cfg");
            var info = Source("csgo/gameinfo.gi", "GameInfo\n{\n FileSystem\n {\n SearchPaths\n {\n Game csgo\n }\n }\n}\n");
            var originals = Directory.GetFiles(Path.Combine(root, "steam"), "*", SearchOption.AllDirectories)
                .ToDictionary(f => f, f => SHA256.HashData(File.ReadAllBytes(f)));
            var store = new LocalInstanceStore();
            var entry = store.Execute(workspace, new(InstanceAction.Create, Name: "Client", ClientExecutable: exe)).Instances.Single();
            var definition = entry.Definition!;
            var instance = LocalInstanceStore.ResolveInstanceDirectory(Path.Combine(workspace.DataRoot!, "instances"), entry.Id);
            var preset = LocalInstanceStore.ResolvePresetDirectory(instance, definition.SelectedPresetId);
            var plugins = new LocalPluginStore();
            void Package(string id, string version, string relative, string text)
            {
                var package = Path.Combine(workspace.LibraryRoot!, "plugin-packages", id, version);
                var file = Path.Combine(package, "files", relative);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text);
                File.WriteAllText(Path.Combine(package, "plugin.json"), $$"""{"FormatVersion":1,"Id":"{{id}}","Name":"{{id}}","Version":"{{version}}"}""");
            }
            void Select(params PluginSelection[] selection)
            {
                var list = plugins.Execute(workspace, new(PluginAction.List, entry.Id, definition.SelectedPresetId));
                plugins.Execute(workspace, new(PluginAction.Save, entry.Id, definition.SelectedPresetId, definition.Revision, list.Hash, selection));
            }
            Package("metamod", "1", "csgo/addons/metamod/bin/win64/server.dll", "loader");
            Package("example", "1", "csgo/addons/example/plugin.dll", "v1");
            Package("example", "2", "csgo/addons/example/plugin.dll", "v2");
            Select(new("metamod", "1"), new("example", "1"));
            var runtime = new WindowsServerRuntime();
            var plan = await runtime.PlanDeploymentAsync(workspace, entry.Id);
            Check(plan.PluginSetHash is not null, "Preview omitted plugins.");
            var receipt = await runtime.DeployAsync(workspace, entry.Id);
            var target = plan.RuntimePath;
            var pluginFile = Path.Combine(target, "game/csgo/addons/example/plugin.dll");
            Check(File.ReadAllText(pluginFile) == "v1" && receipt.PluginSetHash == plan.PluginSetHash, "Initial plugin deployment failed.");
            var addonsRoot = Path.Combine(target, "game/csgo/addons");
            Check(receipt.PersistentMappings.Single(m => m.RuntimePath == "game/csgo/addons").Kind == DeploymentMappingKind.Materialized &&
                new DirectoryInfo(addonsRoot).LinkTarget is null, "Client addons must be materialized in the runtime.");
            Check(File.ReadAllText(Path.Combine(target, "game/csgo/gameinfo.gi")).Contains("Game\tcsgo/addons/metamod"), "Client loader path was not generated.");
            var clientMarker = Path.Combine(target, ".hcsl-client-runtime.json");
            var clientReceipt = DeploymentFiles.Read<WindowsServerRuntime.WindowsClientDeploymentReceipt>(clientMarker);
            Directory.Delete(addonsRoot, recursive: true);
            Directory.CreateSymbolicLink(addonsRoot, Path.Combine(preset, "addons"));
            var legacyMappings = clientReceipt.PluginMappings!.Select(m => m.RuntimePath == "game/csgo/addons"
                ? m with { Kind = DeploymentMappingKind.Link } : m).ToArray();
            DeploymentFiles.AtomicJson(clientMarker, clientReceipt with { PluginMappings = legacyMappings });
            await runtime.DeployAsync(workspace, entry.Id);
            clientReceipt = DeploymentFiles.Read<WindowsServerRuntime.WindowsClientDeploymentReceipt>(clientMarker);
            Check(clientReceipt.PluginMappings!.Single(m => m.RuntimePath == "game/csgo/addons").Kind == DeploymentMappingKind.Materialized &&
                new DirectoryInfo(addonsRoot).LinkTarget is null && File.ReadAllText(pluginFile) == "v1",
                "Legacy client addons link did not migrate to a materialized runtime.");
            Check((await runtime.PlanDeploymentAsync(workspace, entry.Id)).PluginSetHash == receipt.PluginSetHash, "Existing runtime cannot be previewed.");
            Select(new("metamod", "1"), new("example", "2"));
            try
            {
                await runtime.RunAsync(workspace, Guid.NewGuid(), new(entry.Id), new Progress<ServerRuntimeEvent>(), CancellationToken.None);
                throw new Exception("Stale plugins were allowed to start.");
            }
            catch (ServerException error) when (error.Code == "HCSL-SERVER-DEPLOY") { }
            await runtime.DeployAsync(workspace, entry.Id);
            Check(File.ReadAllText(pluginFile) == "v2", "Plugin upgrade failed.");
            // Fail after persistent plugin writes, before the staged runtime is published.
            var failureStage = Path.Combine(root, "failed");
            Directory.CreateDirectory(Path.Combine(failureStage, "game/csgo"));
            File.Copy(info, Path.Combine(failureStage, "game/csgo/gameinfo.gi"));
            Select(new("metamod", "1"), new("example", "1"));
            using (new RuntimeDeploymentService.ClientPluginDeployment(failureStage, target, preset, workspace.LibraryRoot!, instance, null))
                Check(File.ReadAllText(Path.Combine(preset, "addons/example/plugin.dll")) == "v1", "Fixture did not apply plugin transaction.");
            Check(File.ReadAllText(Path.Combine(preset, "addons/example/plugin.dll")) == "v2" && File.ReadAllText(pluginFile) == "v2", "Rollback did not preserve previous files.");
            Select();
            await runtime.DeployAsync(workspace, entry.Id);
            Check(!File.Exists(pluginFile) && File.ReadAllText(Path.Combine(target, "game/csgo/gameinfo.gi")) == File.ReadAllText(info), "Disabling plugins left loader paths or files.");
            Package("swiftlys2", "1", "csgo/addons/swiftlys2/bin/win64/swiftlys2.dll", "swiftly loader");
            Package("swiftlys2", "1", "csgo/addons/swiftlys2/configs/settings.json", "default");
            Package("swift-plugin", "1", "csgo/addons/swiftlys2/plugins/Example/Example.dll", "swiftly plugin");
            Select(new("swiftlys2", "1"), new("swift-plugin", "1"));
            await runtime.DeployAsync(workspace, entry.Id);
            var settings = Path.Combine(target, "game/csgo/addons/swiftlys2/configs/settings.json");
            File.WriteAllText(settings, "user setting");
            await runtime.DeployAsync(workspace, entry.Id);
            Check(File.ReadAllText(settings) == "user setting" &&
                File.ReadAllText(Path.Combine(target, "game/csgo/addons/swiftlys2/plugins/Example/Example.dll")) == "swiftly plugin",
                "Swiftly persistent configs or managed plugins were lost.");
            Package("modsharp", "1", "sharp/bin/libmodsharp.dll", "modsharp loader");
            Package("modsharp", "1", "sharp/configs/settings.json", "default");
            Package("mod-plugin", "1", "sharp/modules/Example/Example.dll", "modsharp plugin");
            Select(new("modsharp", "1"), new("mod-plugin", "1"));
            await runtime.DeployAsync(workspace, entry.Id);
            Check(File.ReadAllText(Path.Combine(target, "game/sharp/modules/Example/Example.dll")) == "modsharp plugin",
                "ModSharp module route failed.");
            Select(new("swiftlys2", "1"), new("swift-plugin", "1"));
            await runtime.DeployAsync(workspace, entry.Id);
            Check(File.ReadAllText(settings) == "user setting", "Switching frameworks lost user settings.");
            var secondEntry = store.Execute(workspace, new(InstanceAction.CreatePreset, entry.Id, Revision: definition.Revision, Name: "Other")).Instances.Single();
            var other = secondEntry.Presets.Single(p => p.Name == "Other");
            var switched = store.Execute(workspace, new(InstanceAction.SelectPreset, entry.Id, other.Id, secondEntry.Definition!.Revision)).Instances.Single();
            var deployment = new RuntimeDeploymentService();
            deployment.Deploy(workspace, new(entry.Id));
            Check(!File.Exists(Path.Combine(target, "game/csgo/addons/swiftlys2/bin/win64/swiftlys2.dll")), "Preset switch retained another preset loader.");
            store.Execute(workspace, new(InstanceAction.SelectPreset, entry.Id, definition.SelectedPresetId, switched.Definition!.Revision));
            deployment.Deploy(workspace, new(entry.Id));
            Check(File.ReadAllText(settings) == "user setting", "Preset switching lost framework data.");
            var marker = Path.Combine(target, ".hcsl-client-runtime.json");
            var currentReceipt = DeploymentFiles.Read<WindowsServerRuntime.WindowsClientDeploymentReceipt>(marker);
            DeploymentFiles.AtomicJson(marker, currentReceipt with { PluginMappings = null, PluginSetHash = null, Framework = null });
            deployment.Deploy(workspace, new(entry.Id));
            Check(DeploymentFiles.Read<WindowsServerRuntime.WindowsClientDeploymentReceipt>(marker).PluginMappings is not null,
                "Legacy receipt did not upgrade during deployment.");
            var addonLink = Path.Combine(target, "game/csgo/addons/swiftlys2/configs");
            Directory.Delete(addonLink);
            Directory.CreateSymbolicLink(addonLink, Path.Combine(root, "steam/game/csgo/cfg"));
            try
            {
                await runtime.DeployAsync(workspace, entry.Id);
                throw new Exception("Tampered persistent link was accepted.");
            }
            catch (DeploymentException error) when (error.Code == "HCSL-DEPLOY-PATH") { }
            Directory.Delete(addonLink);
            Directory.CreateSymbolicLink(addonLink, Path.Combine(preset, "framework-data/swiftlys2/configs"));
            foreach (var original in originals)
                Check(original.Value.SequenceEqual(SHA256.HashData(File.ReadAllBytes(original.Key))), "Steam source changed: " + original.Key);
            Console.WriteLine("PASS client.plugins.preview-deploy-upgrade-disable-rollback-framework-persistence-source-isolation");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}

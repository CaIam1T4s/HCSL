using System.Security.Cryptography;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Storage;

internal static class WindowsSharedVpkTests
{
    public static void Run()
    {
        if (!OperatingSystem.IsWindows()) { Console.WriteLine("SKIP: Windows NTFS SharedVpk test"); return; }
        var temp = Path.GetFullPath(Environment.GetEnvironmentVariable("HCSL_DEPLOYMENT_TEST_ROOT") ?? Path.GetTempPath());
        if (new DriveInfo(Path.GetPathRoot(temp)!).DriveFormat != "NTFS")
        { Console.WriteLine("SKIP: SharedVpk test requires NTFS"); return; }
        var root = Path.Combine(temp, "hcsl-vpk-generation-test-" + Guid.NewGuid().ToString("N"));
        var game = Path.Combine(root, "server", "game");
        var relative = Path.Combine("csgo", "pak01_dir.vpk");
        var source = Path.Combine(game, relative);
        var a = Path.Combine(root, "runtime", "a", relative);
        var b = Path.Combine(root, "runtime", "b", relative);
        var staged = Path.Combine(root, "runtime", ".stage", relative);
        var store = new WindowsVpkGenerationStore(Path.Combine(root, "library"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.WriteAllText(source, "old VPK");
            var workshop = Path.Combine(game, "csgo", "maps", "workshop", "custom.vpk");
            Directory.CreateDirectory(Path.GetDirectoryName(workshop)!);
            File.WriteAllText(workshop, "not shared");
            Check(!store.HasPublishedBuild("100"), "fresh library had a published generation");
            var old = store.PublishVerifiedBuild("100", game);
            Check(store.HasPublishedBuild("100"), "old generation was not published");
            Check(!File.Exists(Path.Combine(old, "csgo", "maps", "workshop", "custom.vpk")), "Workshop file entered the generation");
            WindowsVpkGenerationStore.Link(old, relative, a);
            WindowsVpkGenerationStore.Link(old, relative, b);
            using var reader = new StreamReader(new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.Read));
            File.WriteAllText(source, "new VPK");
            Check(reader.ReadToEnd() == "old VPK" && File.ReadAllText(a) == "old VPK", "SteamCMD update mutated shared runtime bytes");
            Check(store.PublishVerifiedBuild("100", game) == old && File.ReadAllText(a) == "old VPK", "old generation was overwritten");
            var newer = store.PublishVerifiedBuild("101", game);
            WindowsVpkGenerationStore.Link(newer, relative, staged);
            Check(File.ReadAllText(staged) == "new VPK" && File.ReadAllText(b) == "old VPK", "generation switch affected the running old reference");
            try
            {
                WindowsVpkGenerationStore.Link(newer, relative, a);
                throw new Exception("hard link unexpectedly overwrote an existing file");
            }
            catch (DeploymentException error) when (error.Code == "HCSL-DEPLOY-VPK-LINK") { }
            Check(File.ReadAllText(a) == "old VPK", "failed link replaced the old runtime");
            Console.WriteLine("PASS Windows SharedVpk publishes independent generations, excludes Workshop, and never falls back on link failure");
            VerifyDeploymentTransaction(Path.Combine(root, "managed-fixture"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    private static void VerifyDeploymentTransaction(string root)
    {
        var workspace = new WorkspaceRequest(Path.Combine(root, "settings"), Path.Combine(root, "data"), Path.Combine(root, "library"));
        var instances = new LocalInstanceStore();
        var a = instances.Execute(workspace, new(InstanceAction.Create, Name: "A", GamePort: 27801)).Instances.Single();
        var b = instances.Execute(workspace, new(InstanceAction.Create, Name: "B", GamePort: 27802)).Instances.Single(instance => instance.Id != a.Id);
        const string map = "game/csgo/maps/de_dust2.vpk";
        var entry = Source("game/bin/win64/cs2.exe", "fixture executable; never launched");
        Source("game/csgo/steam.inf", "appid=730\n");
        Source("game/csgo/gameinfo.gi", "fixture gameinfo");
        Source("game/csgo/cfg/server.cfg", "hostname base\n");
        Build("100", "old data");
        var service = Service("100");
        var first = service.Plan(workspace, Options(a));
        Check(first.CopyMode == DeploymentCopyMode.SharedVpk && first.Scope == DeploymentScope.Full,
            "initial SharedVpk plan did not require full staging");
        // Deployments require directory symlinks for private CFG and logs, independent of the VPK link mode.
        var link = Path.Combine(root, "symlink-probe");
        try { Directory.CreateSymbolicLink(link, workspace.LibraryRoot); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Console.WriteLine("SKIP: Windows deployment transaction needs permission to create directory symlinks"); return; }
        Directory.Delete(link);
        var oldA = service.Deploy(workspace, Options(a));
        var second = service.Plan(workspace, Options(b));
        Check(second.MinimumLibraryFreeBytes < first.MinimumLibraryFreeBytes, "cached generation did not lower the preview space requirement");
        service.Deploy(workspace, Options(b));
        Check(oldA.CopyMode == DeploymentCopyMode.SharedVpk, "runtime receipt did not record SharedVpk");
        Build("101", "new data");
        using var bReader = new StreamReader(new FileStream(Runtime(b), FileMode.Open, FileAccess.Read, FileShare.Read));
        try
        {
            Service("101", phase => { if (phase == "PreviousMoved") throw new IOException("injected test interruption"); })
                .Deploy(workspace, Options(a));
            throw new Exception("expected interruption before publishing");
        }
        catch (IOException error) when (error.Message == "injected test interruption") { }
        Check(Service("101").Recover(workspace, a.Id).Contains("Previous", StringComparison.Ordinal), "recovery did not restore prior runtime");
        Check(File.ReadAllText(Runtime(a)) == "old data", "A rollback lost the old VPK");
        Service("101").Deploy(workspace, Options(a));
        Check(File.ReadAllText(Runtime(a)) == "new data" && bReader.ReadToEnd() == "old data",
            "A switching builds changed B's open VPK");
        Console.WriteLine("PASS Windows SharedVpk deployment previews reuse, restores A on interruption, and switches A without mutating B");

        DeploymentOptions Options(InstanceEntry instance) => new(instance.Id, DeploymentCopyMode.SharedVpk);
        string Runtime(InstanceEntry instance) => Path.Combine(HCSL.Infrastructure.Storage.LocalInstanceStore.ResolveRuntimeDirectory(Path.Combine(workspace.DataRoot, "instances"), Path.Combine(workspace.LibraryRoot, "runtime"), instance.Id), map);
        RuntimeDeploymentService Service(string build, Action<string>? checkpoint = null) => new(new(build,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry))), [], ["game/csgo/gameinfo.gi", "game/csgo/steam.inf"]), checkpoint);
        string Source(string relative, string content)
        {
            var path = Path.Combine(workspace.LibraryRoot, "server", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }
        void Build(string version, string content)
        {
            Source(map, content);
            Source("steamapps/appmanifest_730.acf", $"\"appid\" \"730\" \"StateFlags\" \"4\" \"buildid\" \"{version}\"");
            File.WriteAllText(Path.Combine(workspace.LibraryRoot, ".hcsl", "cs2-install.json"),
                $$"""{"FormatVersion":1,"AppId":730,"Status":"Ready","BuildId":"{{version}}"}""");
        }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}

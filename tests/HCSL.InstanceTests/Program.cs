using System.Text.Json;
using HCSL.Core;
using HCSL.Infrastructure.Storage;
using HCSL.Application.Abstractions;
var root = Path.Combine(Path.GetTempPath(), "hcsl-instances-" + Guid.NewGuid().ToString("N"));
var workspace = new WorkspaceRequest(Path.Combine(root, "settings"), Path.Combine(root, "data"), Path.Combine(root, "library"));
var store = new LocalInstanceStore(); int count = 0;
InstanceCatalog Run(InstanceCommand c) => store.Execute(workspace, c);
string eDirectory(Guid id) => LocalInstanceStore.ResolveInstanceDirectory(Path.Combine(workspace.DataRoot, "instances"), id);
InstanceEntry Entry() => Run(new(InstanceAction.List)).Instances.Single();
void Check(bool value, string message) { if (!value) throw new Exception(message); }
void Test(string name, Action action) { action(); Console.WriteLine("PASS " + name); count++; }
void Reject(string code, Action action)
{
    try { action(); throw new Exception("Expected " + code); }
    catch (InstanceException e) when (e.Code == code) { }
}
try
{
    if (args is ["--only", "client-cfg-copy"])
    {
        var sourceCfg = Path.Combine(root, "source", "game", "csgo", "cfg");
        var runtime = Path.Combine(root, "instance", "runtime");
        Directory.CreateDirectory(sourceCfg);
        Directory.CreateDirectory(Path.Combine(runtime, "game", "csgo", "cfg"));
        File.WriteAllText(Path.Combine(sourceCfg, "autoexec.cfg"), "sv_cheats 0\n");
        File.WriteAllText(Path.Combine(runtime, "game", "csgo", "cfg", "old.cfg"), "old");
        WindowsClientCfg.Publish(sourceCfg, runtime);
        Check(File.ReadAllText(Path.Combine(sourceCfg, "autoexec.cfg")) == "sv_cheats 0\n" &&
            File.ReadAllText(Path.Combine(runtime, "game", "csgo", "cfg", "autoexec.cfg")) == "sv_cheats 0\n" &&
            !File.Exists(Path.Combine(runtime, "game", "csgo", "cfg", "old.cfg")),
            "client CFG publication must copy the preset independently and replace the runtime CFG tree atomically");
        Console.WriteLine("PASS Windows client CFG copy is isolated from its source and replaces the runtime CFG tree");
        return 0;
    }

    if (args is ["--only", "instance-lock"])
    {
        using var lease = new LocalWorkspaceManager().Acquire(workspace);
        var otherWorkspace = new WorkspaceRequest(Path.Combine(root, "other-settings"), Path.Combine(root, "other-data"), workspace.LibraryRoot);
        var otherStore = new LocalInstanceStore();
        var other = otherStore.Execute(otherWorkspace, new(InstanceAction.Create, Name: "Other library", GamePort: 27018)).Instances.Single();
        Check(other.Definition is not null, "a new library sharing the active content root should initialize and create independently");
        var first = Run(new(InstanceAction.Create, Name: "Practice", GamePort: 27015)).Instances.Single();
        var unrelatedId = Guid.Empty;
        using (LocalWorkspaceManager.AcquireInstanceUnderIndex(workspace.DataRoot, first.Id))
        {
            try
            {
                Run(new(InstanceAction.Update, first.Id, Revision: first.Definition!.Revision, Name: "Locked"));
                throw new Exception("instance lease did not exclude mutation");
            }
            catch (WorkspaceException error) when (error.Code == "HCSL-LOCK") { }
            var unrelated = Run(new(InstanceAction.Create, Name: "Other", GamePort: 27016)).Instances.Single(item => item.Id != first.Id);
            Check(unrelated.Definition is not null, "an unrelated instance should remain creatable while one instance is leased");
            unrelatedId = unrelated.Id;
        }
        var unrelatedEntry = Run(new(InstanceAction.List)).Instances.Single(item => item.Id == unrelatedId);
        Run(new(InstanceAction.Delete, unrelatedId, Revision: unrelatedEntry.Definition!.Revision));
        Check(Run(new(InstanceAction.List)).Instances.Single().Id == first.Id, "deleting an unrelated instance must preserve the active workspace contents");
        Console.WriteLine("PASS instance catalog lock permits unrelated create and delete during a shared workspace lease");
        return 0;
    }

    if (args is ["--only", "delete-instance"])
    {
        var first = Run(new(InstanceAction.Create, Name: "Practice")).Instances.Single();
        var sibling = Run(new(InstanceAction.Create, Name: "Keep", GamePort: 27016)).Instances.Single(e => e.Id != first.Id);
        var instance = eDirectory(first.Id);
        var runtime = Path.Combine(instance, "runtime");
        Directory.CreateDirectory(runtime);
        var marker = Path.Combine(runtime, ".hcsl-running.json");
        File.WriteAllText(marker, "fixture");
        var delete = new InstanceCommand(InstanceAction.Delete, first.Id, Revision: first.Definition!.Revision);
        Reject("HCSL-INSTANCE-RUNNING", () => Run(delete));
        Reject("HCSL-INSTANCE-RUNNING", () => Run(new(InstanceAction.Update, first.Id, Revision: first.Definition!.Revision, Name: "Practice 2")));
        File.Delete(marker);
        Run(delete);
        Check(!Directory.Exists(instance) && Entry().Id == sibling.Id && Directory.Exists(eDirectory(sibling.Id)),
            "delete must remove only the target instance and its runtime");
        Console.WriteLine("PASS permanent instance deletion preserves sibling and rejects a marked runtime");
        return 0;
    }
    if (args is ["--only", "named-directory"])
    {
        var first = Run(new(InstanceAction.Create, Name: "Practice")).Instances.Single();
        var instances = Path.Combine(workspace.DataRoot, "instances");
        var legacy = Path.Combine(instances, first.Id.ToString("D"));
        var named = Path.Combine(instances, "Practice");
        Check(Directory.Exists(named) && !Directory.Exists(legacy), "new instance should use its name on disk");
        Run(new(InstanceAction.Update, first.Id, Revision: first.Definition!.Revision, Name: "Scrim"));
        Check(!Directory.Exists(named), "rename should move the instance directory");
        named = Path.Combine(instances, "Scrim");
        Check(Entry().Id == first.Id && LocalInstanceStore.ResolveInstanceDirectory(instances, first.Id) == named,
            "named directory must retain the stable instance identity");
        Check(LocalInstanceStore.ResolveRuntimeDirectory(instances, Path.Combine(workspace.LibraryRoot, "runtime"), first.Id) ==
            Path.Combine(named, "runtime"), "named instance runtime must be inside the instance directory");
        Directory.CreateDirectory(legacy);
        Check(Entry().Error == "HCSL-INSTANCE-ID-CONFLICT", "duplicate identity must not select an arbitrary directory");
        Reject("HCSL-INSTANCE-ID-CONFLICT", () => LocalInstanceStore.ResolveInstanceDirectory(instances, first.Id));
        Console.WriteLine("PASS named directory lookup and duplicate identity protection");
        return 0;
    }
    if (args is ["--only", "unique-instance-name"])
    {
        var first = Run(new(InstanceAction.Create, Name: "Practice", GamePort: 27015)).Instances.Single();
        Reject("HCSL-INSTANCE-NAME-TAKEN", () => Run(new(InstanceAction.Create, Name: " practice ", GamePort: 27016)));
        var second = Run(new(InstanceAction.Create, Name: "Scrim", GamePort: 27016)).Instances.Single(item => item.Id != first.Id);
        Reject("HCSL-INSTANCE-NAME-TAKEN", () => Run(new(InstanceAction.Update, second.Id, Revision: second.Definition!.Revision,
            Name: "PRACTICE", GamePort: 27016)));
        Run(new(InstanceAction.Update, first.Id, Revision: first.Definition!.Revision, Name: "PRACTICE", GamePort: 27015));
        Console.WriteLine("PASS create and rename reject duplicate instance names, except for the current instance");
        return 0;
    }
    if (args is ["--only", "migrate-directory-names"])
    {
        var entry = Run(new(InstanceAction.Create, Name: "Practice", GamePort: 27015)).Instances.Single();
        var preset = entry.Presets.Single();
        var named = eDirectory(entry.Id);
        var id = entry.Id.ToString("D");
        var legacy = Path.Combine(Path.GetDirectoryName(named)!, id);
        var presetLegacy = preset.Id.ToString("D");
        Directory.Move(Path.Combine(named, "presets", preset.Name), Path.Combine(named, "presets", presetLegacy));
        Directory.Move(named, legacy);
        File.WriteAllText(Path.Combine(legacy, "presets", presetLegacy, "cfg", "server.cfg"), "fixture");
        var command = new InstanceCommand(InstanceAction.MigrateDirectoryNames, entry.Id, Revision: entry.Definition!.Revision);
        var runtime = Path.Combine(workspace.LibraryRoot, "runtime", id);
        Directory.CreateDirectory(runtime);
        Reject("HCSL-INSTANCE-MIGRATION-DEPLOYED", () => Run(command));
        Check(Directory.Exists(legacy) && !Directory.Exists(named), "refusal moved instance data");
        Directory.Delete(runtime);
        if (OperatingSystem.IsLinux())
        {
            WorkspaceIdentity identity;
            using (var lease = new LocalWorkspaceManager().Acquire(workspace)) identity = lease.Identity;
            var mappings = new (string Relative, string Persistent)[]
            {
                ("game/csgo/cfg", $"presets/{presetLegacy}/cfg"),
                ("game/csgo/addons", $"presets/{presetLegacy}/addons"),
                ("game/csgo/logs", "logs"), ("game/csgo/recordings", "recordings"),
                ("home", "home"), ("userdata", "userdata")
            }.Select(item => new DeploymentMapping(item.Relative, Path.Combine(legacy, item.Persistent))).ToArray();
            foreach (var mapping in mappings)
            {
                var link = Path.Combine(runtime, mapping.RuntimePath);
                Directory.CreateDirectory(Path.GetDirectoryName(link)!);
                Directory.CreateSymbolicLink(link, mapping.PersistentPath);
            }
            File.WriteAllText(Path.Combine(runtime, "runtime-only.txt"), "keep");
            var receipt = new DeploymentReceipt(2, Guid.NewGuid(), "DeployedOffline", identity.DataId, identity.LibraryId,
                entry.Id, preset.Id, 1, preset.Revision, "26879581", DeploymentCopyMode.Reflink, DateTimeOffset.UtcNow, mappings);
            File.WriteAllText(Path.Combine(runtime, "deployment.json"), JsonSerializer.Serialize(receipt));
            Check(!File.Exists(Path.Combine(workspace.LibraryRoot, ".hcsl", "cs2-install.json")), "fixture should have no installation state");
            Check(Run(command).MigrationRedeployed, "runtime was not migrated without installation state");
            var migrated = Path.Combine(named, "runtime");
            Check(!Directory.Exists(runtime) && File.ReadAllText(Path.Combine(migrated, "runtime-only.txt")) == "keep",
                "runtime-only files were not preserved");
            var updated = JsonSerializer.Deserialize<DeploymentReceipt>(File.ReadAllText(Path.Combine(migrated, "deployment.json")))!;
            Check(updated.OperationId == receipt.OperationId && updated.BuildId == receipt.BuildId, "migration changed the deployed generation");
            foreach (var mapping in updated.PersistentMappings)
                Check(new DirectoryInfo(Path.Combine(migrated, mapping.RuntimePath)).LinkTarget == mapping.PersistentPath &&
                    mapping.PersistentPath.StartsWith(named + "/", StringComparison.Ordinal) && Directory.Exists(mapping.PersistentPath),
                    "runtime link and receipt must point at the named persistent directory");
        }
        else Run(command);
        Check(!Directory.Exists(legacy) && File.ReadAllText(Path.Combine(named, "presets", preset.Name, "cfg", "server.cfg")) == "fixture",
            "migration did not preserve instance and preset data");
        Check(Entry().Presets.Single().Id == preset.Id, "preset identity changed");
        Run(command);
        Console.WriteLine("PASS directory migration preserves data, rejects unmanaged runtimes and relocates linked Linux runtimes");
        return 0;
    }
    if (args is ["--only", "preset-directory-resolution"])
    {
        var entry = Run(new(InstanceAction.Create, Name: "Practice", GamePort: 27015)).Instances.Single();
        var preset = entry.Presets.Single();
        var instance = eDirectory(entry.Id);
        var legacy = Path.Combine(instance, "presets", preset.Id.ToString("D"));
        var named = Path.Combine(instance, "presets", preset.Name);
        Check(LocalInstanceStore.ResolvePresetDirectory(instance, preset.Id) == named, "new default preset is not named");
        Check(Entry().PresetDirectoryNames?[preset.Id] == preset.Name, "catalog did not report the named directory");
        Directory.Move(named, legacy);
        Check(LocalInstanceStore.ResolvePresetDirectory(instance, preset.Id) == legacy, "legacy preset not resolved");
        Directory.Move(legacy, named);
        Directory.CreateDirectory(legacy);
        Reject("HCSL-PRESET-ID-CONFLICT", () => LocalInstanceStore.ResolvePresetDirectory(instance, preset.Id));
        Directory.Delete(legacy);
        Run(new(InstanceAction.CopyPreset, entry.Id, preset.Id, entry.Definition!.Revision, "Copy"));
        entry = Entry();
        var copy = entry.Presets.Single(p => p.Id != preset.Id);
        Check(Directory.Exists(Path.Combine(instance, "presets", "Copy")), "copy directory is not named");
        Run(new(InstanceAction.UpdatePreset, entry.Id, copy.Id, entry.Definition!.Revision, Preset: copy with { Name = "Renamed" }));
        Check(LocalInstanceStore.ResolvePresetDirectory(instance, copy.Id) == Path.Combine(instance, "presets", "Renamed"), "rename did not preserve identity");
        entry = Entry();
        Run(new(InstanceAction.CreatePreset, entry.Id, Revision: entry.Definition!.Revision, Name: "Created"));
        Check(Directory.Exists(Path.Combine(instance, "presets", "Created")), "new preset directory is not named");
        Console.WriteLine("PASS legacy and named preset paths and duplicate identity protection");
        return 0;
    }
    if (args is ["--only", "unique-preset-name"])
    {
        var entry = Run(new(InstanceAction.Create, Name: "Practice", GamePort: 27015)).Instances.Single();
        var original = entry.Presets.Single();
        Reject("HCSL-PRESET-NAME-CONFLICT", () => Run(new(InstanceAction.CreatePreset, entry.Id, Revision: entry.Definition!.Revision, Name: " default ")));
        Reject("HCSL-PRESET-NAME-CONFLICT", () => Run(new(InstanceAction.CopyPreset, entry.Id, original.Id, entry.Definition!.Revision, "DEFAULT")));
        Run(new(InstanceAction.CopyPreset, entry.Id, original.Id, entry.Definition!.Revision, "Other"));
        entry = Entry();
        var other = entry.Presets.Single(p => p.Id != original.Id);
        Reject("HCSL-PRESET-NAME-CONFLICT", () => Run(new(InstanceAction.UpdatePreset, entry.Id, other.Id, entry.Definition!.Revision,
            Preset: other with { Name = "Default" })));
        Check(Entry().Definition!.Revision == entry.Definition!.Revision, "duplicate rename consumed the revision");
        Console.WriteLine("PASS creating, copying and renaming presets rejects duplicate names");
        return 0;
    }
    if (args is ["--only", "client-source"])
    {
        var exe = Path.Combine(root, "steam", "game", "bin", "win64", "cs2.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "fixture only; never executed");
        var clientCfg = Path.Combine(root, "steam", "game", "csgo", "cfg");
        Directory.CreateDirectory(clientCfg);
        File.WriteAllText(Path.Combine(clientCfg, "autoexec.cfg"), "sv_cheats 0\n");
        if (OperatingSystem.IsWindows())
        {
            Reject("HCSL-INSTANCE-CLIENT-SOURCE", () => Run(new(InstanceAction.Create, Name: "Invalid", ClientExecutable: exe + ".missing")));
            var clientNetwork = new ServerNetwork(NetworkAccessMode.Lan, "192.168.1.20");
            var client = Run(new(InstanceAction.Create, Name: "Client", ClientExecutable: exe, Network: clientNetwork)).Instances.Single();
            var id = client.Id;
            Check(Entry().Definition?.ClientExecutable == exe && Entry().Definition?.Network?.Mode == NetworkAccessMode.Lan,
                "client source and LAN access were not persisted");
            var presetCfg = Path.Combine(LocalInstanceStore.ResolvePresetDirectory(eDirectory(id), client.Definition!.SelectedPresetId), "cfg", "autoexec.cfg");
            Check(File.ReadAllText(presetCfg) == "sv_cheats 0\n", "Steam game/csgo/cfg was not independently inherited into the preset");
            Run(new(InstanceAction.Update, id, Revision: client.Definition!.Revision, Name: "Renamed client"));
            Check(Entry().Definition?.ClientExecutable == exe && Entry().Definition?.Network?.Mode == NetworkAccessMode.Lan,
                "editing the instance cleared its source or LAN access");
            var maps = Path.Combine(root, "steam", "game", "csgo", "maps");
            Directory.CreateDirectory(maps);
            File.WriteAllText(Path.Combine(maps, "de_dust2.vpk"), "fixture");
            var catalog = HCSL.Infrastructure.Server.MapCatalogScanner.ScanInstance(workspace.DataRoot!, workspace.LibraryRoot!, id);
            Check(catalog.Entries.Any(map => map.Name == "de_dust2" && map.Source == MapCatalogSource.Standard),
                "client catalog did not read the Steam map without a runtime deployment");
            var updated = Entry().Definition!;
            var pools = new LocalPresetMapPoolStore();
            var pool = pools.Execute(workspace, new(MapPoolAction.Read, id, updated.SelectedPresetId));
            pools.Execute(workspace, new(MapPoolAction.Save, id, updated.SelectedPresetId, updated.Revision,
                pool.Pool.Revision, pool.Hash, [new(ServerMapKind.Standard, "de_dust2")]));
            var service = new HCSL.Infrastructure.Deployment.RuntimeDeploymentService();
            var plan = service.Plan(workspace, new(id, DeploymentCopyMode.FullCopy));
            Check(plan.CopyMode == DeploymentCopyMode.SharedVpk && !Directory.Exists(plan.RuntimePath),
                "client deployment preview must use shared archives without publishing a runtime");
            try
            {
                service.Deploy(workspace, new(id, DeploymentCopyMode.FullCopy));
                throw new Exception("client instance was treated as a managed server");
            }
            catch (DeploymentException error) when (error.Code == "HCSL-DEPLOY-CLIENT-PENDING") { }
            var deployed = await new HCSL.Infrastructure.Server.WindowsServerRuntime().DeployAsync(workspace, id);
            Check(deployed.Status == "DeployedClient" && File.Exists(Path.Combine(plan.RuntimePath, "game", "bin", "win64", "cs2.exe")),
                "Windows runtime deployment did not publish the client replica");
            Check(File.ReadAllText(Path.Combine(plan.RuntimePath, "game", "csgo", "cfg", "autoexec.cfg")) == "sv_cheats 0\n" &&
                File.ReadAllText(Path.Combine(clientCfg, "autoexec.cfg")) == "sv_cheats 0\n",
                "deployment did not publish an isolated CFG copy or modified the Steam source");
            Console.WriteLine("PASS Windows client source persists, accepts LAN access, and deploys without SteamCMD");
            return 0;
        }
        Reject("HCSL-INSTANCE-CLIENT-UNSUPPORTED", () => Run(new(InstanceAction.Create, Name: "Client", ClientExecutable: exe)));
        Console.WriteLine("PASS non-Windows builds reject creation of a client instance");
        return 0;
    }
    Test("create/reopen/default preset without server installation", () =>
    {
        var e = Run(new(InstanceAction.Create, Name: "First")).Instances.Single();
        Check(e.Definition!.Revision == 1 && e.Presets.Single().Id == e.Definition.SelectedPresetId, "invalid default");
        Check(new LocalInstanceStore().Execute(workspace, new(InstanceAction.List)).Instances.Single().Id == e.Id, "identity lost");
        Check(!File.Exists(Path.Combine(workspace.LibraryRoot, "server", "game", "cs2.sh")), "unexpected game deployment");
    });
    Test("rename preserves directory, duplicate port rejected, stale editor rejected", () =>
    {
        var d = Entry().Definition!;
        Run(new(InstanceAction.Update, d.Id, Revision: d.Revision, Name: "Renamed", GamePort: 27016));
        Check(Directory.Exists(Path.Combine(workspace.DataRoot, "instances", "Renamed")), "named directory did not follow rename");
        Reject("HCSL-INSTANCE-CONFLICT", () => Run(new(InstanceAction.Update, d.Id, Revision: 1, Name: "stale")));
        Reject("HCSL-INSTANCE-PORT", () => Run(new(InstanceAction.Create, Name: "Second", GamePort: 27016)));
    });
    Test("network bind address rules and persistence", () =>
    {
        var d = Entry().Definition!;
        Check(InstanceRules.Resolve(null).BindAddress == "127.0.0.1", "default must stay loopback");
        Check(InstanceRules.Resolve(new(NetworkAccessMode.Lan, "192.168.1.20")).Mode == NetworkAccessMode.Lan, "lan mode lost");
        Reject("HCSL-INSTANCE-BIND", () => InstanceRules.Network(new(NetworkAccessMode.Lan, "0.0.0.0")));
        Reject("HCSL-INSTANCE-BIND", () => InstanceRules.Network(new(NetworkAccessMode.Lan, "localhost")));
        Reject("HCSL-INSTANCE-BIND", () => InstanceRules.Network(new(NetworkAccessMode.Loopback, "192.168.1.20")));
        Reject("HCSL-INSTANCE-BIND", () => InstanceRules.Network(new(NetworkAccessMode.Lan, "127.0.0.1")));
        // Hand-edited metadata reaches Resolve without validation; it must not throw.
        Check(InstanceRules.Resolve(new(NetworkAccessMode.Lan, "localhost")).BindAddress == "localhost", "resolve must not throw");
        Reject("HCSL-INSTANCE-BIND", () => InstanceRules.Network(new(NetworkAccessMode.Lan, "localhost")));
        Run(new(InstanceAction.Update, d.Id, Revision: d.Revision, Name: "Renamed", GamePort: 27016, Network: new(NetworkAccessMode.Lan, "192.168.1.20")));
        d = Entry().Definition!;
        Check(d.Network?.Mode == NetworkAccessMode.Lan && d.Network.BindAddress == "192.168.1.20", "network not persisted");
        // A command without Network keeps the stored address: an older caller must not reset it to loopback.
        Run(new(InstanceAction.Update, d.Id, Revision: d.Revision, Name: "Renamed", GamePort: 27016));
        Check(Entry().Definition?.Network?.BindAddress == "192.168.1.20", "network was silently reset");
    });
    Test("create accepts a lan address and rejects an unusable one", () =>
    {
        // Its own workspace: these creates must not disturb the single-instance fixtures below.
        var sandbox = new WorkspaceRequest(Path.Combine(root, "settings2"), Path.Combine(root, "data2"), Path.Combine(root, "library2"));
        InstanceCatalog Exec(InstanceCommand c) => store.Execute(sandbox, c);
        Reject("HCSL-INSTANCE-BIND", () => Exec(new(InstanceAction.Create, Name: "Bad", GamePort: 27998, Network: new(NetworkAccessMode.Lan, "0.0.0.0"))));
        Reject("HCSL-INSTANCE-BIND", () => Exec(new(InstanceAction.Create, Name: "Bad", GamePort: 27998, Network: new(NetworkAccessMode.Loopback, "10.0.0.5"))));
        Check(Exec(new(InstanceAction.List)).Instances.Count(x => x.Definition?.GamePort == 27998) == 0, "failed create left metadata");
        var e = Exec(new(InstanceAction.Create, Name: "Lan", GamePort: 27997, Network: new(NetworkAccessMode.Lan, "192.168.1.20"))).Instances.Single(x => x.Definition?.Name == "Lan");
        Check(e.Definition?.Network?.Mode == NetworkAccessMode.Lan && e.Definition.Network.BindAddress == "192.168.1.20", "create dropped the access mode");
    });
    Test("preset copy isolates CFG and excludes plugin business data", () =>
    {
        var e = Entry(); var p = e.Presets.Single();
        var dir = Path.Combine(eDirectory(e.Id), "presets", p.Name);
        File.WriteAllText(Path.Combine(dir, "cfg", "server.cfg"), "hostname original");
        File.WriteAllText(Path.Combine(dir, "addons", "database.db"), "private data");
        Run(new(InstanceAction.CopyPreset, e.Id, p.Id, e.Definition!.Revision, "Copy"));
        e = Entry(); var copy = e.Presets.Single(x => x.Id != p.Id);
        var dest = Path.Combine(Path.GetDirectoryName(dir)!, copy.Name);
        Check(File.ReadAllText(Path.Combine(dest, "cfg", "server.cfg")) == "hostname original", "cfg not copied");
        File.WriteAllText(Path.Combine(dest, "cfg", "server.cfg"), "changed");
        Check(File.ReadAllText(Path.Combine(dir, "cfg", "server.cfg")) == "hostname original", "cfg shared");
        Check(!File.Exists(Path.Combine(dest, "addons", "database.db")), "business data copied");
    });
    Test("select/update/delete preset invariants and recycle", () =>
    {
        var e = Entry(); var d = e.Definition!;
        Reject("HCSL-PRESET-SELECTED", () => Run(new(InstanceAction.DeletePreset, e.Id, d.SelectedPresetId, d.Revision)));
        var p = e.Presets.Single(x => x.Id != d.SelectedPresetId);
        Run(new(InstanceAction.SelectPreset, e.Id, p.Id, d.Revision));
        e = Entry();
        Run(new(InstanceAction.UpdatePreset, e.Id, p.Id, e.Definition!.Revision, Preset: p with { Name = "Edited", Map = "de_inferno" }));
        e = Entry(); Check(e.Presets.Single(x => x.Id == p.Id).Map == "de_inferno", "update not persisted");
        Run(new(InstanceAction.DeletePreset, e.Id, d.SelectedPresetId, e.Definition!.Revision));
        Check(Entry().Presets.Length == 1 && Directory.GetDirectories(Path.Combine(workspace.DataRoot, "instances", ".trash")).Length == 1, "recycle missing");
    });
    Test("interrupted staging ignored and malformed metadata visible without overwrite", () =>
    {
        Directory.CreateDirectory(Path.Combine(workspace.DataRoot, "instances", ".creating-abandoned"));
        var malformedId = Guid.NewGuid();
        var malformed = Path.Combine(workspace.DataRoot, "instances", malformedId.ToString("D"));
        Directory.CreateDirectory(malformed);
        var file = Path.Combine(malformed, "instance.json");
        File.WriteAllText(file, "{broken");
        var damaged = Run(new(InstanceAction.List)).Instances.Single(x => x.Id == malformedId);
        Check(damaged.Error == "HCSL-INSTANCE-CORRUPT", "corruption hidden");
        Check(File.ReadAllText(file) == "{broken", "corruption overwritten");
        Directory.Delete(malformed, true);
    });
    Test("workspace lease keeps shared resources protected while instance catalog mutations use their own lock", () =>
    {
        using var lease = new LocalWorkspaceManager().Acquire(workspace);
        Check(Run(new(InstanceAction.List)).Instances.Length > 0, "list must stay readable while a session holds the lease");
        var created = Run(new(InstanceAction.Create, Name: "While running", GamePort: 27999)).Instances
            .Single(instance => instance.Definition?.Name == "While running");
        Check(created.Definition is not null, "an unrelated instance should be creatable while another holds the shared workspace lease");
        Run(new(InstanceAction.Delete, created.Id, Revision: created.Definition!.Revision));
        Check(Run(new(InstanceAction.List)).Instances.All(instance => instance.Id != created.Id),
            "an unrelated instance should be deletable while another holds the shared workspace lease");
    });
    if (OperatingSystem.IsLinux()) Test("linked metadata and copied CFG rejected", () =>
    {
        var e = Entry(); var dir = Path.Combine(LocalInstanceStore.ResolvePresetDirectory(eDirectory(e.Id), e.Presets[0].Id), "cfg");
        var external = Path.Combine(root, "external"); File.WriteAllText(external, "outside");
        File.CreateSymbolicLink(Path.Combine(dir, "linked.cfg"), external);
        Reject("HCSL-INSTANCE-PATH", () => Run(new(InstanceAction.CopyPreset, e.Id, e.Presets[0].Id, e.Definition!.Revision, "unsafe")));
        Check(File.ReadAllText(external) == "outside", "external file modified"); File.Delete(Path.Combine(dir, "linked.cfg"));
    });
    Test("layout v1 migration moves home and userdata to the instance", () =>
    {
        var e = Entry(); var d = e.Definition!; var p = e.Presets.Single(x => x.Id == d.SelectedPresetId);
        var instance = eDirectory(e.Id);
        var presetDirectory = LocalInstanceStore.ResolvePresetDirectory(instance, p.Id);
        var sourceHome = Path.Combine(presetDirectory, "home");
        var sourceUserdata = Path.Combine(presetDirectory, "userdata");
        Directory.CreateDirectory(sourceHome); Directory.CreateDirectory(sourceUserdata);
        File.WriteAllText(Path.Combine(sourceHome, "steamclient.so"), "fixture sdk");
        File.WriteAllText(Path.Combine(sourceUserdata, "settings.vcfg"), "fixture userdata");
        Directory.Delete(Path.Combine(instance, "home"), true); Directory.Delete(Path.Combine(instance, "userdata"), true);
        var metadata = Path.Combine(instance, "instance.json");
        File.WriteAllText(metadata, File.ReadAllText(metadata).Replace("\"LayoutVersion\": 2", "\"LayoutVersion\": 1"));
        Run(new(InstanceAction.MigrateLayout, e.Id, Revision: d.Revision));
        e = Entry();
        Check(e.Definition!.LayoutVersion == InstanceRules.CurrentLayoutVersion, "layout version not migrated");
        Check(File.ReadAllText(Path.Combine(instance, "home", "steamclient.so")) == "fixture sdk", "home not migrated");
        Check(File.ReadAllText(Path.Combine(instance, "userdata", "settings.vcfg")) == "fixture userdata", "userdata not migrated");
        Check(Directory.GetDirectories(Path.Combine(instance, "backups"), "layout-v1-*").Length == 1, "old data not archived");
        Run(new(InstanceAction.MigrateLayout, e.Id, Revision: e.Definition.Revision));
    });
    Test("deleting an instance removes its directory permanently", () =>
    {
        var e = Entry(); var directory = eDirectory(e.Id);
        Run(new(InstanceAction.Delete, e.Id, Revision: e.Definition!.Revision));
        Check(Run(new(InstanceAction.List)).Instances.Length == 0, "instance still active");
        Check(!Directory.Exists(directory), "instance directory remains");
    });
    Console.WriteLine($"{count} instance test groups passed."); return 0;
}
finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Deployment;
namespace HCSL.Infrastructure.Storage;

// Catalog mutations take a short index lock and a stable per-instance lock. Shared installations and
// server runs retain the workspace lease; read-only catalog access remains available during a run.
public sealed class LocalInstanceStore : IInstanceStore
{
    private static JsonTypeInfo<T> JsonType<T>() =>
        InstanceStorageJsonContext.Default.GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
        ?? throw new NotSupportedException($"Unsupported instance metadata type: {typeof(T)}.");
    public InstanceCatalog Execute(WorkspaceRequest workspace, InstanceCommand command)
    {
        if (!Enum.IsDefined(command.Action)) throw new InstanceException("HCSL-INSTANCE-REQUEST", "Unknown instance action.");
        if (command.Action == InstanceAction.List)
        {
            var listRoot = ListRoot(workspace);
            return (Directory.Exists(listRoot) ? Catalog(listRoot) : new InstanceCatalog([]))
                with { ConnectionAddresses = LocalServerAddresses.Discover() };
        }
        if (command.Action == InstanceAction.RevealPassword)
        {
            // Like catalog reads, this owner-only read must not acquire the live server's write lease.
            var listRoot = ListRoot(workspace);
            var target = ResolveInstanceDirectory(listRoot, command.InstanceId);
            Safe(target);
            if (!Directory.Exists(target)) throw new InstanceException("HCSL-INSTANCE-MISSING", "Unknown instance.");
            return Catalog(listRoot) with
            {
                ConnectionAddresses = LocalServerAddresses.Discover(),
                RevealedPassword = InstancePasswordConfig.Read(target)
            };
        }
        if (command.Action == InstanceAction.MigrateDirectoryNames)
        {
#if DEBUG
            using var lease = new LocalWorkspaceManager().Acquire(workspace);
            using var migrationIndex = LocalWorkspaceManager.AcquireInstanceIndex(workspace);
            using var migrationInstance = LocalWorkspaceManager.AcquireInstanceUnderIndex(lease.Layout.DataRoot, command.InstanceId);
            var migrationRoot = lease.Layout.InstancesRoot;
            var path = ResolveInstanceDirectory(migrationRoot, command.InstanceId);
            var entry = Load(path, command.InstanceId);
            CheckRevision(entry.Definition!.Revision, command.Revision);
            var redeployed = MigrateDirectoryNames(lease, path, entry);
            return Catalog(migrationRoot) with { MigrationRedeployed = redeployed };
#else
            throw new InstanceException("HCSL-INSTANCE-MIGRATION-UNSUPPORTED", "目录迁移仅在 Debug 版可用。");
#endif
        }
        using var index = LocalWorkspaceManager.AcquireInstanceIndex(workspace);
        var configured = LocalWorkspaceManager.ConfiguredOrDefault(workspace);
        var root = Path.Combine(configured.DataRoot, "instances");
        Safe(root);
        using var instance = command.Action == InstanceAction.Create ? null :
            LocalWorkspaceManager.AcquireInstanceUnderIndex(configured.DataRoot, command.InstanceId);
        if (command.Action is InstanceAction.Create or InstanceAction.CreatePreset or InstanceAction.CopyPreset &&
            JsonSerializer.SerializeToUtf8Bytes(Catalog(root), InstanceSizeJsonContext.Default.InstanceCatalog).Length > 16000)
            throw new InstanceException("HCSL-INSTANCE-LIMIT", "Catalog capacity reached; paginated management is not implemented yet.");
        Mutate(root, Path.Combine(configured.LibraryRoot, "runtime"), command);
        return Catalog(root) with { ConnectionAddresses = LocalServerAddresses.Discover() };
    }
    /// <summary>Read-only bind address of one instance, without taking the lease a live run holds.
    /// Used by the daemon to name the address before (or without) starting a server.</summary>
    public static ServerNetwork NetworkOf(WorkspaceRequest workspace, Guid id)
    {
        var root = ListRoot(workspace);
        return InstanceRules.Resolve(Load(ResolveInstanceDirectory(root, id), id).Definition?.Network);
    }
    // Metadata writes are temp-file renames, so a lock-free reader sees either the old or the new
    // complete file. Roots and markers are still validated before reading.
    private static string ListRoot(WorkspaceRequest workspace)
    {
        var configured = LocalWorkspaceManager.ConfiguredOrDefault(workspace);
        LocalPaths.ValidateRoots(configured.SettingsRoot, configured.DataRoot, configured.LibraryRoot);
        var root = Path.Combine(configured.DataRoot, "instances");
        LocalPaths.RejectLink(root);
        return root;
    }
    private static string Id(Guid id) => id != Guid.Empty ? id.ToString("D") : throw new InstanceException("HCSL-INSTANCE-ID", "A stable ID is required.");
    private static void Safe(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InstanceException("HCSL-INSTANCE-PATH", "Linked instance content is not accepted.");
    }
    private static T Read<T>(string file)
    {
        Safe(file);
        if (new FileInfo(file).Length > 1024 * 1024) throw new IOException("Metadata too large.");
        return JsonSerializer.Deserialize(File.ReadAllText(file), JsonType<T>()) ?? throw new IOException("Empty metadata.");
    }
    private static void Write<T>(string file, T value)
    {
        Safe(file);
        var temp = file + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { JsonSerializer.Serialize(stream, value, JsonType<T>()); stream.Flush(true); }
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal static InstanceEntry Load(string path, Guid id)
    {
        Safe(path);
        var d = Read<InstanceDefinition>(Path.Combine(path, "instance.json"));
        if (d.FormatVersion != 1 || d.Id != id || d.Revision < 1 || d.GamePort is < 1 or > 65535 || d.LayoutVersion is < 1 or > InstanceRules.CurrentLayoutVersion) throw new IOException("Invalid instance metadata.");
        InstanceRules.Name(d.Name);
        var presets = Path.Combine(path, "presets"); Safe(presets);
        var list = new List<PresetDefinition>();
        var directories = new Dictionary<Guid, string>();
        foreach (var dir in Directory.GetDirectories(presets))
        {
            var name = Path.GetFileName(dir);
            if (name.StartsWith('.')) continue;
            var legacy = Guid.TryParseExact(name, "D", out var pid);
            Safe(dir);
            var manifest = Path.Combine(dir, "preset.json");
            if (!legacy && !File.Exists(manifest)) continue;
            var p = Read<PresetDefinition>(manifest);
            if (p.FormatVersion != 1 || p.Id == Guid.Empty || p.Revision < 1 ||
                (legacy ? p.Id != pid : !string.Equals(name, p.Name, LocalPaths.Comparison)))
                throw new IOException("Invalid preset metadata.");
            if (!directories.TryAdd(p.Id, name))
                throw new InstanceException("HCSL-PRESET-ID-CONFLICT", "多个目录声明了同一个预设 ID。");
            InstanceRules.Preset(p); list.Add(p);
        }
        if (!list.Any(p => p.Id == d.SelectedPresetId)) throw new IOException("Selected preset is missing.");
        return new(id, d, list.OrderBy(p => p.Name).ToArray(), HasPassword: InstancePasswordConfig.Read(path).Length != 0,
            DirectoryName: Path.GetFileName(path), PresetDirectoryNames: directories);
    }
    // Keep the stable preset ID in metadata; the legacy GUID path remains readable until explicitly migrated.
    public static string ResolvePresetDirectory(string instanceDirectory, Guid presetId)
    {
        var parent = Path.Combine(instanceDirectory, "presets");
        var legacy = Path.Combine(parent, Id(presetId));
        Safe(parent);
        if (!Directory.Exists(parent)) return legacy;
        string? found = null;
        foreach (var directory in Directory.EnumerateDirectories(parent))
        {
            var name = Path.GetFileName(directory);
            if (name.StartsWith('.')) continue;
            var isLegacy = Guid.TryParseExact(name, "D", out var directoryId);
            if (isLegacy && directoryId != presetId) continue;
            Safe(directory);
            var manifest = Path.Combine(directory, "preset.json");
            if (!isLegacy)
            {
                if (!File.Exists(manifest)) continue;
                var preset = Read<PresetDefinition>(manifest);
                if (preset.Id != presetId) continue;
                if (preset.FormatVersion != 1 || preset.Revision < 1 ||
                    !string.Equals(name, preset.Name, LocalPaths.Comparison))
                    throw new InstanceException("HCSL-PRESET-DIRECTORY", "预设目录名称与预设元数据不匹配。");
            }
            if (found is not null)
                throw new InstanceException("HCSL-PRESET-ID-CONFLICT", "多个目录声明了同一个预设 ID。");
            found = directory;
        }
        return found ?? legacy;
    }

    // Legacy directories are addressed by GUID. Named directories carry their stable identity in instance.json.
    public static string ResolveInstanceDirectory(string root, Guid id)
    {
        var legacy = Path.Combine(root, Id(id));
        if (!Directory.Exists(root)) return legacy;
        Safe(root);
        string? found = Directory.Exists(legacy) ? legacy : null;
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            if (NamedDirectoryId(directory) != id) continue;
            if (found is not null)
                throw new InstanceException("HCSL-INSTANCE-ID-CONFLICT", "多个目录声明了同一个实例 ID，未修改任何文件。");
            found = directory;
        }
        return found ?? legacy;
    }

    public static string ResolveRuntimeDirectory(string instancesRoot, string runtimeRoot, Guid id)
    {
        var instance = ResolveInstanceDirectory(instancesRoot, id);
        return Guid.TryParseExact(Path.GetFileName(instance), "D", out _)
            ? Path.Combine(runtimeRoot, Id(id)) : Path.Combine(instance, "runtime");
    }

    private static Guid? NamedDirectoryId(string directory)
    {
        var name = Path.GetFileName(directory);
        if (name.StartsWith('.') || Guid.TryParseExact(name, "D", out _)) return null;
        try
        {
            Safe(directory);
            var metadata = Path.Combine(directory, "instance.json");
            if (!File.Exists(metadata)) return null;
            var definition = Read<InstanceDefinition>(metadata);
            return definition.Id != Guid.Empty && string.Equals(name, definition.Name, LocalPaths.Comparison)
                ? definition.Id : null;
        }
        catch (Exception error) when (error is IOException or JsonException or InstanceException or UnauthorizedAccessException)
        { return null; }
    }

    public static InstanceCatalog InspectLibrary(string library)
    {
        var root = Path.Combine(Path.GetFullPath(library), "instances");
        for (var current = new DirectoryInfo(root); current is not null; current = current.Parent)
            LocalPaths.RejectLink(current.FullName);
        return Directory.Exists(root) ? Catalog(root) : new InstanceCatalog([]);
    }

    private static InstanceCatalog Catalog(string root)
    {
        var entries = new List<InstanceEntry>();
        foreach (var dir in Directory.GetDirectories(root))
        {
            if (!Guid.TryParseExact(Path.GetFileName(dir), "D", out var id))
            {
                if (NamedDirectoryId(dir) is not { } named) continue;
                id = named;
            }
            try { entries.Add(Load(dir, id)); }
            catch (Exception e) when (e is IOException or JsonException or InstanceException or UnauthorizedAccessException)
            { entries.Add(new(id, null, [], "HCSL-INSTANCE-CORRUPT")); }
        }
        return new(entries.GroupBy(entry => entry.Id)
            .Select(group => group.Count() == 1 ? group.Single() : new InstanceEntry(group.Key, null, [], "HCSL-INSTANCE-ID-CONFLICT"))
            .OrderBy(e => e.Definition?.Name ?? e.Id.ToString()).ToArray());
    }
    private static void CheckRevision(long actual, long expected)
    {
        if (actual != expected) throw new InstanceException("HCSL-INSTANCE-CONFLICT", "Configuration changed. Refresh before saving.");
    }
    private static string NamedPath(string root, string name, bool preset = false)
    {
        name = name.Trim();
        var stem = name.Split('.')[0];
        if (name.StartsWith('.') || name.EndsWith('.') || Guid.TryParseExact(name, "D", out _) ||
            name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) ||
            System.Text.RegularExpressions.Regex.IsMatch(stem, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            throw new InstanceException(preset ? "HCSL-PRESET-NAME" : "HCSL-INSTANCE-NAME", "名称不能用作文件夹名，请更换名称。");
        return Path.Combine(root, name);
    }

    private static void UniqueName(string root, string name, Guid except = default)
    {
        if (Catalog(root).Instances.Any(entry => entry.Id != except &&
            string.Equals(entry.Definition?.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InstanceException("HCSL-INSTANCE-NAME-TAKEN", "已存在同名实例，请使用其他名称。");
    }

    private static void Port(string root, int port, Guid except = default)
    {
        if (port is < 1 or > 65535) throw new InstanceException("HCSL-INSTANCE-PORT", "Port must be between 1 and 65535.");
        var catalog = Catalog(root);
        if (catalog.Instances.Any(e => e.Error != null)) throw new InstanceException("HCSL-INSTANCE-CORRUPT", "Resolve damaged instance metadata before assigning ports.");
        if (catalog.Instances.Any(e => e.Id != except && e.Definition!.GamePort == port))
            throw new InstanceException("HCSL-INSTANCE-PORT", "Port is already assigned to an instance.");
    }
    private static void CreatePreset(string path, PresetDefinition preset, string? source = null)
    {
        InstanceRules.Preset(preset);
        var stage = Path.Combine(Path.GetDirectoryName(path)!, ".creating-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        // Interrupted staging is deliberately retained and never published as a valid preset.
        foreach (var child in new[] { "cfg", "addons" }) Directory.CreateDirectory(Path.Combine(stage, child));
        if (source != null)
        {
            Copy(Path.Combine(source, "cfg"), Path.Combine(stage, "cfg"));
            var maps = Path.Combine(source, "maps.json"); Safe(maps);
            LocalPresetMapPoolStore.ValidateForCopy(maps);
            if (File.Exists(maps)) File.Copy(maps, Path.Combine(stage, "maps.json"));
            foreach (var name in new[] { "plugins.json", "authorization.json" })
            { var file = Path.Combine(source, name); Safe(file); File.Copy(file, Path.Combine(stage, name)); }
        }
        else
        {
            Write(Path.Combine(stage, "plugins.json"), new EmptyPluginSelection(1, []));
            Write(Path.Combine(stage, "authorization.json"), new EmptyAuthorization(1, []));
        }
        Write(Path.Combine(stage, "preset.json"), preset);
        Directory.Move(stage, path);
    }
    private static void Copy(string source, string destination)
    {
        Safe(source);
        foreach (var file in Directory.GetFiles(source))
        {
            // Generated per-run reference to the instance secret is never a preset asset.
            if (Path.GetFileName(file) == InstancePasswordConfig.ExecName) continue;
            Safe(file); File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
        foreach (var dir in Directory.GetDirectories(source))
        { Safe(dir); var target = Path.Combine(destination, Path.GetFileName(dir)); Directory.CreateDirectory(target); Copy(dir, target); }
    }
    private static void MigrateLayout(string path, string file, InstanceDefinition d, InstanceEntry entry)
    {
        if (d.LayoutVersion >= InstanceRules.CurrentLayoutVersion) return;
        var selected = entry.Presets.Single(p => p.Id == d.SelectedPresetId);
        var homeSource = Path.Combine(ResolvePresetDirectory(path, selected.Id), "home");
        var userdataSource = Path.Combine(ResolvePresetDirectory(path, selected.Id), "userdata");
        var homeTarget = Path.Combine(path, "home");
        var userdataTarget = Path.Combine(path, "userdata");
        if (!CanMigrateTree(homeTarget, homeSource) || !CanMigrateTree(userdataTarget, userdataSource))
            throw new InstanceException("HCSL-INSTANCE-LAYOUT-CONFLICT", "Instance-level home or userdata already contains different data.");
        foreach (var preset in entry.Presets.Where(p => p.Id != selected.Id))
        {
            var otherUserdata = Path.Combine(ResolvePresetDirectory(path, preset.Id), "userdata");
            // HOME contains per-run Steam caches; the selected preset is the identity source.
            // Different userdata can contain real per-preset settings and must not be merged.
            if (!SameTree(userdataSource, otherUserdata))
                throw new InstanceException("HCSL-INSTANCE-LAYOUT-CONFLICT", "Another preset has different userdata; choose a single source manually.");
        }
        var stage = path + ".layout-v2-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            StageTree(homeSource, Path.Combine(stage, "home"));
            StageTree(userdataSource, Path.Combine(stage, "userdata"));
            PublishTree(Path.Combine(stage, "home"), homeTarget);
            PublishTree(Path.Combine(stage, "userdata"), userdataTarget);
            var backup = Path.Combine(path, "backups", "layout-v1-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"));
            foreach (var preset in entry.Presets)
            {
                var source = ResolvePresetDirectory(path, preset.Id);
                foreach (var name in new[] { "home", "userdata" })
                {
                    var item = Path.Combine(source, name);
                    if (!Directory.Exists(item)) continue;
                    var target = Path.Combine(backup, "presets", preset.Id.ToString("D"), name);
                    Directory.CreateDirectory(target);
                    Copy(item, target);
                }
            }
            Write(file, d with { LayoutVersion = InstanceRules.CurrentLayoutVersion, Revision = d.Revision + 1 });
        }
        finally
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch (IOException) { }
        }
    }
    private static bool CanMigrateTree(string target, string source)
    {
        if (!Directory.Exists(target) || !Directory.EnumerateFileSystemEntries(target).Any()) return true;
        return SameTree(source, target);
    }
    private static void StageTree(string source, string target)
    {
        Directory.CreateDirectory(target);
        if (Directory.Exists(source)) Copy(source, target);
    }
    private static void PublishTree(string source, string target)
    {
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            if (!SameTree(source, target))
                throw new InstanceException("HCSL-INSTANCE-LAYOUT-CONFLICT", "Instance-level data changed during migration.");
            return;
        }
        if (Directory.Exists(target)) Directory.Delete(target, true);
        Directory.Move(source, target);
    }
    private static bool SameTree(string left, string right)
    {
        var leftExists = Directory.Exists(left); var rightExists = Directory.Exists(right);
        if (!leftExists && !rightExists) return true;
        if (!leftExists || !rightExists) return !HasEntries(left) && !HasEntries(right);
        var l = Files(left); var r = Files(right);
        if (!l.Keys.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(r.Keys.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal)) return false;
        foreach (var pair in l)
            if (pair.Value.Length != r[pair.Key].Length || !Hash(pair.Value).SequenceEqual(Hash(r[pair.Key]))) return false;
        return true;
        static Dictionary<string, string> Files(string root)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                Safe(file);
                var relative = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');
                // Steam writes rotating logs into HOME; they are not part of the instance identity.
                if (relative.StartsWith("Steam/logs/", StringComparison.OrdinalIgnoreCase)) continue;
                result[relative] = file;
            }
            return result;
        }
    }
    private static bool HasEntries(string path) => Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();
    private static byte[] Hash(string path) { using var stream = File.OpenRead(path); return SHA256.HashData(stream); }
    private static void Recycle(string root, string source)
    {
        var trash = Path.Combine(root, ".trash"); Safe(trash); Directory.CreateDirectory(trash);
        Directory.Move(source, Path.Combine(trash, Path.GetFileName(source) + "-" + Guid.NewGuid().ToString("N")));
    }
    private static string? ValidateClientSource(string? executable)
    {
        if (executable is null) return null;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var game = HCSL.Infrastructure.Platform.WindowsCs2ClientSource.ResolveGameDirectory(executable);
                return Path.Combine(game, "bin", "win64", "cs2.exe");
            }
            catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
            {
                throw new InstanceException("HCSL-INSTANCE-CLIENT-SOURCE", "请选择有效的 Steam 客户端 game/bin/win64/cs2.exe。");
            }
        }
        throw new InstanceException("HCSL-INSTANCE-CLIENT-UNSUPPORTED", "仅 Windows 支持从本机 CS2 客户端创建实例。");
    }

#if DEBUG
    [DllImport("libc", EntryPoint = "rename", SetLastError = true)]
    private static extern int RenameLinux([MarshalAs(UnmanagedType.LPUTF8Str)] string source,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);

    private static bool MigrateDirectoryNames(IWorkspaceLease lease, string instance, InstanceEntry entry)
    {
        var root = lease.Layout.InstancesRoot;
        var runtimeRoot = lease.Layout.RuntimeRoot;
        var definition = entry.Definition!;
        var instanceTarget = NamedPath(root, definition.Name);
        var parent = Path.Combine(instance, "presets");
        var links = new List<(string Relative, string Target)>();
        var moves = new List<(string From, string To)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in entry.Presets)
        {
            if (!names.Add(preset.Name.Trim()))
                throw new InstanceException("HCSL-PRESET-NAME-CONFLICT", "存在重名预设，请先重命名后再迁移。");
            var source = Path.Combine(parent, entry.PresetDirectoryNames![preset.Id]);
            var target = NamedPath(parent, preset.Name, preset: true);
            if (!string.Equals(preset.Name, preset.Name.Trim(), StringComparison.Ordinal))
                throw new InstanceException("HCSL-PRESET-NAME", "预设名称含首尾空格，请先重命名后再迁移。");
            if (source != target) AddMove(source, target, parent);
        }
        if (instance != instanceTarget) AddMove(instance, instanceTarget, root);
        if (moves.Count == 0) return false;
        var legacyRuntime = Path.Combine(runtimeRoot, Id(definition.Id));
        var localRuntime = Path.Combine(instance, "runtime");
        Safe(legacyRuntime); Safe(localRuntime);
        var oldRuntime = ResolveRuntimeDirectory(root, runtimeRoot, definition.Id);
        DeploymentReceipt? original = null;
        string? archive = null;
        if (Path.Exists(legacyRuntime) || Path.Exists(localRuntime))
        {
            if (!File.Exists(Path.Combine(oldRuntime, "deployment.json")) || definition.ClientExecutable is not null ||
                definition.LayoutVersion != InstanceRules.CurrentLayoutVersion || (Path.Exists(legacyRuntime) && Path.Exists(localRuntime)))
                throw new InstanceException("HCSL-INSTANCE-MIGRATION-DEPLOYED", "无法安全识别这个旧运行目录，未移动任何目录。");
            original = RuntimeDeploymentService.InspectDirectoryMigrationSource(lease, definition.Id, oldRuntime,
                (relative, target) => links.Add((relative, target)));
            if (original.FormatVersion != 2 || original.PersistentMappings.Any(mapping => mapping.Kind != DeploymentMappingKind.Link))
                throw new InstanceException("HCSL-INSTANCE-MIGRATION-DEPLOYED", "旧运行目录含独立可写数据，暂不能自动迁移，未移动任何目录。");
            archive = Path.Combine(runtimeRoot, ".migration-" + Id(definition.Id) + "-" + Guid.NewGuid().ToString("N"));
            Safe(runtimeRoot);
            moves.Insert(0, (oldRuntime, archive));
        }

        var presetMoves = moves.Where(move => Path.GetDirectoryName(move.From) == parent).ToArray();
        var completed = new Stack<(string From, string To)>();
        var rebound = new Stack<(string Link, string Target)>();
        try
        {
            foreach (var move in moves)
            {
                Directory.Move(move.From, move.To);
                completed.Push(move);
            }
            if (original is null) return false;
            if (OperatingSystem.IsLinux())
            {
                var destination = Path.Combine(instanceTarget, "runtime");
                Directory.Move(archive!, destination);
                completed.Push((archive!, destination));
                foreach (var (relative, target) in links)
                {
                    var link = Path.Combine(destination, relative);
                    var updated = Relocate(target);
                    if (target == updated) continue;
                    ReplaceLink(link, updated);
                    rebound.Push((link, target));
                }
                RuntimeDeploymentService.WriteMigratedReceipt(destination, original with
                {
                    PersistentMappings = original.PersistentMappings.Select(mapping => mapping with
                    { PersistentPath = Relocate(mapping.PersistentPath) }).ToArray()
                });
                return true;
            }
            new RuntimeDeploymentService().Deploy(lease, new(definition.Id, original.CopyMode, definition.Revision));
            // Retain the original generation for development diagnostics; do not recursively delete it here.
            return true;
        }
        catch (Exception error)
        {
            if (original is not null && RuntimeDeploymentService.HasDirectoryMigrationDeploymentJournal(lease, definition.Id))
                throw new InstanceException("HCSL-INSTANCE-MIGRATION-RECOVERY", $"目录已迁移，但重新部署未完成：{error.Message}。请先恢复部署；旧运行目录保留在 {archive}。");
            while (rebound.TryPop(out var link)) ReplaceLink(link.Link, link.Target);
            while (completed.TryPop(out var move)) Directory.Move(move.To, move.From);
            throw;
        }

        string Relocate(string target)
        {
            foreach (var move in presetMoves)
                if (LocalPaths.Contains(move.From, target))
                    return Path.Combine(instanceTarget, "presets", Path.GetFileName(move.To), Path.GetRelativePath(move.From, target));
            return Path.Combine(instanceTarget, Path.GetRelativePath(instance, target));
        }

        static void ReplaceLink(string link, string target)
        {
            var temporary = link + ".migration-" + Guid.NewGuid().ToString("N");
            Directory.CreateSymbolicLink(temporary, target);
            try
            {
                // File.Move does not accept a symlink to a directory on Linux.
                if (RenameLinux(temporary, link) != 0)
                    throw new IOException($"无法更新运行目录链接（errno {Marshal.GetLastPInvokeError()}）：{link}");
            }
            finally { File.Delete(temporary); }
        }

        void AddMove(string source, string target, string directory)
        {
            Safe(source); Safe(target);
            if (Directory.EnumerateFileSystemEntries(directory).Any(path => string.Equals(path, target, StringComparison.OrdinalIgnoreCase)))
                throw new InstanceException("HCSL-INSTANCE-MIGRATION-CONFLICT", "目标目录已存在，未覆盖原有文件：" + target);
            moves.Add((source, target));
        }
    }
#endif

    private static void Mutate(string root, string runtimeRoot, InstanceCommand c)
    {
        if (c.Action == InstanceAction.Create)
        {
            InstanceRules.Name(c.Name); UniqueName(root, c.Name!); Port(root, c.GamePort); InstanceRules.Network(c.Network);
            if (c.MemoryAllocationMiB is { } createMemory) InstanceRules.MemoryAllocation(createMemory);
            var clientExecutable = ValidateClientSource(c.ClientExecutable);
            var destination = NamedPath(root, c.Name!);
            if (Path.Exists(destination)) throw new InstanceException("HCSL-INSTANCE-NAME-TAKEN", "同名目录已存在。");
            var id = Guid.NewGuid(); var pid = Guid.NewGuid();
            var stage = Path.Combine(root, ".creating-" + id); Directory.CreateDirectory(stage);
            foreach (var dir in new[] { "presets", "recordings", "logs", "backups", "home", "userdata" }) Directory.CreateDirectory(Path.Combine(stage, dir));
            CreatePreset(Path.Combine(stage, "presets", "Default"), new(1, pid, 1, "Default"));
            if (clientExecutable is not null)
                WindowsClientCfg.Seed(clientExecutable, Path.Combine(stage, "presets", "Default", "cfg"));
            Write(Path.Combine(stage, "instance.json"), new InstanceDefinition(1, id, 1, c.Name!.Trim(), c.GamePort, pid, c.Network, InstanceRules.CurrentLayoutVersion, clientExecutable, c.MemoryAllocationMiB is { } allocation ? ServerMemoryPolicy.NormalizeAllocation(allocation) == ServerMemoryPolicy.DefaultAllocationMiB ? 0 : ServerMemoryPolicy.NormalizeAllocation(allocation) : 0));
            Directory.Move(stage, destination); return;
        }
        var path = ResolveInstanceDirectory(root, c.InstanceId);
        InstanceEntry entry;
        try { entry = Load(path, c.InstanceId); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        { throw new InstanceException("HCSL-INSTANCE-CORRUPT", "Instance metadata cannot be read; original files were preserved."); }
        var d = entry.Definition!;
        CheckRevision(d.Revision, c.Revision);
        var runtimePath = ResolveRuntimeDirectory(root, runtimeRoot, d.Id);
        Safe(runtimePath);
        var activeMarker = Path.Combine(runtimePath, ".hcsl-running.json");
        Safe(activeMarker);
        var clientMarker = Path.Combine(runtimePath, ".hcsl-client-running.json");
        Safe(clientMarker);
        if (File.Exists(activeMarker) || File.Exists(clientMarker))
            throw new InstanceException("HCSL-INSTANCE-RUNNING", "请先停止此实例，再修改实例配置。");
        var file = Path.Combine(path, "instance.json");
        if (c.Action == InstanceAction.SetPassword)
        {
            InstanceRules.Password(c.Password);
            InstancePasswordConfig.Write(path, c.Password!);
            // No gameplay/deployment revision change: password applies at next start,
            // independently of preset selection and without forcing a 70GB redeploy.
            return;
        }
        if (c.Action == InstanceAction.Delete)
        {
            var runtime = ResolveRuntimeDirectory(root, runtimeRoot, d.Id);
            Safe(runtimeRoot);
            Safe(runtime);
            var running = Path.Combine(runtime, ".hcsl-running.json");
            Safe(running);
            if (File.Exists(running))
                throw new InstanceException("HCSL-INSTANCE-RUNNING", "请先停止或恢复此实例，再删除。");
            // Remove the runtime first so a failed removal leaves the instance registered.
            // Directory.Delete does not descend into directory junctions or symbolic links.
            // Do not clear read-only attributes: client VPKs can share them with Steam.
            if (Directory.Exists(runtime)) Directory.Delete(runtime, recursive: true);
            Directory.Delete(path, recursive: true);
            return;
        }
        if (c.Action == InstanceAction.Update)
        {
            InstanceRules.Name(c.Name); UniqueName(root, c.Name!, d.Id); Port(root, c.GamePort, d.Id); InstanceRules.Network(c.Network);
            if (c.MemoryAllocationMiB is { } updateMemory) InstanceRules.MemoryAllocation(updateMemory);
            var updated = d with { Name = c.Name!.Trim(), GamePort = c.GamePort, Network = c.Network ?? d.Network, MemoryAllocationMiB = c.MemoryAllocationMiB ?? d.MemoryAllocationMiB, Revision = d.Revision + 1 };
            if (Guid.TryParseExact(Path.GetFileName(path), "D", out _) || updated.Name == d.Name)
            {
                Write(file, updated);
                return;
            }
            if (Directory.Exists(Path.Combine(path, "runtime")))
                throw new InstanceException("HCSL-INSTANCE-NAME-DEPLOYED", "实例存在已部署的运行目录，暂不能重命名。");
            var destination = NamedPath(root, updated.Name);
            if (!string.Equals(path, destination, LocalPaths.Comparison) && Path.Exists(destination))
                throw new InstanceException("HCSL-INSTANCE-NAME-TAKEN", "同名目录已存在。");
            var temporary = Path.Combine(root, ".renaming-" + Guid.NewGuid().ToString("N"));
            Directory.Move(path, temporary);
            var metadata = Path.Combine(temporary, "instance.json");
            try
            {
                Write(metadata, updated);
                Directory.Move(temporary, destination);
            }
            catch
            {
                Write(metadata, d);
                Directory.Move(temporary, path);
                throw;
            }
            return;
        }
        if (c.Action == InstanceAction.MigrateLayout)
        {
            MigrateLayout(path, file, d, entry);
            return;
        }
        var parent = Path.Combine(path, "presets");
        void CheckPresetName(string? name, Guid except = default)
        {
            InstanceRules.Name(name);
            if (entry.Presets.Any(p => p.Id != except && string.Equals(p.Name.Trim(), name!.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InstanceException("HCSL-PRESET-NAME-CONFLICT", "此实例已有同名预设，请使用其他名称。");
        }
        string NewPresetPath(string name, string? current = null)
        {
            var target = NamedPath(parent, name, preset: true);
            if (Directory.EnumerateFileSystemEntries(parent).Any(path =>
                !string.Equals(path, current, StringComparison.Ordinal) &&
                string.Equals(path, target, StringComparison.OrdinalIgnoreCase)))
                throw new InstanceException("HCSL-PRESET-NAME-CONFLICT", "同名预设目录已存在。");
            return target;
        }
        if (c.Action == InstanceAction.CreatePreset)
        {
            CheckPresetName(c.Name);
            var destination = NewPresetPath(c.Name!);
            var initial = c.Preset ?? new PresetDefinition(1, Guid.Empty, 1, c.Name!.Trim());
            InstanceRules.Preset(initial);
            Write(file, d with { Revision = d.Revision + 1 });
            var pid = Guid.NewGuid(); CreatePreset(destination, initial with { FormatVersion = 1, Id = pid, Revision = 1, Name = c.Name!.Trim() });
        }
        else
        {
            var p = entry.Presets.SingleOrDefault(p => p.Id == c.PresetId) ?? throw new InstanceException("HCSL-PRESET-MISSING", "Preset was not found.");
            var dir = Path.Combine(parent, entry.PresetDirectoryNames![p.Id]);
            switch (c.Action)
            {
                case InstanceAction.SelectPreset:
                    Write(file, d with { SelectedPresetId = p.Id, Revision = d.Revision + 1 }); return;
                case InstanceAction.UpdatePreset:
                    var next = c.Preset ?? throw new InstanceException("HCSL-PRESET-INVALID", "Preset is required.");
                    CheckRevision(p.Revision, next.Revision); InstanceRules.Preset(next);
                    if (!string.Equals(p.Name.Trim(), next.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                        CheckPresetName(next.Name, p.Id);
                    var updated = next with { Id = p.Id, FormatVersion = 1, Revision = p.Revision + 1, Name = next.Name.Trim() };
                    if (!Guid.TryParseExact(Path.GetFileName(dir), "D", out _) && p.Name != updated.Name)
                    {
                        var runtime = ResolveRuntimeDirectory(root, runtimeRoot, d.Id);
                        Safe(runtime);
                        if (Path.Exists(runtime))
                            throw new InstanceException("HCSL-PRESET-NAME-DEPLOYED", "此实例已部署，暂不能重命名预设目录。");
                        var target = NewPresetPath(updated.Name, dir);
                        var staging = Path.Combine(parent, ".renaming-" + Guid.NewGuid().ToString("N"));
                        Write(file, d with { Revision = d.Revision + 1 });
                        Directory.Move(dir, staging);
                        try
                        {
                            Write(Path.Combine(staging, "preset.json"), updated);
                            Directory.Move(staging, target);
                        }
                        catch
                        {
                            Write(Path.Combine(staging, "preset.json"), p);
                            Directory.Move(staging, dir);
                            throw;
                        }
                        break;
                    }
                    Write(file, d with { Revision = d.Revision + 1 });
                    Write(Path.Combine(dir, "preset.json"), updated); break;
                case InstanceAction.CopyPreset:
                    CheckPresetName(c.Name); var pid = Guid.NewGuid();
                    var copyDestination = NewPresetPath(c.Name!);
                    Write(file, d with { Revision = d.Revision + 1 });
                    CreatePreset(copyDestination, p with { Id = pid, Name = c.Name!.Trim(), Revision = 1 }, dir); break;
                case InstanceAction.DeletePreset:
                    if (p.Id == d.SelectedPresetId || entry.Presets.Length <= 1) throw new InstanceException("HCSL-PRESET-SELECTED", "Select another preset before deleting this one.");
                    Write(file, d with { Revision = d.Revision + 1 });
                    Recycle(root, dir); break;
                default: throw new InstanceException("HCSL-INSTANCE-REQUEST", "Unknown instance action.");
            }
        }
        // A revision may be consumed on failed I/O, but published child changes never retain the old revision.
    }
}

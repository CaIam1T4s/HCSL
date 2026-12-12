using HCSL.Core;

namespace HCSL.Infrastructure.Server;

/// <summary>One map pack or map file the deployment produced, described without exposing its absolute path.</summary>
public sealed record MapFile(string RelativePath, long SizeBytes, DateTimeOffset? ModifiedAt);

/// <summary>
/// Builds the map catalog from a deployed game directory: CS2 ships maps as `.vpk` packs (`maps/*.vpk`), custom maps
/// may be loose `.bsp`, and Workshop items live in `maps/workshop/&lt;fileid&gt;/**`. Pure on the file list, so the rules
/// are testable without a real deployment.
/// </summary>
public static class MapCatalogScanner
{
    private const string WorkshopRoot = "maps/workshop/";

    /// <summary>A map pack or a loose map; everything else in the folder is a sidecar, not a map.</summary>
    private static bool IsMapFile(string path) =>
        path.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase);

    public static MapCatalogResult Build(IEnumerable<MapFile> files, int maxEntries = MapCatalogRules.MaxEntries)
    {
        var entries = new Dictionary<string, MapCatalogEntry>(StringComparer.OrdinalIgnoreCase);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // A Workshop folder exists before its download finishes, so remember every folder and mark the ones with no map.
        foreach (var file in files)
        {
            var path = file.RelativePath.Replace('\\', '/');
            if (path.StartsWith(WorkshopRoot, StringComparison.OrdinalIgnoreCase))
            {
                var parts = path[WorkshopRoot.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                var id = parts[0];
                if (!ServerMapRules.TryValidateWorkshopId(id)) continue;
                // The folder counts even when it holds no map yet: that is exactly "downloading or failed".
                folders.Add(id);
                if (!IsMapFile(path) || parts.Length < 2) continue;
                var key = "workshop:" + id;
                if (entries.TryGetValue(key, out var known) && !known.Incomplete) continue;
                entries[key] = new MapCatalogEntry(Name(id), MapCatalogSource.Workshop, id, file.SizeBytes, file.ModifiedAt);
                continue;
            }
            if (!IsMapFile(path)) continue;
            var custom = path.StartsWith("maps/custom/", StringComparison.OrdinalIgnoreCase);
            var name = Path.GetFileNameWithoutExtension(path);
            if (!ServerMapRules.TryValidateStandard(name)) continue;
            // "*_vanity" packs are menu/homepage artwork for a map, not something a server can load.
            if (name.EndsWith("_vanity", StringComparison.OrdinalIgnoreCase)) continue;
            // CS2 bundles "workshop_preview_*" packs: they are official previews of Workshop maps, not the download.
            var source = custom ? MapCatalogSource.Custom
                : name.StartsWith("workshop_preview_", StringComparison.OrdinalIgnoreCase)
                    ? MapCatalogSource.Preview : MapCatalogSource.Standard;
            entries[(source == MapCatalogSource.Custom ? "custom:" : "standard:") + name] =
                new MapCatalogEntry(name, source, null, file.SizeBytes, file.ModifiedAt);
        }
        // Folders that exist but hold no map are shown as incomplete instead of disappearing without a trace.
        foreach (var id in folders)
        {
            var key = "workshop:" + id;
            if (entries.TryGetValue(key, out var found) && !found.Incomplete) continue;
            entries[key] = new MapCatalogEntry(Name(id), MapCatalogSource.Workshop, id, Incomplete: true);
        }
        var ordered = entries.Values
            .OrderBy(e => e.Source)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(1, maxEntries))
            .ToArray();
        var detail = folders.Count == 0 ? "no Workshop folders found" : folders.Count + " Workshop folders";
        return new(ordered, detail);
    }

    public static MapCatalogResult ScanInstance(string dataRoot, string libraryRoot, Guid instanceId)
    {
        var instances = Path.Combine(dataRoot, "instances");
        var entry = Storage.LocalInstanceStore.Load(Storage.LocalInstanceStore.ResolveInstanceDirectory(instances, instanceId), instanceId);
        if (entry.Definition?.ClientExecutable is not { } executable)
        {
            var runtime = Path.Combine(Storage.LocalInstanceStore.ResolveRuntimeDirectory(instances, Path.Combine(libraryRoot, "runtime"), instanceId), "game");
            if (entry.Definition is null || Directory.Exists(runtime)) return Scan(runtime);
            if (!Steam.Cs2ContentStatusReader.Read(libraryRoot).Installed) return new([], "managed-content-not-installed");
            var managed = Scan(Path.Combine(libraryRoot, "server", "game"));
            return managed with { Detail = "managed-content-not-deployed" };
        }
        if (!OperatingSystem.IsWindows()) return new([], "客户端地图目录仅支持 Windows。");
        try
        {
            var runtime = Storage.LocalInstanceStore.ResolveRuntimeDirectory(instances, Path.Combine(libraryRoot, "runtime"), instanceId);
            return ScanClient(Platform.WindowsCs2ClientSource.ResolveGameDirectory(executable),
                additionalWorkshopRoots: [Path.Combine(runtime, "game", "bin", "win64", "steamapps", "workshop", "content", "730")]);
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return new([], "无法读取 CS2 客户端地图目录，请检查客户端路径。");
        }
    }

    /// <summary>Scans a Windows client using Steam's installed depot records and Workshop package indexes as source evidence.</summary>
    internal static MapCatalogResult ScanClient(string gameRoot, string? steamRootOverride = null,
        IEnumerable<string>? additionalWorkshopRoots = null)
    {
        var csgo = Path.Combine(gameRoot, "csgo");
        var steamApps = Directory.GetParent(gameRoot)?.Parent?.Parent?.FullName;
        var steamLibraryRoot = steamApps is null ? null : Directory.GetParent(steamApps)?.FullName;
        var steamRoot = steamRootOverride ?? Platform.WindowsCs2ClientLocator.FindSteamRoot();
        var installed = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (steamApps is not null)
        {
            var depotCaches = new[]
            {
                Path.Combine(steamApps, "depotcache"),
                steamLibraryRoot is null ? "" : Path.Combine(steamLibraryRoot, "depotcache"),
                steamRoot is null ? "" : Path.Combine(steamRoot, "depotcache")
            };
            try { installed = Steam.SteamInstalledMapFiles.Read(steamApps, depotCaches); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.SecurityException) { }
        }
        var workshopRoots = new[] { steamApps is null ? "" : Path.Combine(steamApps, "workshop", "content", "730") }
            .Concat(additionalWorkshopRoots ?? [])
            .Where(path => path.Length > 0)
            .Distinct(PathComparer)
            .ToArray();
        var workshopMaps = ReadWorkshopMapIndex(workshopRoots);
        var scanned = ScanCore(gameRoot, MapCatalogRules.MaxEntries, file =>
        {
            var name = Path.GetFileNameWithoutExtension(file.RelativePath);
            if (!ServerMapRules.TryValidateStandard(name)) return file;
            var relative = "game/csgo/" + file.RelativePath;
            if (installed.TryGetValue(relative, out var size) && size == file.SizeBytes) return file;
            if (workshopMaps.TryGetValue(name, out var ids) && ids.Length == 1)
                return file with { RelativePath = $"maps/workshop/{ids[0]}/{Path.GetFileName(file.RelativePath)}" };
            return file with { RelativePath = "maps/custom/" + Path.GetFileName(file.RelativePath) };
        });
        var entries = scanned.Entries.ToDictionary(entry => entry.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var group in workshopMaps.SelectMany(pair => pair.Value.Select(id => (Map: pair.Key, Id: id)))
                     .GroupBy(item => item.Id, StringComparer.Ordinal))
        {
            var id = group.Key;
            var maps = group.Select(item => item.Map).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var indexSize = workshopRoots.Select(root => Path.Combine(root, id, id + "_dir.vpk"))
                .Where(File.Exists).Select(path => new FileInfo(path).Length).FirstOrDefault();
            var title = workshopRoots.Select(root => Steam.WorkshopPublishData.ReadTitle(
                    Path.Combine(root, id, "publish_data.txt")))
                .FirstOrDefault(value => value is not null) ?? Name(id);
            entries["workshop:" + id] = new MapCatalogEntry(title, MapCatalogSource.Workshop, id,
                indexSize, Incomplete: false, InternalName: maps.FirstOrDefault());
        }
        return scanned with { Entries = entries.Values.OrderBy(entry => entry.Source)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).Take(MapCatalogRules.MaxEntries).ToArray() };
    }

    private static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Scans a deployed game directory; a missing directory is an empty catalog, not an error.</summary>
    public static MapCatalogResult Scan(string gameRoot, int maxEntries = MapCatalogRules.MaxEntries) => ScanCore(gameRoot, maxEntries, null);

    private static MapCatalogResult ScanCore(string gameRoot, int maxEntries, Func<MapFile, MapFile>? classifyRootMap)
    {
        var files = new List<MapFile>();
        var csgo = Path.Combine(gameRoot, "csgo");
        var maps = Path.Combine(csgo, "maps");
        try
        {
            if (Directory.Exists(maps))
            {
                foreach (var file in Directory.EnumerateFiles(maps, "*", SearchOption.TopDirectoryOnly).Where(IsMapFile))
                {
                    var described = Describe(csgo, file);
                    files.Add(classifyRootMap?.Invoke(described) ?? described);
                }
                var workshop = Path.Combine(maps, "workshop");
                if (Directory.Exists(workshop))
                {
                    foreach (var item in Directory.EnumerateDirectories(workshop))
                    {
                        var id = Path.GetFileName(item);
                        var hasMap = false;
                        foreach (var file in Directory.EnumerateFiles(item, "*", SearchOption.AllDirectories).Where(IsMapFile))
                        {
                            hasMap = true;
                            files.Add(Describe(csgo, file));
                            break; // one map per Workshop item is enough to know it is usable
                        }
                        if (!hasMap) files.Add(new MapFile("maps/workshop/" + id + "/", 0, null));
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new([], "catalog scan failed: " + e.GetType().Name);
        }
        return Build(files, maxEntries);
    }

    private static Dictionary<string, string[]> ReadWorkshopMapIndex(IEnumerable<string> workshopRoots)
    {
        var matches = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var workshopRoot in workshopRoots)
        {
            try
            {
                if (!Directory.Exists(workshopRoot)) continue;
                foreach (var item in Directory.EnumerateDirectories(workshopRoot))
                {
                    var id = Path.GetFileName(item);
                    if (!ServerMapRules.TryValidateWorkshopId(id)) continue;
                    var index = Path.Combine(item, id + "_dir.vpk");
                    if (!File.Exists(index)) continue;
                    try
                    {
                        foreach (var map in Steam.VpkMapDirectory.Read(index))
                        {
                            if (!matches.TryGetValue(map, out var ids)) matches[map] = ids = [];
                            ids.Add(id);
                        }
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        return matches.ToDictionary(pair => pair.Key,
            pair => pair.Value.Distinct(StringComparer.Ordinal).ToArray(), StringComparer.OrdinalIgnoreCase);
    }

    private static MapFile Describe(string gameRoot, string file)
    {
        var info = new FileInfo(file);
        var relative = Path.GetRelativePath(gameRoot, file).Replace('\\', '/');
        return new(relative, info.Exists ? info.Length : 0, info.Exists ? info.LastWriteTimeUtc : null);
    }

    private static string Name(string workshopId) => "Workshop #" + workshopId;
}

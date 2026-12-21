using System.Text.Json;
using System.Text.Json.Nodes;
using HCSL.Application.Abstractions;
using HCSL.Core;

namespace HCSL.Infrastructure.Storage;

public enum UserSettingsMode { Standard, Portable }
public sealed record ExternalLibrarySetting(string Name, string Path);

/// <summary>The user settings document. Workspace identities belong to the workspace metadata.</summary>
public sealed record UserSettingsProfile
{
    public const string StandardMode = "standard", PortableMode = "portable";
    public const string SystemTheme = "system", LightTheme = "light", DarkTheme = "dark";
    public const string DefaultAccent = "violet";
    public static readonly string[] AccentKeys = ["neutral", "violet", "blue", "green", "amber", "orange", "coral", "rose"];
    public required UserSettingsMode Mode { get; init; }
    public required string SettingsFilePath { get; init; }
    public string SettingsFileDirectory => Path.GetDirectoryName(SettingsFilePath)!;
    public required string SettingsDirectory { get; init; }
    public required string DataRoot { get; init; }
    public required string LibraryRoot { get; init; }
    public string Theme { get; init; } = SystemTheme;
    public string Accent { get; init; } = DefaultAccent;
    public double BackgroundOpacityPercent { get; init; } = 100;
    public double SidebarTintPercent { get; init; } = 72;
    public double SidebarBlurRadius { get; init; } = 18;
    public string BackgroundAsset { get; init; } = "";
    public string SteamCmdExecutablePath { get; init; } = "";
    public bool SteamCmdInstallIfMissing { get; init; } = true;
    public int SteamCmdLoginTimeoutSeconds { get; init; } = 600;
    public int SteamCmdInstallTimeoutSeconds { get; init; } = 21600;
    public string LogFontFamily { get; init; } = "Cascadia Mono";
    public int LogFontSize { get; init; } = 14;
    public int LogCacheRetentionDays { get; init; } = 30;
    public int LogCacheMaxMiB { get; init; } = 512;
    public string ExitPromptAction { get; init; } = "prompt";
    public int MemoryAllocationMiB { get; init; } = ServerMemoryPolicy.DefaultAllocationMiB;
    public string StartupInstanceId { get; init; } = "";
    public IReadOnlyList<ExternalLibrarySetting> ExternalLibraries { get; init; } = [];
    public string? SelectedExternalLibrary { get; init; }
    private JsonObject source = new();

    public WorkspaceRequest Workspace => new(SettingsDirectory, DataRoot, LibraryRoot);
    public string DiagnosticsDirectory => Mode == UserSettingsMode.Portable || UsesIsolatedDaemon || OperatingSystem.IsWindows()
        ? Path.Combine(SettingsFileDirectory, "logs") : Path.Combine(DataRoot, "logs");
    public string CacheDirectory => Path.Combine(DataRoot, "cache");
    public string DaemonStateDirectory => Mode == UserSettingsMode.Portable || UsesIsolatedDaemon || OperatingSystem.IsWindows()
        ? Path.Combine(SettingsFileDirectory, "daemon") : Path.Combine(Xdg("XDG_STATE_HOME", Path.Combine(".local", "state")), "hcsl", "daemon");
    public bool UsesIsolatedDaemon => Mode == UserSettingsMode.Portable || !string.Equals(SettingsFilePath,
        Path.Combine(StandardDirectory, "settings.json"), LocalPaths.Comparison);

    public static string StandardDirectory => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HCSL")
        : Path.Combine(Xdg("XDG_CONFIG_HOME", ".config"), "hcsl");
    private static string Xdg(string variable, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return !string.IsNullOrWhiteSpace(value) && Path.IsPathFullyQualified(value) ? value
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fallback);
    }

    public static UserSettingsProfile Discover(string? settingsFileOverride = null,
        string? applicationDirectory = null, string? standardDirectory = null)
    {
        var explicitFile = settingsFileOverride ?? Environment.GetEnvironmentVariable("HCSL_SETTINGS_FILE");
        if (!string.IsNullOrWhiteSpace(explicitFile)) return Load(Path.GetFullPath(explicitFile));
        var portableFile = Path.Combine(applicationDirectory ?? AppContext.BaseDirectory, "settings.json");
        // Only an explicit portable marker selects the application directory.
        if (File.Exists(portableFile) && Text(ReadDocument(portableFile), "storage.mode", StandardMode) == PortableMode)
            return Load(portableFile);
        var standardFile = Path.Combine(standardDirectory ?? StandardDirectory, "settings.json");
        return Load(standardFile);
    }

    public static UserSettingsProfile Defaults(UserSettingsMode mode, string? filePath = null)
    {
        var file = Path.GetFullPath(filePath ?? Path.Combine(mode == UserSettingsMode.Portable
            ? AppContext.BaseDirectory : StandardDirectory, "settings.json"));
        var directory = Path.GetDirectoryName(file)!;
        var systemStandard = mode == UserSettingsMode.Standard &&
            string.Equals(directory, Path.GetFullPath(StandardDirectory), LocalPaths.Comparison);
        return new()
        {
            Mode = mode, SettingsFilePath = file, SettingsDirectory = Path.Combine(directory, ".workspace"),
            DataRoot = systemStandard && OperatingSystem.IsLinux()
                ? Path.Combine(Xdg("XDG_DATA_HOME", Path.Combine(".local", "share")), "hcsl") : Path.Combine(directory, "data"),
            LibraryRoot = systemStandard ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "HCSL-Library")
                : Path.Combine(directory, "library")
        };
    }

    public static UserSettingsProfile Load(string filePath)
    {
        var file = Path.GetFullPath(filePath);
        var node = File.Exists(file) ? ReadDocument(file) : new JsonObject();
        var mode = Text(node, "storage.mode", StandardMode) == PortableMode ? UserSettingsMode.Portable : UserSettingsMode.Standard;
        var defaults = Defaults(mode, file);
        // Old workspace settings are read without changing ownership or creating replacement roots.
        var legacyRoot = OperatingSystem.IsLinux() ? defaults.SettingsFileDirectory
            : Path.Combine(defaults.SettingsFileDirectory, "config");
        var legacyFile = Path.Combine(legacyRoot, "settings.json");
        WorkspaceRequest? legacy = null;
        if (File.Exists(Path.Combine(defaults.SettingsDirectory, LocalWorkspaceManager.BindingsFileName)))
            legacy = LocalPaths.Defaults(defaults.SettingsDirectory);
        else if (File.Exists(legacyFile) && ReadDocument(legacyFile).ContainsKey("FormatVersion") &&
            !Directory.Exists(defaults.SettingsDirectory))
            legacy = LocalPaths.Defaults(legacyRoot);
        var result = defaults with
        {
            source = node,
            SettingsDirectory = legacy?.SettingsRoot ?? defaults.SettingsDirectory,
            DataRoot = Resolve(Text(node, "storage.dataRoot", legacy?.DataRoot ?? defaults.DataRoot), defaults.SettingsFileDirectory),
            LibraryRoot = Resolve(Text(node, "storage.libraryRoot", legacy?.LibraryRoot ?? defaults.LibraryRoot), defaults.SettingsFileDirectory),
            Theme = Text(node, "appearance.theme", SystemTheme) switch { LightTheme => LightTheme, DarkTheme => DarkTheme, _ => SystemTheme },
            Accent = NormalizeAccent(Text(node, "appearance.accent", DefaultAccent)),
            BackgroundOpacityPercent = Number(node, "appearance.backgroundOpacityPercent", 100, 0, 100),
            SidebarTintPercent = Number(node, "appearance.sidebarTintPercent", 72, 0, 100),
            SidebarBlurRadius = Number(node, "appearance.sidebarBlurRadius", 18, 0, 32),
            BackgroundAsset = OptionalPath(node, "appearance.backgroundAsset", defaults.SettingsFileDirectory),
            SteamCmdExecutablePath = OptionalPath(node, "steamcmd.executablePath", defaults.SettingsFileDirectory),
            SteamCmdInstallIfMissing = Value(node, "steamcmd.installIfMissing", true),
            SteamCmdLoginTimeoutSeconds = Math.Clamp(Value(node, "steamcmd.loginTimeoutSeconds", 600), 1, 3600),
            SteamCmdInstallTimeoutSeconds = Math.Clamp(Value(node, "steamcmd.installTimeoutSeconds", 21600), 1, 86400),
            LogFontFamily = Text(node, "logs.fontFamily", "Cascadia Mono"),
            LogFontSize = Math.Clamp(Value(node, "logs.fontSize", 14), 8, 32),
            LogCacheRetentionDays = Math.Clamp(Value(node, "logs.retentionDays", 30), 1, 3650),
            LogCacheMaxMiB = Math.Clamp(Value(node, "logs.maxMiB", 512), 16, 102400),
            ExitPromptAction = NormalizeExitPromptAction(Text(node, "appearance.exitPromptAction", "prompt")),
            MemoryAllocationMiB = ServerMemoryPolicy.NormalizeAllocation(Value(node, "server.memoryAllocationMiB", ServerMemoryPolicy.DefaultAllocationMiB)),
            StartupInstanceId = Guid.TryParse(Text(node, "startup.instanceId", ""), out var id) && id != Guid.Empty ? id.ToString("D") : "",
            ExternalLibraries = node["storage.externalLibraries"] is JsonArray libraries
                ? libraries.OfType<JsonObject>().Where(item => Text(item, "path", "").Length > 0)
                    .Select(item => new ExternalLibrarySetting(Text(item, "name", "实例库"), Resolve(Text(item, "path", ""), defaults.SettingsFileDirectory)))
                    .DistinctBy(item => item.Path, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).ToArray() : [],
            SelectedExternalLibrary = Text(node, "storage.selectedExternalLibrary", "") is { Length: > 0 } selected
                ? Resolve(selected, defaults.SettingsFileDirectory) : null
        };
        return result;
    }

    public UserSettingsProfile PrepareStorage()
    {
        var target = Path.Combine(SettingsFileDirectory, ".workspace");
        if (string.Equals(SettingsDirectory, target, LocalPaths.Comparison)) return this;
        Directory.CreateDirectory(SettingsFileDirectory);
        // This lock serializes new frontends migrating metadata; the workspace lease refuses active tasks.
        using var migration = LocalPaths.CreateFile(Path.Combine(SettingsFileDirectory, ".settings-migration.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (Directory.Exists(target))
            throw new WorkspaceException("HCSL-MIGRATION", "Both legacy and new workspace metadata exist; select the original workspace explicitly.");
        using (new LocalWorkspaceManager().Acquire(Workspace)) { }
        var legacyFile = Path.Combine(SettingsDirectory, "settings.json");
        var legacyBindings = File.Exists(legacyFile) ? legacyFile : Path.Combine(SettingsDirectory, LocalWorkspaceManager.BindingsFileName);
        var bindings = ReadDocument(legacyBindings);
        bindings["DataRoot"] = DataRoot;
        bindings["LibraryRoot"] = LibraryRoot;
        var sameRoot = string.Equals(SettingsDirectory, SettingsFileDirectory, LocalPaths.Comparison);
        if (sameRoot)
        {
            Directory.CreateDirectory(target);
            File.Move(Path.Combine(SettingsDirectory, "workspace.json"), Path.Combine(target, "workspace.json"));
        }
        else Directory.Move(SettingsDirectory, target);
        var moved = this with { SettingsDirectory = target, source = (JsonObject)source.DeepClone() };
        foreach (var key in new[] { "FormatVersion", "DataRoot", "LibraryRoot", "DataId", "LibraryId" }) moved.source.Remove(key);
        AtomicWrite(Path.Combine(target, LocalWorkspaceManager.BindingsFileName), bindings.ToJsonString());
        if (!sameRoot) File.Delete(Path.Combine(target, "settings.json"));
        moved.Save();
        return moved;
    }

    /// <summary>Called by a newly owned daemon before accepting requests.</summary>
    public void PrepareWorkspace()
    {
        if (!Directory.Exists(SettingsDirectory) || !File.Exists(Path.Combine(SettingsDirectory, LocalWorkspaceManager.BindingsFileName)) &&
            !File.Exists(Path.Combine(SettingsDirectory, "settings.json")))
        {
            using (new LocalWorkspaceManager().Acquire(Workspace)) { }
            return;
        }
        var configured = LocalPaths.Defaults(SettingsDirectory);
        if (!string.Equals(configured.DataRoot, DataRoot, LocalPaths.Comparison))
            throw new WorkspaceException("HCSL-MIGRATION", "Moving the data root requires an explicit workspace migration.");
        if (string.Equals(configured.LibraryRoot, LibraryRoot, LocalPaths.Comparison)) return;
        new LocalWorkspaceManager().RebindLibrary(configured, LibraryRoot);
    }

    public UserSettingsProfile WithMode(UserSettingsMode mode, string? targetFile = null)
    {
        var defaults = Defaults(mode, targetFile);
        var stored = File.Exists(defaults.SettingsFilePath) ? Load(defaults.SettingsFilePath) : defaults;
        var combined = (JsonObject)stored.source.DeepClone();
        foreach (var item in source) combined[item.Key] = item.Value?.DeepClone();
        return this with
        {
            Mode = mode, SettingsFilePath = defaults.SettingsFilePath, SettingsDirectory = stored.SettingsDirectory,
            DataRoot = stored.DataRoot, LibraryRoot = stored.LibraryRoot, source = combined
        };
    }


    public void Save()
    {
        Directory.CreateDirectory(SettingsFileDirectory);
        var node = (JsonObject)source.DeepClone();
        node["storage.mode"] = Mode == UserSettingsMode.Portable ? PortableMode : StandardMode;
        node["storage.dataRoot"] = StorePath(DataRoot);
        node["storage.libraryRoot"] = StorePath(LibraryRoot);
        node["storage.selectedExternalLibrary"] = SelectedExternalLibrary is { } selected ? StorePath(selected) : null;
        node["appearance.theme"] = Theme;
        node["appearance.accent"] = Accent;
        node["appearance.backgroundOpacityPercent"] = BackgroundOpacityPercent;
        node["appearance.sidebarTintPercent"] = SidebarTintPercent;
        node["appearance.sidebarBlurRadius"] = SidebarBlurRadius;
        node["appearance.backgroundAsset"] = BackgroundAsset.Length == 0 ? "" : StorePath(BackgroundAsset);
        node["steamcmd.executablePath"] = SteamCmdExecutablePath.Length == 0 ? "" : StorePath(SteamCmdExecutablePath);
        node["steamcmd.installIfMissing"] = SteamCmdInstallIfMissing;
        node["steamcmd.loginTimeoutSeconds"] = SteamCmdLoginTimeoutSeconds;
        node["steamcmd.installTimeoutSeconds"] = SteamCmdInstallTimeoutSeconds;
        node["logs.fontFamily"] = LogFontFamily;
        node["logs.fontSize"] = LogFontSize;
        node["logs.retentionDays"] = LogCacheRetentionDays;
        node["logs.maxMiB"] = LogCacheMaxMiB;
        node["appearance.exitPromptAction"] = ExitPromptAction;
        node["server.memoryAllocationMiB"] = MemoryAllocationMiB;
        node["startup.instanceId"] = StartupInstanceId;
        var libraries = new JsonArray();
        foreach (var item in ExternalLibraries)
            libraries.Add((JsonNode)new JsonObject { ["name"] = item.Name, ["path"] = StorePath(item.Path) });
        node["storage.externalLibraries"] = libraries;
        AtomicWrite(SettingsFilePath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static void AtomicWrite(string file, string contents)
    {
        LocalPaths.RejectLink(file);
        var temporary = file + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = LocalPaths.CreateFile(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var writer = new StreamWriter(stream, leaveOpen: true);
                writer.Write(contents); writer.Flush(); stream.Flush(true);
            }
            File.Move(temporary, file, true);
        }
        finally { File.Delete(temporary); }
    }

    private string StorePath(string path) => Mode == UserSettingsMode.Portable && LocalPaths.Contains(SettingsFileDirectory, path)
        ? Path.GetRelativePath(SettingsFileDirectory, path).Replace(Path.DirectorySeparatorChar, '/') : path;
    private static string OptionalPath(JsonObject node, string key, string directory) => Text(node, key, "") is { Length: > 0 } value ? Resolve(value, directory) : "";
    private static string Resolve(string path, string directory) => Path.GetFullPath(path, directory);
    private static JsonObject ReadDocument(string file)
    {
        LocalPaths.RejectLink(file);
        try { return JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new InvalidDataException("Settings must be a JSON object: " + file); }
        catch (JsonException error) { throw new InvalidDataException("Cannot read settings JSON: " + file, error); }
    }
    private static string NormalizeAccent(string value) => AccentKeys.Contains(value, StringComparer.OrdinalIgnoreCase)
        ? value.ToLowerInvariant() : DefaultAccent;
    private static string NormalizeExitPromptAction(string value) => value is "direct" or "stop" ? value : "prompt";
    private static T Value<T>(JsonObject node, string key, T fallback) => node[key] is JsonValue value && value.TryGetValue<T>(out var result) ? result : fallback;
    private static string Text(JsonObject node, string key, string fallback) => Value(node, key, fallback);
    private static double Number(JsonObject node, string key, double fallback, double min, double max)
    {
        var number = Value(node, key, fallback);
        return double.IsFinite(number) ? Math.Clamp(number, min, max) : fallback;
    }
}

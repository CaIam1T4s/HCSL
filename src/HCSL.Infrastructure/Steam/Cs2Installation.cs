using System.Text.Json;
using System.Text.RegularExpressions;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Steam;

/// <summary>Installation state is separate from Steam's resumable content. Never delete partial downloads.</summary>
internal sealed class Cs2Installation(WorkspaceLayout layout, Action<WorkspaceLayout, string, Guid>? refreshBaseline = null)
{
    internal sealed record State(int FormatVersion, int AppId, string Status, string? BuildId = null);
    internal sealed record TimestampBaseline(string BuildId, Dictionary<string, DateTime> Files);
    private string Metadata => Path.Combine(layout.LibraryRoot, ".hcsl", "cs2-install.json");
    private string Baseline => Path.Combine(layout.LibraryRoot, ".hcsl", "cs2-content-timestamps.json");
    private bool begun, completed;
    private State? previousState;
    private Dictionary<string, DateTime>? beforeValidation;
    private string? previousVerifiedBuild;

    internal void Begin(bool validation = false)
    {
        if (layout.ServerRoot.Any(char.IsControl) || layout.ServerRoot.Contains('"'))
            throw new SteamCmdException("HCSL-CS2-PATH", "Installation path contains unsupported characters.");
        LocalPaths.RejectLink(layout.ServerRoot);
        LocalPaths.RejectLink(Metadata);
        if (File.Exists(Metadata))
        {
            State? state;
            try { state = JsonSerializer.Deserialize(File.ReadAllText(Metadata), SteamCmdJsonContext.Default.State); }
            catch (JsonException) { throw new SteamCmdException("HCSL-CS2-STATE", "Installation metadata needs inspection."); }
            if (state is not { FormatVersion: 1, AppId: 730 } || state.Status is not ("Installing" or "Incomplete" or "Ready" or "ValidationInterrupted"))
                throw new SteamCmdException("HCSL-CS2-STATE", "Unknown installation metadata; nothing was overwritten.");
            previousState = state;
            if (validation && state.Status is ("Ready" or "ValidationInterrupted") &&
                long.TryParse(state.BuildId, out var build) && build > 0)
            {
                previousVerifiedBuild = state.BuildId;
                if (state.Status == "Ready") beforeValidation = ReadTimestamps(state.BuildId!);
            }
        }
        else if (Directory.EnumerateFileSystemEntries(layout.ServerRoot).Any())
            throw new SteamCmdException("HCSL-CS2-UNMANAGED", "The nonempty server directory is not an HCSL installation; import is not implemented.");
        Write(new(1, 730, "Installing"));
        begun = true;
    }

    /// <summary>Marks the install Ready, then tries to refresh the local baseline.</summary>
    /// <returns>A warning when the baseline could not be written; the installation itself is still Ready.</returns>
    internal string? Complete(Guid operationId, Action? checkingBaseline = null)
    {
        var binary = OperatingSystem.IsWindows() ? "game/bin/win64/cs2.exe" : "game/bin/linuxsteamrt64/cs2";
        RequireFile(binary);
        var info = File.ReadAllText(RequireFile("game/csgo/steam.inf"));
        var manifest = File.ReadAllText(RequireFile("steamapps/appmanifest_730.acf"));
        var build = Regex.Match(manifest, "\"buildid\"\\s*\"([0-9]+)\"", RegexOptions.IgnoreCase);
        if (!Regex.IsMatch(info, @"(?im)^\s*appid\s*=\s*730\s*$") ||
            !Regex.IsMatch(manifest, "\"appid\"\\s*\"730\"", RegexOptions.IgnoreCase) ||
            !Regex.IsMatch(manifest, "\"StateFlags\"\\s*\"4\"", RegexOptions.IgnoreCase) ||
            !build.Success || !long.TryParse(build.Groups[1].Value, out var buildId) || buildId <= 0)
            throw new SteamCmdException("HCSL-CS2-FILES", "CS2 installation metadata is missing or incomplete.");
        SaveTimestamps(build.Groups[1].Value);
        Write(new(1, 730, "Ready", build.Groups[1].Value));
        completed = true;
        checkingBaseline?.Invoke();
        try { (refreshBaseline ?? ((l, b, o) => RuntimeDeploymentService.RefreshLocalBaseline(l, b, o)))(layout, build.Groups[1].Value, operationId); }
        catch (Exception e) when (e is DeploymentException or IOException or UnauthorizedAccessException)
        { return "HCSL-CS2-BASELINE-PENDING: CS2 is Ready but the startup baseline was not refreshed; run 'hcsl baseline refresh --yes' before deploying (" + e.Message + ")"; }
        return null;
    }

    private string RequireFile(string relative)
    {
        var path = layout.ServerRoot;
        foreach (var part in relative.Split('/'))
        {
            path = Path.Combine(path, part);
            LocalPaths.RejectLink(path);
        }
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0 || file.Length > (relative.EndsWith("cs2") || relative.EndsWith(".exe") ? long.MaxValue : 1024 * 1024))
            throw new SteamCmdException("HCSL-CS2-FILES", "Required CS2 files are missing or invalid.");
        return path;
    }

    internal void Finish(bool cancelled, bool commandMayHaveRun, bool stopped = false)
    {
        if (!begun || completed) return;
        // If this write itself fails, Installing remains a conservative non-ready state.
        try
        {
            if (!commandMayHaveRun)
            {
                if (previousState is not null) Write(previousState);
                else { LocalPaths.RejectLink(Metadata); File.Delete(Metadata); }
                return;
            }
            if (cancelled && stopped && beforeValidation is { } before && GameTimestamps() is { } after &&
                before.Count == after.Count && before.All(item => after.TryGetValue(item.Key, out var timestamp) && timestamp == item.Value) &&
                ManifestStillReady(previousVerifiedBuild!))
            {
                Write(previousState!);
                return;
            }
            Write(cancelled && previousVerifiedBuild is not null
                ? new(1, 730, "ValidationInterrupted", previousVerifiedBuild)
                : new(1, 730, "Incomplete"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceException) { }
    }

    private bool ManifestStillReady(string buildId)
    {
        try
        {
            var manifest = File.ReadAllText(RequireFile("steamapps/appmanifest_730.acf"));
            return Regex.IsMatch(manifest, "\"appid\"\\s*\"730\"", RegexOptions.IgnoreCase) &&
                Regex.IsMatch(manifest, "\"StateFlags\"\\s*\"4\"", RegexOptions.IgnoreCase) &&
                Regex.IsMatch(manifest, "\"buildid\"\\s*\"" + Regex.Escape(buildId) + "\"", RegexOptions.IgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceException or SteamCmdException)
        { return false; }
    }

    private Dictionary<string, DateTime>? ReadTimestamps(string buildId)
    {
        try
        {
            LocalPaths.RejectLink(Baseline);
            using var stream = File.OpenRead(Baseline);
            if (stream.Length > 16 * 1024 * 1024) return null;
            var baseline = JsonSerializer.Deserialize(stream, SteamCmdJsonContext.Default.TimestampBaseline);
            return baseline?.BuildId == buildId && baseline.Files is { Count: > 0 } ? baseline.Files : null;
        }
        catch (FileNotFoundException) { return GameTimestamps(); } // Compatibility with installations verified before timestamps were recorded.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceException or JsonException) { return null; }
    }

    private void SaveTimestamps(string buildId)
    {
        try
        {
            LocalPaths.RejectLink(Baseline);
            // An empty inventory records that this successful install lacked a usable timestamp baseline.
            WriteRecord(Baseline, new TimestampBaseline(buildId, GameTimestamps() ?? []), SteamCmdJsonContext.Default.TimestampBaseline);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceException) { }
    }

    private Dictionary<string, DateTime>? GameTimestamps()
    {
        var game = Path.Combine(layout.ServerRoot, "game");
        var files = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        try
        {
            LocalPaths.RejectLink(layout.ServerRoot);
            var pending = new Stack<string>();
            pending.Push(game);
            while (pending.TryPop(out var directory))
            {
                LocalPaths.RejectLink(directory);
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) return null;
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(path);
                    else files.Add(Path.GetRelativePath(game, path), File.GetLastWriteTimeUtc(path));
                }
            }
            return files.Count == 0 ? null : files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkspaceException) { return null; }
    }

    private void Write(State value) => WriteRecord(Metadata, value, SteamCmdJsonContext.Default.State);

    private static void WriteRecord<T>(string path, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        LocalPaths.RejectLink(path);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = LocalPaths.CreateFile(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, value, type);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

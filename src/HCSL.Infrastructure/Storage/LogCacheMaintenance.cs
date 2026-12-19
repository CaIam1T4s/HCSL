using HCSL.Application.Abstractions;
using HCSL.Core;

namespace HCSL.Infrastructure.Storage;

/// <summary>Removes only HCSL-owned diagnostics and cache files according to the user profile.</summary>
public static class LogCacheMaintenance
{
    public static void Cleanup(UserSettingsProfile profile)
    {
        var roots = new[] { profile.DiagnosticsDirectory, profile.CacheDirectory };
        var files = roots.SelectMany(EnumerateFiles).ToList();
        var cutoff = DateTime.UtcNow.AddDays(-profile.LogCacheRetentionDays);
        var protectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "host.log", "daemon.log" };
        foreach (var file in files.ToArray())
        {
            if (IsProtected(file, profile.DiagnosticsDirectory, protectedNames)) continue;
            if (file.LastWriteTimeUtc >= cutoff) continue;
            TryDelete(file.FullName);
            files.Remove(file);
        }

        var maxBytes = profile.LogCacheMaxMiB * 1024L * 1024L;
        var total = files.Sum(file => Math.Max(0, file.Length));
        if (total <= maxBytes) return;
        foreach (var file in files.OrderBy(file => file.LastWriteTimeUtc).ThenBy(file => file.FullName, StringComparer.OrdinalIgnoreCase))
        {
            if (IsProtected(file, profile.DiagnosticsDirectory, protectedNames)) continue;
            var length = Math.Max(0, file.Length);
            if (!TryDelete(file.FullName)) continue;
            total -= length;
            if (total <= maxBytes) break;
        }
    }

    private static bool IsProtected(FileInfo file, string diagnostics, HashSet<string> names) =>
        LocalPaths.Contains(diagnostics, file.DirectoryName ?? "") && names.Contains(file.Name);

    private static IEnumerable<FileInfo> EnumerateFiles(string root)
    {
        if (!Directory.Exists(root)) yield break;
        try { LocalPaths.RejectLink(root); }
        catch (WorkspaceException) { yield break; }
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            FileInfo[] files;
            DirectoryInfo[] children;
            try
            {
                files = directory.GetFiles();
                children = directory.GetDirectories();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { continue; }
            foreach (var file in files)
            {
                if (file.LinkTarget is null) yield return file;
            }
            foreach (var child in children)
            {
                if (child.LinkTarget is null) pending.Push(child);
            }
        }
    }

    private static bool TryDelete(string path)
    {
        try { File.Delete(path); return true; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }
}

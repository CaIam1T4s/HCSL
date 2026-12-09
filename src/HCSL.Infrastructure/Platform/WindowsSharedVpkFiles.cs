using System.IO.Compression;
using System.Runtime.InteropServices;

namespace HCSL.Infrastructure.Platform;

/// <summary>Copies private Steam-client runtime files and shares immutable VPK data on NTFS.</summary>
internal static class WindowsSharedVpkFiles
{
    internal const long FreeSpaceReserve = 5L * 1024 * 1024 * 1024;
    private static readonly HashSet<string> ExcludedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "workshop", "logs", "recordings", "addons"
    };

    internal sealed record CopyPlan(FileInfo[] Files, long CopyBytes, int SharedArchives, long FreeBytes);

    internal static CopyPlan Inspect(string game, string target, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var drive = new DriveInfo(Path.GetPathRoot(target)!);
        if (!drive.DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase))
            throw new IOException("客户端轻量部署要求源目录和目标目录位于同一个 NTFS 卷。");
        var files = new List<FileInfo>();
        foreach (var file in SourceFiles(game))
        {
            cancellationToken.ThrowIfCancellationRequested();
            files.Add(file);
        }
        long copyBytes = 0;
        foreach (var file in files)
        {
            if (!IsVpk(file)) copyBytes += file.Length;
            else if (file.IsReadOnly) throw new IOException("源 VPK 为只读文件，无法保证在不修改源属性的情况下清理链接。");
        }
        var linkCount = files.Count(IsVpk);
        if (linkCount == 0) throw new IOException("客户端轻量部署至少需要一个可共享的 VPK 文件。");
        var freeBefore = drive.AvailableFreeSpace;
        if (freeBefore < checked(copyBytes + FreeSpaceReserve))
            throw new IOException($"客户端轻量部署需要复制约 {Size(copyBytes)}，并预留至少 5 GiB；当前可用 {Size(freeBefore)}。");

        return new(files.ToArray(), copyBytes, linkCount, freeBefore);
    }

    internal static string Populate(string game, string stage, CancellationToken cancellationToken = default,
        Action<int, int>? progress = null)
    {
        var plan = Inspect(game, stage, cancellationToken);
        var completed = 0;
        foreach (var file in plan.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destination = Path.Combine(stage, "game", Path.GetRelativePath(game, file.FullName));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            if (IsVpk(file))
            {
                // A failed hard link must never fall back to copying a multi-gigabyte archive.
                if (!CreateHardLink(destination, file.FullName, 0))
                    throw new IOException($"无法共享 {file.Name}（Win32 {Marshal.GetLastWin32Error()}）。");
            }
            else
            {
                var copy = file.CopyTo(destination);
                if (copy.IsReadOnly) copy.IsReadOnly = false;
            }
            completed++;
            if (completed % 64 == 0 || completed == plan.Files.Length) progress?.Invoke(completed, plan.Files.Length);
        }
        var diskDelta = Math.Max(0, plan.FreeBytes - new DriveInfo(Path.GetPathRoot(stage)!).AvailableFreeSpace);
        return $"共享 {plan.SharedArchives} 个 VPK，独立复制 {Size(plan.CopyBytes)}，实测新增占用约 {Size(diskDelta)}。";
    }

    internal static void DeleteOwnedTree(string stage)
    {
        try { Directory.Delete(stage, recursive: true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"客户端运行目录未完全清理：{stage}", error);
        }
    }

    private static bool IsOptionalClientAsset(string game, FileInfo file)
    {
        // Keep VPKs and all untested roots. These loose client resources were excluded in the two-map probe.
        if (IsVpk(file)) return false;
        var path = Path.GetRelativePath(game, file.FullName).Replace('\\', '/');
        return OptionalClientRoots.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] OptionalClientRoots =
    [
        "csgo/panorama/images/", "csgo/panorama/videos/", "csgo/panorama/fonts/",
        "csgo/_iconcache/", "csgo_lv/_iconcache/", "csgo/shadercache/", "csgo_addons/workshop_items/"
    ];

    internal static IEnumerable<FileInfo> SourceFiles(string game) => EnumerateGameFiles(game).Where(file => !IsOptionalClientAsset(game, file));

    private static IEnumerable<FileInfo> EnumerateGameFiles(string root)
    {
        var directory = new DirectoryInfo(root);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("客户端轻量部署不会跟随符号链接或目录联接。");
        foreach (var child in directory.EnumerateFileSystemInfos())
        {
            if (child is DirectoryInfo dir && ExcludedDirectories.Contains(dir.Name)) continue;
            if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("客户端轻量部署不会跟随符号链接或目录联接。");
            if (child is DirectoryInfo sub)
            {
                foreach (var file in EnumerateGameFiles(sub.FullName)) yield return file;
            }
            else if (child is FileInfo file && !IsExcludedFile(file)) yield return file;
        }
    }

    private static bool IsExcludedFile(FileInfo file)
    {
        if (file.Name.EndsWith(".dem", StringComparison.OrdinalIgnoreCase) ||
            file.Name.EndsWith(".dem.bak", StringComparison.OrdinalIgnoreCase) ||
            file.Name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) return true;
        if (!file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            using var archive = ZipFile.OpenRead(file.FullName);
            var entries = archive.Entries.Where(entry => entry.Name.Length != 0).ToArray();
            return entries.Length > 0 && entries.All(entry => entry.Name.EndsWith(".dem", StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException) { return false; } // Preserve archives whose contents cannot be verified.
    }

    private static bool IsVpk(FileInfo file) => file.Extension.Equals(".vpk", StringComparison.OrdinalIgnoreCase);
    private static string Size(long bytes) => $"{bytes / 1073741824d:F2} GiB";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string destination, string existing, nint reserved);
}

#if DEBUG
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace HCSL.Infrastructure.Platform;

/// <summary>Creates a disposable NTFS runtime without changing the managed deployment state.</summary>
public static class WindowsSharedVpkProbe
{
    private const long FreeSpaceReserve = 5L * 1024 * 1024 * 1024;
    private static readonly HashSet<string> ExcludedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "workshop", "logs", "recordings", "addons"
    };

    public static string Run(string executable)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var game = WindowsCs2ConsoleProbe.ResolveGameDirectory(executable);
        var volume = Path.GetPathRoot(game) ?? throw new IOException("无法确定 CS2 所在卷。");
        var drive = new DriveInfo(volume);
        if (!drive.DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase))
            throw new IOException("共享 VPK 测试要求源目录和临时目录位于同一个 NTFS 卷。");
        var files = EnumerateGameFiles(game).ToArray();
        long copyBytes = 0;
        foreach (var file in files)
        {
            if (!IsVpk(file)) copyBytes += file.Length;
            else if (file.IsReadOnly) throw new IOException("源 VPK 为只读文件，无法保证在不修改源属性的情况下清理链接。");
        }
        var linkCount = files.Count(IsVpk);
        if (linkCount == 0) throw new IOException("未找到可共享的 VPK 文件。");
        var freeBefore = drive.AvailableFreeSpace;
        if (freeBefore < checked(copyBytes + FreeSpaceReserve))
            throw new IOException($"测试需复制约 {Size(copyBytes)}，并预留至少 5 GiB；当前可用 {Size(freeBefore)}。");

        var stage = Path.Combine(volume, "hcsl-shared-vpk-probe-" + Guid.NewGuid().ToString("N"));
        var stageGame = Path.Combine(stage, "game");
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var file in files)
            {
                var destination = Path.Combine(stageGame, Path.GetRelativePath(game, file.FullName));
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
            }
            var diskDelta = Math.Max(0, freeBefore - drive.AvailableFreeSpace);
            var result = WindowsCs2ConsoleProbe.Run(Path.Combine(stageGame, "bin", "win64", "cs2.exe"));
            return $"{result} 共享 {linkCount} 个 VPK，独立复制 {Size(copyBytes)}，实测临时占用约 {Size(diskDelta)}。";
        }
        finally
        {
            try { Directory.Delete(stage, recursive: true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"测试目录未完全清理：{stage}", error);
            }
        }
    }

    private static IEnumerable<FileInfo> EnumerateGameFiles(string root)
    {
        var directory = new DirectoryInfo(root);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("共享 VPK 测试不会跟随符号链接或目录联接。");
        foreach (var child in directory.EnumerateFileSystemInfos())
        {
            if (child is DirectoryInfo dir && ExcludedDirectories.Contains(dir.Name)) continue;
            if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("共享 VPK 测试不会跟随符号链接或目录联接。");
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
#endif

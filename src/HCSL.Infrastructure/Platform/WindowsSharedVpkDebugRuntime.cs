#if DEBUG
using System.Security.Cryptography;
using System.Text;

namespace HCSL.Infrastructure.Platform;

/// <summary>Two explicit test slots, wholly separate from the managed runtime and daemon.</summary>
public static class WindowsSharedVpkDebugRuntime
{
    private const string Marker = ".hcsl-debug-vpk";
    private const string Version = "HCSL-Debug-SharedVpk:1";

    public static string Execute(string action, string executable, string slot, Func<Task<string?>> input, Action<string> report)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (slot is not ("A" or "B")) throw new ArgumentException("仅支持测试槽位 A 和 B。");
        var game = WindowsCs2DebugConsole.ResolveGameDirectory(executable);
        var volume = Path.GetPathRoot(game)!;
        var root = Path.Combine(volume, "HCSL-Debug-SharedVpk");
        RejectReparse(root);
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, slot);
        var lockPath = Path.Combine(root, slot + ".lock");
        RejectReparse(path);
        RejectReparse(lockPath);
        using var slotLock = OpenSlot(lockPath);

        if (action == "deploy") return Deploy(game, path);
        var marker = Path.Combine(path, Marker);
        RejectReparse(marker);
        if (!File.Exists(marker)) throw new IOException($"槽位 {slot} 尚未部署，或目标目录不属于此测试。");
        var receipt = File.ReadAllLines(marker);
        if (receipt is not [Version, var source, var fingerprint] || !source.Equals(game, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"槽位 {slot} 不属于所选的 CS2 安装。");
        if (action == "delete")
        {
            WindowsSharedVpkFiles.DeleteOwnedTree(path);
            return $"已删除测试槽位 {slot}；不会删除 Steam 源文件。";
        }
        if (action != "start") throw new ArgumentException("未知的共享 VPK 测试操作。");
        if (fingerprint != Fingerprint(game)) throw new IOException("Steam 源文件已变化，请删除并重新部署此测试槽位。");
        var runtimeExe = Path.Combine(path, "game", "bin", "win64", "cs2.exe");
        var log = Path.Combine(path, "console.log");
        RejectReparse(log);
        return WindowsCs2DebugConsole.Run(runtimeExe, slot == "A" ? 27025 : 27026,
            slot == "A" ? "de_dust2" : "de_mirage", input, report, log);
    }

    private static FileStream OpenSlot(string path)
    {
        try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException error) { throw new IOException("测试槽位正在运行或被其他操作使用，请先停服。", error); }
    }

    private static string Deploy(string game, string path)
    {
        if (Directory.Exists(path) || File.Exists(path)) throw new IOException("测试槽位已存在；请先启动现有槽位或删除后重新部署。");
        var fingerprint = Fingerprint(game);
        var stage = path + ".stage-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            var summary = WindowsSharedVpkFiles.Populate(game, stage);
            if (fingerprint != Fingerprint(game)) throw new IOException("Steam 源文件在部署期间发生变化；请暂停更新后重试。");
            File.WriteAllLines(Path.Combine(stage, Marker), [Version, game, fingerprint]);
            Directory.Move(stage, path);
            return $"已部署：{path}。{summary}";
        }
        finally { if (Directory.Exists(stage)) WindowsSharedVpkFiles.DeleteOwnedTree(stage); }
    }

    private static string Fingerprint(string game)
    {
        // Detect version/metadata changes without reading tens of GiB. Hard links are not immutable snapshots.
        var data = WindowsSharedVpkFiles.SourceFiles(game).Where(file =>
            file.Extension.Equals(".vpk", StringComparison.OrdinalIgnoreCase) || file.Name is "steam.inf" or "cs2.exe")
            .OrderBy(file => file.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(file => $"{Path.GetRelativePath(game, file.FullName)}\t{file.Length}\t{file.LastWriteTimeUtc.Ticks}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', data))));
    }

    private static void RejectReparse(string path)
    {
        if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("测试目录或标记不能是符号链接或目录联接。");
    }
}
#endif

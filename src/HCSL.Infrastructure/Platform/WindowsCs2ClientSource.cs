namespace HCSL.Infrastructure.Platform;

/// <summary>Validates the client executable layout without launching or modifying Steam.</summary>
internal static class WindowsCs2ClientSource
{
    internal static string ResolveGameDirectory(string executable)
    {
        if (!Path.IsPathFullyQualified(executable)) throw new ArgumentException("客户端路径必须是绝对路径。", nameof(executable));
        executable = Path.GetFullPath(executable);
        var win64 = Directory.GetParent(executable);
        var game = win64?.Parent?.Parent;
        if (!File.Exists(executable) || !Path.GetFileName(executable).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(win64?.Name, "win64", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(win64?.Parent?.Name, "bin", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(game?.Name, "game", StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择 Steam 安装中的 game/bin/win64/cs2.exe。");
        return game!.FullName;
    }
}

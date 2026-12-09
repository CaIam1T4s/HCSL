using HCSL.Infrastructure.Platform;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Deployment;

/// <summary>Prepares a fresh client-backed runtime; never replaces an existing runtime.</summary>
internal static class WindowsClientRuntimeStage
{
    internal static WindowsSharedVpkFiles.CopyPlan Inspect(string executable, string target, CancellationToken cancellationToken = default)
    {
        var source = Resolve(executable, target, cancellationToken);
        return WindowsSharedVpkFiles.Inspect(source.Game, source.Target, cancellationToken);
    }

    private static (string Game, string Target, DirectoryInfo Parent) Resolve(string executable, string target, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var game = WindowsCs2ClientSource.ResolveGameDirectory(executable);
        var installation = Directory.GetParent(game)!.FullName;
        target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        var parent = Directory.GetParent(target) ?? throw new IOException("不能在卷根目录部署客户端实例。");
        if (!string.Equals(Path.GetPathRoot(game), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase))
            throw new IOException("客户端与运行目录必须位于同一个 NTFS 卷。");
        var relative = Path.GetRelativePath(installation, target);
        if (relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new IOException("运行目录不能位于 Steam 的 CS2 安装内。");
        for (var directory = parent; directory is not null; directory = directory.Parent)
            LocalPaths.RejectLink(directory.FullName);
        for (var directory = new DirectoryInfo(game); directory is not null; directory = directory.Parent)
            LocalPaths.RejectLink(directory.FullName);
        if (!parent.Exists || Path.Exists(target)) throw new IOException("运行目录必须是现有父目录下尚未使用的路径。");

        return (game, target, parent);
    }

    internal static void Prepare(string executable, string target,
        Action<string, CancellationToken>? configure = null, CancellationToken cancellationToken = default,
        Action<int, int>? progress = null)
    {
        var (game, destination, parent) = Resolve(executable, target, cancellationToken);
        var stage = Path.Combine(parent.FullName, ".client-staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            WindowsSharedVpkFiles.Populate(game, stage, cancellationToken, progress);
            cancellationToken.ThrowIfCancellationRequested();
            configure?.Invoke(stage, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stage, destination);
        }
        catch
        {
            WindowsSharedVpkFiles.DeleteOwnedTree(stage);
            throw;
        }
    }
}

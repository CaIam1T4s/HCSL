using System.Runtime.InteropServices;
using HCSL.Core;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Deployment;

/// <summary>Build-versioned VPK snapshots. The SteamCMD install is a mutable input, never a hard-link source.</summary>
internal sealed class WindowsVpkGenerationStore
{
    private const string ReadyMarker = ".ready";
    private readonly string root;

    public WindowsVpkGenerationStore(string libraryRoot) => root = Path.Combine(Path.GetFullPath(libraryRoot), ".hcsl", "shared-vpk");

    public bool HasPublishedBuild(string buildId)
    {
        RequireNtfs();
        var path = BuildPath(buildId);
        RejectParents(path);
        if (!Directory.Exists(path)) return false;
        RequirePublished(path, buildId);
        return true;
    }

    private string BuildPath(string buildId)
    {
        if (buildId.Length is < 1 or > 24 || !buildId.All(char.IsAsciiDigit))
            throw new DeploymentException("HCSL-DEPLOY-VPK-BUILD", "A numeric Steam build ID is required.");
        return Path.Combine(root, buildId);
    }

    /// <summary>The deployment caller must hold its workspace lease and validate the SteamCMD build first.</summary>
    public string PublishVerifiedBuild(string buildId, string serverGame, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var drive = RequireNtfs();
        var destination = BuildPath(buildId);
        serverGame = Path.GetFullPath(serverGame);
        RejectParents(destination);
        RejectParents(serverGame);
        if (Directory.Exists(destination)) return RequirePublished(destination, buildId);

        var files = new List<(string Source, string Relative, long Length, DateTime Stamp)>();
        DeploymentFiles.Tree(serverGame, path =>
        {
            if (!Path.GetExtension(path).Equals(".vpk", StringComparison.OrdinalIgnoreCase)) return;
            var relative = Path.GetRelativePath(serverGame, path);
            if (!IsBaseVpk(relative)) return;
            var source = new FileInfo(path);
            files.Add((path, relative, source.Length, source.LastWriteTimeUtc));
        }, cancellationToken);
        if (files.Count == 0) throw new DeploymentException("HCSL-DEPLOY-VPK-SOURCE", "No shareable VPKs were found in the managed server build.");
        if (drive.AvailableFreeSpace < checked(files.Sum(file => file.Length) + 256L * 1024 * 1024))
            throw new DeploymentException("HCSL-DEPLOY-VPK-SPACE", "Not enough space to publish a private VPK generation for this build.");

        var stage = Path.Combine(root, ".staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.Combine(stage, file.Relative);
                DeploymentFiles.Copy(file.Source, target, DeploymentCopyMode.FullCopy);
                // Only the snapshot's attributes may be changed, never the mutable SteamCMD source.
                var copied = new FileInfo(target);
                if (copied.IsReadOnly) copied.IsReadOnly = false;
            }
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var source = new FileInfo(file.Source);
                if (source.Length != file.Length || source.LastWriteTimeUtc != file.Stamp)
                    throw new DeploymentException("HCSL-DEPLOY-VPK-SOURCE", "Managed VPKs changed while the generation was being copied.");
            }
            File.WriteAllText(Path.Combine(stage, ReadyMarker), buildId);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stage, destination);
            return destination;
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true); }
    }

    internal static bool IsBaseVpk(string relative)
    {
        var parts = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 && !Path.IsPathRooted(relative) &&
            parts.All(part => part is not ("." or "..") && !ExcludedParts.Contains(part)) &&
            Path.GetExtension(relative).Equals(".vpk", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly HashSet<string> ExcludedParts = new(StringComparer.OrdinalIgnoreCase)
    { "workshop", "workshop_items", "addons", "logs", "recordings", "cfg" };

    private DriveInfo RequireNtfs()
    {
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (!OperatingSystem.IsWindows() || !drive.DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase))
            throw new DeploymentException("HCSL-DEPLOY-VPK-VOLUME", "Shared VPK requires a Windows NTFS library volume.");
        return drive;
    }

    internal static void Link(string generation, string relative, string destination, long? expectedBytes = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!IsBaseVpk(relative)) throw new ArgumentException("Expected a base VPK path.", nameof(relative));
        RejectParents(generation);
        RequirePublished(generation, Path.GetFileName(generation));
        var source = Path.Combine(generation, relative);
        RejectParents(Path.GetDirectoryName(source)!);
        LocalPaths.RejectLink(source);
        var file = new FileInfo(source);
        if (!file.Exists || (expectedBytes is { } size && file.Length != size))
            throw new DeploymentException("HCSL-DEPLOY-VPK-GENERATION", "A published VPK is missing or differs in size from the managed build.");
        RejectParents(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        LocalPaths.RejectLink(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        if (!CreateHardLink(destination, source, 0))
            throw new DeploymentException("HCSL-DEPLOY-VPK-LINK", $"VPK hard link failed (Win32 {Marshal.GetLastWin32Error()}); no full-copy fallback was attempted.");
    }

    private static string RequirePublished(string path, string buildId)
    {
        var marker = Path.Combine(path, ReadyMarker);
        LocalPaths.RejectLink(marker);
        if (!File.Exists(marker) || new FileInfo(marker).Length > 24 || File.ReadAllText(marker) != buildId)
            throw new DeploymentException("HCSL-DEPLOY-VPK-GENERATION", "The existing VPK generation is not a published build.");
        return path;
    }

    private static void RejectParents(string path)
    {
        for (DirectoryInfo? item = new(path); item is not null; item = item.Parent) LocalPaths.RejectLink(item.FullName);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string destination, string existing, nint reserved);
}

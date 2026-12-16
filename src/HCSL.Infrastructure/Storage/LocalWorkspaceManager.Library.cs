using HCSL.Application.Abstractions;

namespace HCSL.Infrastructure.Storage;

public sealed partial class LocalWorkspaceManager
{
    /// <summary>Rebind an idle workspace to another content library without moving or deleting either library.</summary>
    public WorkspaceRequest RebindLibrary(WorkspaceRequest current, string libraryRoot)
    {
        var target = LocalPaths.Canonicalize(libraryRoot);
        if (string.Equals(target, current.LibraryRoot, LocalPaths.Comparison)) return current;
        LocalPaths.ValidateRoots(current.SettingsRoot, current.DataRoot, target);
        using var owned = Acquire(current);
        Preflight(target, "library", "library.json");
        LocalPaths.CreatePrivateDirectory(target);
        using var targetLock = LocalPaths.CreateFile(Path.Combine(target, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        Preflight(target, "library", "library.json", hasLease: true);
        var marker = ReadMarker(target, "library", "library.json");
        var children = new[] { "server", "runtime", ".hcsl", Path.Combine(".hcsl", "locks"), "plugin-packages" };
        foreach (var child in children) LocalPaths.RejectLink(Path.Combine(target, child));
        var session = Path.Combine(target, ".hcsl", "server-session.json");
        if (File.Exists(session) || Directory.Exists(Path.GetDirectoryName(session)!) && Directory.EnumerateFiles(Path.GetDirectoryName(session)!, "server-session.json.tmp-*").Any())
            throw new WorkspaceException("HCSL-SERVER-RECOVERY", "The selected library requires server recovery.");
        var runtimes = Path.Combine(target, "runtime");
        if (Directory.Exists(runtimes) && Directory.EnumerateFiles(runtimes, ".hcsl-running.json", SearchOption.AllDirectories).Any())
            throw new WorkspaceException("HCSL-SERVER-RECOVERY", "The selected library contains an unfinished runtime.");
        Probe(target);
        if (!File.Exists(Path.Combine(target, "library.json"))) AtomicWrite(Path.Combine(target, "library.json"), marker);
        foreach (var child in children) LocalPaths.CreatePrivateDirectory(Path.Combine(target, child));
        AtomicWrite(BindingsPath(current.SettingsRoot), new Settings(1,
            BindingPath(current.SettingsRoot, current.DataRoot), BindingPath(current.SettingsRoot, target), owned.Identity.DataId, marker.Id));
        return current with { LibraryRoot = target };
    }
}

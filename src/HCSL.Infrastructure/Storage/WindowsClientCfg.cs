using HCSL.Infrastructure.Platform;

namespace HCSL.Infrastructure.Storage;

/// <summary>One-time private import from game/csgo/cfg; Steam files are never linked or written.</summary>
internal static class WindowsClientCfg
{
    internal static void Seed(string executable, string cfg)
    {
        var marker = Path.Combine(Directory.GetParent(cfg)!.FullName, ".hcsl-client-cfg-seeded");
        LocalPaths.RejectLink(marker);
        if (File.Exists(marker)) return;
        var source = Path.Combine(WindowsCs2ClientSource.ResolveGameDirectory(executable), "csgo", "cfg");
        if (Directory.Exists(source)) Copy(source, cfg, preserveExisting: true);
        File.WriteAllText(marker, "game/csgo/cfg");
    }

    internal static void Copy(string source, string target, bool preserveExisting = false)
    {
        for (var directory = new DirectoryInfo(source); directory is not null; directory = directory.Parent)
            LocalPaths.RejectLink(directory.FullName);
        LocalPaths.RejectLink(target);
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            LocalPaths.RejectLink(file);
            var name = Path.GetFileName(file);
            // Per-run secrets and HCSL-generated launch files are not inherited assets.
            if (name.StartsWith("hcsl-", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("server-password.cfg", StringComparison.OrdinalIgnoreCase)) continue;
            var destination = Path.Combine(target, name);
            LocalPaths.RejectLink(destination);
            if (preserveExisting && File.Exists(destination)) continue;
            File.Copy(file, destination, overwrite: !preserveExisting);
            if (File.GetAttributes(destination).HasFlag(FileAttributes.ReadOnly))
                File.SetAttributes(destination, File.GetAttributes(destination) & ~FileAttributes.ReadOnly);
        }
        foreach (var directory in Directory.EnumerateDirectories(source))
            Copy(directory, Path.Combine(target, Path.GetFileName(directory)), preserveExisting);
    }

    internal static void Publish(string cfg, string runtime)
    {
        var target = Path.Combine(runtime, "game", "csgo", "cfg");
        for (var directory = new DirectoryInfo(target); directory is not null; directory = directory.Parent)
            LocalPaths.RejectLink(directory.FullName);
        var stage = target + ".hcsl-staging-" + Guid.NewGuid().ToString("N");
        var previous = target + ".hcsl-previous-" + Guid.NewGuid().ToString("N");
        try
        {
            Copy(cfg, stage);
            if (Directory.Exists(target)) Directory.Move(target, previous);
            try { Directory.Move(stage, target); }
            catch { if (Directory.Exists(previous)) Directory.Move(previous, target); throw; }
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            if (Directory.Exists(previous)) Directory.Delete(previous, true);
        }
    }
}

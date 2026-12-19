using System.Diagnostics;
using System.Net;
using HCSL.Infrastructure.Server;

namespace HCSL.ServerTests;

internal static class WindowsRuntimeTests
{
    internal static async Task RunAsync()
    {
        var launch = HCSL.Infrastructure.Platform.WindowsCs2ClientConsole.BuildCommandLine(
            @"C:\Steam Library\game\bin\win64\cs2.exe", 27015, "de_dust2");
        if (!launch.Contains("+sv_lan 1", StringComparison.Ordinal) ||
            !launch.Contains("-nomaster", StringComparison.Ordinal) ||
            launch.Contains("-ip 127.0.0.1", StringComparison.Ordinal))
            throw new Exception("Windows client launch must allow LAN binding without forcing loopback.");
        Console.WriteLine("PASS windows-client.launch-allows-lan");

        var rconHosts = WindowsServerRuntime.ClientRconHosts(27016,
        [
            new IPEndPoint(IPAddress.Parse("192.168.0.5"), 27016),
            new IPEndPoint(IPAddress.Any, 27016),
            new IPEndPoint(IPAddress.Parse("192.168.0.9"), 27017)
        ]);
        if (!rconHosts.SequenceEqual(["192.168.0.5", "127.0.0.1"]))
            throw new Exception("Windows client RCON must try the bound local address before loopback.");
        Console.WriteLine("PASS windows-client.rcon-uses-listener-address");

        var ipv6Hosts = WindowsServerRuntime.ClientRconHosts(27016,
            [new IPEndPoint(IPAddress.IPv6Any, 27016)]);
        if (!ipv6Hosts.SequenceEqual(["::1", "127.0.0.1"]))
            throw new Exception("Wildcard RCON listeners must use local loopback addresses.");
        Console.WriteLine("PASS windows-client.rcon-wildcard-fallback");

        var markerDirectory = Path.Combine(Path.GetTempPath(), "hcsl-client-marker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(markerDirectory);
        var marker = Path.Combine(markerDirectory, ".hcsl-client-running.json");
        const string executable = @"C:\HCSL-Test\game\bin\win64\cs2.exe";
        try
        {
            File.WriteAllText(marker, Guid.NewGuid().ToString("D"));
            WindowsServerRuntime.ClearOrphanedClientRunMarker(marker, executable, _ => false);
            if (File.Exists(marker)) throw new Exception("A stale client marker was not cleared.");
            File.WriteAllText(marker, Guid.NewGuid().ToString("D"));
            try
            {
                WindowsServerRuntime.ClearOrphanedClientRunMarker(marker, executable, _ => true);
                throw new Exception("An active client marker was cleared.");
            }
            catch (HCSL.Core.ServerException error) when (error.Code == "HCSL-SERVER-BUSY")
            {
                if (!File.Exists(marker)) throw new Exception("An active client marker was removed.");
            }
        }
        finally { if (Directory.Exists(markerDirectory)) Directory.Delete(markerDirectory, recursive: true); }
        Console.WriteLine("PASS windows-client.stale-marker-recovery-is-process-checked");

        WindowsFrameTests.Run();
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("SKIP Windows Job Object test: Windows required");
            return;
        }

        using var job = WindowsServerJob.Create();
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 60" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new Exception("Could not start Windows test child.");
        try
        {
            WindowsServerJob.Attach(job, process);
            if (process.HasExited) throw new Exception("Test child exited before the job was closed.");
            job.Dispose();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
        Console.WriteLine("PASS windows-runtime.job-close-terminates-process");
    }
}

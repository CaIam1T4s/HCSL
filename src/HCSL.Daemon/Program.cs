using System.Runtime.InteropServices;
using HCSL.Contracts;
using HCSL.Daemon.Ipc;
using HCSL.Daemon.Lifecycle;
using HCSL.Daemon.Workers;
using HCSL.Infrastructure.Steam;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Storage;

if (args is ["--client-console", var executable, var portText, var map, var consoleLog] && OperatingSystem.IsWindows())
{
    if (!int.TryParse(portText, out var port) || port is < 1 or > 65535 || !HCSL.Core.ServerMapRules.TryValidateStandard(map)) return 2;
    // Capture the inherited pipes before the isolated helper changes its attached console.
    using var input = new StreamReader(Console.OpenStandardInput(), System.Text.Encoding.UTF8);
    using var output = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
    try
    {
        if (await input.ReadLineAsync() != "start") return 2;
        HCSL.Infrastructure.Platform.WindowsCs2ClientConsole.Run(executable, port, map,
            () => input.ReadLineAsync(), line => output.WriteLine(line), consoleLog);
        return 0;
    }
    catch (HCSL.Infrastructure.Platform.WindowsCs2ClientConsole.ClientExitException error)
    { output.WriteLine(error.Message); output.Flush(); return error.ExitCode; }
    catch (Exception error) { output.WriteLine(error.Message); output.Flush(); return 1; }
}
if (args is ["--server-gate"]) return await ServerProcessGate.RunAsync();
if (args is ["--process-gate"]) return SteamCmdProcessGate.Run();
if (args is ["--help"])
{
    Console.WriteLine("HCSL local daemon. [--pipe <name>] [--settings-file <path>] [--background] [--idle-seconds 0..3600]\nCurrent-user-only local IPC; no TCP listener. Ctrl+C stops tasks and exits. Idle exit defaults to 60 seconds; 0 disables it.");
    return 0;
}
try
{
    string? requestedPipe = null;
    bool background = false;
    int idleSeconds = 60;
    bool idleSpecified = false;
    string? settingsFile = null;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--background" && !background) { background = true; continue; }
        if (args[i] == "--pipe" && requestedPipe is null && i + 1 < args.Length) { requestedPipe = args[++i]; continue; }
        if (args[i] == "--idle-seconds" && !idleSpecified && i + 1 < args.Length &&
            int.TryParse(args[++i], out idleSeconds) && idleSeconds is >= 0 and <= 3600)
        { idleSpecified = true; continue; }
        if (args[i] == "--settings-file" && settingsFile is null && i + 1 < args.Length)
        { settingsFile = Path.GetFullPath(args[++i]); continue; }
        throw new ArgumentException("Use --help.");
    }
    if (background) BackgroundConsole.Detach();
    var userSettings = UserSettingsProfile.Discover(settingsFile).PrepareStorage();
    var pipe = LocalProtocol.PipeName(requestedPipe ?? LocalProtocol.ProfilePipeName(userSettings.SettingsFilePath, userSettings.UsesIsolatedDaemon));
    HCSL.Application.Diagnostics.DiagnosticsLog.Configure(userSettings.DiagnosticsDirectory, "daemon.log");
    HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "start pid=" + Environment.ProcessId + " pipe=" + pipe + " idle-seconds=" + idleSeconds + " background=" + background);
    var state = userSettings.DaemonStateDirectory;
    if (OperatingSystem.IsWindows()) Directory.CreateDirectory(state);
    else Directory.CreateDirectory(state, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    var lockPath = Path.Combine(state, pipe + ".lock");
    if (new FileInfo(lockPath).LinkTarget is not null) throw new IOException("Invalid daemon lock.");
    using var singleton = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    userSettings.PrepareWorkspace();
    using var stop = new CancellationTokenSource();
    if (!background || !OperatingSystem.IsWindows())
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    using var term = OperatingSystem.IsLinux() ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; stop.Cancel(); }) : null;
    await using var operations = new SteamCmdOperations(new SteamCmdService(DaemonBinary.Path));
    var workspace = userSettings.Workspace;
    var sessionMarker = Path.Combine(workspace.LibraryRoot, ".hcsl", "server-session.json");
    await using var servers = new ServerOperations(OperatingSystem.IsWindows()
        ? new WindowsServerRuntime() : new SystemdServerRuntime(DaemonBinary.Path), sessionMarker,
        Path.Combine(workspace.DataRoot, "instances"));
    Console.WriteLine("HCSL daemon ready: " + pipe);
    await new LocalDaemonServer(pipe, operations, TimeSpan.FromSeconds(idleSeconds), servers,
        new(workspace.SettingsRoot, workspace.DataRoot, workspace.LibraryRoot)).RunAsync(stop.Token);
    HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "exit reason=" + (stop.IsCancellationRequested ? "cancelled" : "completed"));
    return 0;
}
catch (HCSL.Core.ServerException ex)
{
    Console.Error.WriteLine(ex.Code + ": Server cleanup was not confirmed; session records were preserved.");
    return 3;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine("HCSL-DAEMON-START: Cannot start local daemon (invalid arguments, directory permissions or another owner).");
    return 2;
}
public static class DaemonEntry { }

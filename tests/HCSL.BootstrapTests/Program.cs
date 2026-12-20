using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using HCSL.Contracts;
using HCSL.Frontend;

if (args is ["--bootstrap-worker", var workerPipe, var workerPayload, var workerResult])
{
    try
    {
        await new DaemonBootstrapper(workerPipe, workerPayload).EnsureRunningAsync();
        await File.WriteAllTextAsync(workerResult, JsonSerializer.Serialize(await Hello(workerPipe)));
        return 0;
    }
    catch (Exception ex)
    {
        await File.WriteAllTextAsync(workerResult, ex.ToString());
        return 1;
    }
}
if (args is ["--inspect", var inspectPipe])
{
    Console.WriteLine(JsonSerializer.Serialize(await Hello(inspectPipe)));
    return 0;
}
var root = Path.Combine(Path.GetTempPath(), "hcsl-bootstrap-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var oldState = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
var oldConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
var oldData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
var oldSettingsFile = Environment.GetEnvironmentVariable("HCSL_SETTINGS_FILE");
if (OperatingSystem.IsLinux())
{
    Environment.SetEnvironmentVariable("XDG_STATE_HOME", Path.Combine(root, "state"));
    Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(root, "config"));
    Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, "data"));
}
Environment.SetEnvironmentVariable("HCSL_SETTINGS_FILE", Path.Combine(root, "default-settings", "settings.json"));
var daemons = new HashSet<int>();
var workers = new List<Process>();
var workerResults = new Dictionary<Process, string>();
var count = 0;
try
{
    var solution = new DirectoryInfo(AppContext.BaseDirectory);
    while (solution is not null && !File.Exists(Path.Combine(solution.FullName, "Hello_Counter_Strike_Launcher.slnx"))) solution = solution.Parent;
    if (solution is null) throw new Exception("Run from a built checkout.");
    var config = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
    var source = Path.Combine(solution.FullName, "src", "HCSL.Daemon", "bin", config, "net10.0");
    var payload = Path.Combine(root, "payload with spaces");
    Directory.CreateDirectory(payload);
    foreach (var file in Directory.EnumerateFiles(source))
    {
        var target = Path.Combine(payload, Path.GetFileName(file));
        File.Copy(file, target);
        if (OperatingSystem.IsLinux()) File.SetUnixFileMode(target, File.GetUnixFileMode(file));
    }
    var pipe = "hcsl-auto-" + Guid.NewGuid().ToString("N");
    if (args is ["--only", "user-settings"])
    {
        var profiles = new[] { "portable A with spaces", "portable B", "standard" }.Select(name =>
            HCSL.Infrastructure.Storage.UserSettingsProfile.Defaults(name == "standard"
                ? HCSL.Infrastructure.Storage.UserSettingsMode.Standard : HCSL.Infrastructure.Storage.UserSettingsMode.Portable,
                Path.Combine(root, name, "settings.json"))).ToArray();
        foreach (var profile in profiles) profile.Save();
        var hellos = new List<LocalResponse>();
        foreach (var profile in profiles)
        {
            var name = LocalProtocol.SettingsPipeName(profile.SettingsFilePath);
            await new DaemonBootstrapper(name, payload, profile.SettingsFilePath).EnsureRunningAsync();
            var hello = await Hello(name);
            daemons.Add(hello.ProcessId);
            hellos.Add(hello);
            Check(hello.Defaults == new WorkspacePaths(profile.SettingsDirectory, profile.DataRoot, profile.LibraryRoot),
                "daemon resolved a different workspace from the frontend's explicit settings file");
            var result = await new InstanceClient(new DaemonClient(name)).ExecuteAsync(new(HCSL.Core.InstanceAction.Create, Name: "Isolated"));
            Check(result.Instances.Single().Definition?.Name == "Isolated" && Directory.Exists(Path.Combine(profile.DataRoot, "instances", "Isolated")),
                "instance request did not use the daemon's configured defaults");
            Check(Directory.Exists(Path.Combine(profile.SettingsFileDirectory, "daemon")) && Directory.Exists(Path.Combine(profile.SettingsFileDirectory, "logs")),
                "daemon state and logs escaped the selected profile");
        }
        Check(hellos.Select(value => value.ProcessId).Distinct().Count() == 3, "independent profiles reused a shared daemon");
        var changed = profiles[0] with { LibraryRoot = Path.Combine(root, "replacement content") };
        changed.Save();
        var changedPipe = LocalProtocol.SettingsPipeName(changed.SettingsFilePath);
        await new DaemonBootstrapper(changedPipe, payload, changed.SettingsFilePath,
            new(changed.SettingsDirectory, changed.DataRoot, changed.LibraryRoot)).EnsureRunningAsync();
        var replacement = await Hello(changedPipe); daemons.Add(replacement.ProcessId);
        Check(replacement.InstanceId != hellos[0].InstanceId && replacement.Defaults?.LibraryRoot == changed.LibraryRoot,
            "changed settings must replace an idle daemon and prepare the new content library");
        hellos[0] = replacement;
        Check((await new InstanceClient(new DaemonClient(changedPipe)).ExecuteAsync(new(HCSL.Core.InstanceAction.List))).Instances.Count() == 1,
            "changing a content library lost the existing instance catalog");
        Console.WriteLine("PASS bootstrap.settings.changed-library-replaces-idle-daemon-and-preserves-instances");
        var missingFile = Path.Combine(root, "missing profile", "settings.json");
        var missingPipe = LocalProtocol.SettingsPipeName(missingFile);
        await new DaemonBootstrapper(missingPipe, payload, missingFile).EnsureRunningAsync();
        var missingHello = await Hello(missingPipe); daemons.Add(missingHello.ProcessId);
        Check(missingHello.Defaults?.DataRoot == Path.Combine(root, "missing profile", "data"), "missing explicit settings fell back to the user's real workspace");
        foreach (var (hello, index) in hellos.Select((value, index) => (value, index)))
        {
            var name = LocalProtocol.SettingsPipeName(profiles[index].SettingsFilePath);
            var response = await new DaemonClient(name).SendAsync(new(LocalProtocol.Version, Guid.NewGuid(), RequestKind.ShutdownIfIdle));
            Check(response.Success, "isolated daemon did not accept idle shutdown");
        }
        Console.WriteLine("PASS bootstrap.settings.explicit-file-defaults-state-logs-and-independent-processes");
        return 0;
    }
    if (args is ["--only", "native-upgrade", var image])
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("This isolated fixture uses Linux XDG paths.");
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(root, "config"));
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, "data"));
        await new DaemonBootstrapper(pipe, payload).EnsureRunningAsync();
        var managed = await Hello(pipe);
        daemons.Add(managed.ProcessId);
        var nativeDir = Directory.CreateDirectory(Path.Combine(root, "native payload with spaces")).FullName;
        var executable = Path.Combine(nativeDir, "HCSL.Daemon");
        File.Copy(image, executable);
        File.SetUnixFileMode(executable, File.GetUnixFileMode(image));
        File.WriteAllText(Path.Combine(nativeDir, DaemonPayload.NativeMarker), "native-aot");
        var bootstrap = new DaemonBootstrapper(pipe, nativeDir);
        await bootstrap.EnsureRunningAsync();
        var native = await Hello(pipe);
        daemons.Add(native.ProcessId);
        Check(native.ProcessId != managed.ProcessId && native.InstanceId != managed.InstanceId &&
            native.DaemonBuild == DaemonPayload.BundledHash(nativeDir), "native daemon did not replace managed daemon with matching identity");
        await bootstrap.EnsureRunningAsync();
        Check((await Hello(pipe)).InstanceId == native.InstanceId, "current native daemon was replaced unnecessarily");
        Console.WriteLine("PASS managed-to-native bootstrap replacement and native reuse");
        return 0;
    }
    await Run("two frontend processes automatically start one reusable detached daemon", async () =>
    {
        var a = StartWorker(pipe, payload);
        var b = StartWorker(pipe, payload);
        await Task.WhenAll(a.WaitForExitAsync(), b.WaitForExitAsync()).WaitAsync(TimeSpan.FromSeconds(25));
        Check(a.ExitCode == 0 && b.ExitCode == 0, "bootstrap worker failed: " + ReadWorkerResult(a) + ReadWorkerResult(b));
        var first = JsonSerializer.Deserialize<LocalResponse>(ReadWorkerResult(a))!;
        var second = JsonSerializer.Deserialize<LocalResponse>(ReadWorkerResult(b))!;
        daemons.Add(first.ProcessId);
        Check(first.InstanceId == second.InstanceId && first.ProcessId == second.ProcessId && first.ProcessId > 1, "duplicate daemon ownership");
        await Task.Delay(250);
        try
        {
            using var daemon = Process.GetProcessById(first.ProcessId);
            Check(!daemon.HasExited, "detached daemon exited with frontend workers");
        }
        catch (ArgumentException)
        {
            throw new Exception("detached daemon exited with frontend workers: " + ReadWorkerResult(a) + ReadWorkerResult(b));
        }
        var current = await Hello(pipe);
        Check(current.InstanceId == first.InstanceId && current.Snapshot?.Stage == ProbeStage.Idle && current.Snapshot.Id is null,
            "daemon died with frontend or started a tool operation");
    });
    await Run("existing daemon is reused even when bundled payload is unavailable", async () =>
    {
        var before = await Hello(pipe);
        await new DaemonBootstrapper(pipe, Path.Combine(root, "missing")).EnsureRunningAsync();
        Check((await Hello(pipe)).InstanceId == before.InstanceId, "existing daemon was replaced");
    });
    await Run("framework-dependent daemon can start without an apphost", async () =>
    {
        var directory = Path.Combine(root, "DLL only payload");
        Directory.CreateDirectory(directory);
        foreach (var file in Directory.EnumerateFiles(payload))
            if (Path.GetFileName(file) is not ("HCSL.Daemon" or "HCSL.Daemon.exe"))
                File.Copy(file, Path.Combine(directory, Path.GetFileName(file)));
        var name = "hcsl-dll-" + Guid.NewGuid().ToString("N");
        await new DaemonBootstrapper(name, directory).EnsureRunningAsync();
        var hello = await Hello(name);
        daemons.Add(hello.ProcessId);
        Check(hello.Success && hello.ProcessId > 1, "DLL-only daemon failed");
    });
    await Run("controller connects through bootstrap and closing it leaves daemon alive", async () =>
    {
        var gate = new object();
        var model = new SteamCmdController(new DaemonClient(pipe), action => { lock (gate) action(); }, new DaemonBootstrapper(pipe, payload));
        await model.ConnectAsync();
        Check(model.Connected && model.CanStart && model.LastSnapshot?.Stage == ProbeStage.Idle, "automatic controller connection failed");
        model.Dispose();
        Check((await Hello(pipe)).Success, "controller disposal stopped daemon");
    });
    await Run("missing payload is actionable and reconnect remains available", async () =>
    {
        var unused = "hcsl-missing-" + Guid.NewGuid().ToString("N");
        var bootstrapper = new DaemonBootstrapper(unused, Path.Combine(root, "not installed"));
        try { await bootstrapper.EnsureRunningAsync(); throw new Exception("missing payload accepted"); }
        catch (DaemonStartupException ex) when (ex.Code == "HCSL-DAEMON-MISSING") { }
        var gate = new object();
        using var model = new SteamCmdController(new DaemonClient(unused), action => { lock (gate) action(); }, bootstrapper);
        await model.ConnectAsync();
        Check(!model.Connected && model.CanConnect && model.Detail.Contains("HCSL-DAEMON-MISSING"), "startup failure hidden from UI");
    });
    await Run("incompatible live endpoint is reported without spawning a replacement", async () =>
    {
        var incompatible = "hcsl-incompatible-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(incompatible, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var serve = Task.Run(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await server.WaitForConnectionAsync(timeout.Token);
            var request = await LocalProtocol.ReadAsync<LocalRequest>(server, timeout.Token);
            await LocalProtocol.WriteAsync(server, new LocalResponse(999, request.Id, true), timeout.Token);
        });
        try
        {
            await new DaemonBootstrapper(incompatible, Path.Combine(root, "missing")).EnsureRunningAsync();
            throw new Exception("incompatible daemon accepted");
        }
        catch (DaemonStartupException ex) when (ex.Code == "HCSL-DAEMON-PROTOCOL") { }
        await serve;
    });
    await Run("pre-cancelled startup does not launch or report a missing installation", async () =>
    {
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        try
        {
            await new DaemonBootstrapper("hcsl-cancel-" + Guid.NewGuid().ToString("N"), Path.Combine(root, "missing")).EnsureRunningAsync(cancel.Token);
            throw new Exception("cancel ignored");
        }
        catch (OperationCanceledException) { }
    });
    Console.WriteLine($"PASS: {count} daemon bootstrap scenarios ({RuntimeInformation.OSDescription})");
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
finally
{
    foreach (var worker in workers)
    {
        if (!worker.HasExited) { worker.Kill(true); worker.WaitForExit(10000); }
        worker.Dispose();
    }
    foreach (var pid in daemons)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (OperatingSystem.IsLinux()) Kill(pid, 15);
            else if (!process.HasExited) process.Kill(true);
            process.WaitForExit(10000);
        }
        catch (ArgumentException) { }
    }
    for (var attempt = 0; Directory.Exists(root) && attempt < 10; attempt++)
    {
        try { Directory.Delete(root, true); break; }
        catch (UnauthorizedAccessException) when (attempt < 9) { await Task.Delay(100); }
    }
    if (Directory.Exists(root)) throw new IOException("Bootstrap fixture payload remained locked after daemon shutdown: " + root);
    if (OperatingSystem.IsLinux())
    {
        Environment.SetEnvironmentVariable("XDG_STATE_HOME", oldState);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", oldConfig);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", oldData);
    }
    Environment.SetEnvironmentVariable("HCSL_SETTINGS_FILE", oldSettingsFile);
}
Process StartWorker(string name, string payload)
{
    var result = Path.Combine(root, "worker-" + Guid.NewGuid().ToString("N") + ".json");
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
    { UseShellExecute = false, CreateNoWindow = true };
    start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
    foreach (var value in new[] { "--bootstrap-worker", name, payload, result }) start.ArgumentList.Add(value);
    var process = Process.Start(start)!; workers.Add(process); workerResults[process] = result; return process;
}
string ReadWorkerResult(Process worker)
{
    var path = workerResults[worker];
    return File.Exists(path) ? File.ReadAllText(path) : "worker result missing (exit code " + worker.ExitCode + ")";
}
async Task Run(string name, Func<Task> action) { await action(); count++; Console.WriteLine("PASS: " + name); }
static async Task<LocalResponse> Hello(string pipe)
{
    var deadline = Stopwatch.StartNew();
    while (true)
    {
        try
        {
            return await new DaemonClient(pipe).SendAsync(new(LocalProtocol.Version, Guid.NewGuid(), RequestKind.Hello));
        }
        catch (DaemonUnavailableException) when (deadline.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(50);
        }
    }
}
static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
[DllImport("libc", EntryPoint = "kill", SetLastError = true)] static extern int Kill(int pid, int signal);

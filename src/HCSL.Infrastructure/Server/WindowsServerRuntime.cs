using System.Diagnostics;
using System.Collections.Concurrent;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Server;

/// <summary>Windows x64 managed-server and Steam-client-backed LAN runtime.</summary>
public sealed partial class WindowsServerRuntime : IServerRuntimeService
{
    private sealed class ConsoleSession(Process process, CancellationToken stop)
    {
        public Process Process { get; } = process;
        public CancellationToken Stop { get; } = stop;
        public SemaphoreSlim Admission { get; } = new(1, 1);
        public SemaphoreSlim Roster { get; } = new(1, 1);
        public Dictionary<Guid, (string Query, ServerConsoleReceipt Receipt)> History { get; } = [];
        public long LastSend;
        public int ClientPort { get; init; }
        public string? ClientRconPassword { get; set; }
        public PlayerIdentities Identities { get; } = new();
    }

    private readonly ConcurrentDictionary<Guid, ConsoleSession> sessions = new();

    private static IProgress<DeploymentEvent>? DeploymentProgress(IProgress<ServerRuntimeEvent>? events) => events is null
        ? null : new Progress<DeploymentEvent>(progress => events.Report(new(ServerState.Preparing,
            "HCSL-SERVER-DEPLOYING", $"{progress.Stage} {progress.FilesCompleted}/{progress.TotalFiles}")));

    public Task<PlayerRoster> QueryPlayersAsync(Guid runId, CancellationToken ct = default)
    {
        if (clientSessions.TryGetValue(runId, out var client)) return QueryClientPlayersAsync(client, ct);
        throw new ServerException("HCSL-PLAYERS-UNSUPPORTED", "当前 Windows 运行会话不支持玩家查询。");
    }

    public async Task<ServerConsoleReceipt> SendConsoleAsync(ServerConsoleCommand command, CancellationToken ct = default)
    {
        var query = ServerConsoleRules.ValidateConfirmed(command);
        if (clientSessions.TryGetValue(command.RunId, out var client))
            return await SendClientCommandAsync(client, command, query, ct);
        if (!sessions.TryGetValue(command.RunId, out var session))
            return new(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-STALE");
        if (!await session.Admission.WaitAsync(0, ct))
            return new(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-BUSY");
        try { return await WriteAsync(session, command, query, true, ct); }
        finally { session.Admission.Release(); }
    }

    public async Task<ServerConsoleReceipt[]> SendCfgBatchAsync(Guid runId, string[] paths,
        Action<ServerConsoleReceipt> onReceipt, CancellationToken ct = default)
    {
        var commands = paths.Select(path => new ServerConsoleCommand(runId, Guid.NewGuid(),
            "exec " + PresetCfgRules.Path(path, requireCfgFile: true))).ToArray();
        var queries = commands.Select(ServerConsoleRules.ValidateConfirmed).ToArray();
        if (!sessions.TryGetValue(runId, out var session))
            throw new ServerException("HCSL-CONSOLE-STALE", "Server session changed.");
        if (!await session.Admission.WaitAsync(0, ct))
            throw new ServerException("HCSL-CONSOLE-BUSY", "Console is busy.");
        try
        {
            var receipts = new List<ServerConsoleReceipt>();
            for (var i = 0; i < commands.Length; i++)
            {
                var receipt = await WriteAsync(session, commands[i], queries[i], i == 0, ct);
                receipts.Add(receipt);
                onReceipt(receipt);
                if (receipt.Delivery != ConsoleDelivery.Written) break;
            }
            return [.. receipts];
        }
        finally { session.Admission.Release(); }
    }

    private static async Task<ServerConsoleReceipt> WriteAsync(ConsoleSession session, ServerConsoleCommand command,
        string query, bool rateLimit, CancellationToken ct)
    {
        ServerConsoleReceipt Receipt(ConsoleDelivery delivery, string code) => new(command.RunId, command.CommandId, delivery, code);
        if (session.Stop.IsCancellationRequested || !IsAlive(session.Process))
            return Receipt(ConsoleDelivery.Rejected, "HCSL-CONSOLE-STALE");
        if (session.History.TryGetValue(command.CommandId, out var previous))
            return previous.Query == query ? previous.Receipt : Receipt(ConsoleDelivery.Rejected, "HCSL-CONSOLE-ID");
        if (session.History.Count >= 4096) return Receipt(ConsoleDelivery.Rejected, "HCSL-CONSOLE-LIMIT");
        if (rateLimit && session.LastSend != 0 && Stopwatch.GetElapsedTime(session.LastSend) < TimeSpan.FromMilliseconds(250))
            return Receipt(ConsoleDelivery.Rejected, "HCSL-CONSOLE-RATE");
        session.LastSend = Stopwatch.GetTimestamp();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, session.Stop);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        ServerConsoleReceipt result;
        try
        {
            await session.Process.StandardInput.WriteLineAsync(query.AsMemory(), deadline.Token);
            await session.Process.StandardInput.FlushAsync(deadline.Token);
            result = Receipt(ConsoleDelivery.Written, "HCSL-CONSOLE-WRITTEN");
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidOperationException)
        { result = Receipt(ConsoleDelivery.Unknown, "HCSL-CONSOLE-DELIVERY-UNKNOWN"); }
        session.History.Add(command.CommandId, (query, result));
        return result;
    }

    private static bool IsAlive(Process process)
    {
        try { return !process.HasExited; }
        catch (InvalidOperationException) { return false; }
    }

    private static long? TryProcessMemoryBytes(Process process)
    {
        try
        {
            if (process.HasExited) return null;
            return Math.Max(process.PrivateMemorySize64, process.WorkingSet64) is > 0 and var memory ? memory : null;
        }
        catch (InvalidOperationException) { return null; }
    }

    private static DeploymentOptions ExistingDeploymentOptions(IWorkspaceLease lease, Guid instanceId)
    {
        if (ReadClient(lease, instanceId).Definition?.ClientExecutable is not null)
            return new(instanceId, DeploymentCopyMode.SharedVpk);
        var target = LocalInstanceStore.ResolveRuntimeDirectory(lease.Layout.InstancesRoot, lease.Layout.RuntimeRoot, instanceId);
        var receipt = RuntimeDeploymentService.ValidateExisting(lease, instanceId, target, verifyRotation: false, allowLegacy: true);
        var mode = receipt?.CopyMode == DeploymentCopyMode.SharedVpk ? DeploymentCopyMode.SharedVpk : DeploymentCopyMode.FullCopy;
        return new(instanceId, mode);
    }

    public Task<DeploymentPlan> PlanDeploymentAsync(WorkspaceRequest workspace, Guid instanceId, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var lease = new LocalWorkspaceManager().Acquire(workspace);
            using var instance = LocalWorkspaceManager.AcquireInstance(workspace, instanceId);
            return new RuntimeDeploymentService().Plan(lease, ExistingDeploymentOptions(lease, instanceId), ct);
        }, ct);

    public Task<DeploymentReceipt> DeployAsync(WorkspaceRequest workspace, Guid instanceId,
        IProgress<ServerRuntimeEvent>? events = null, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var lease = new LocalWorkspaceManager().Acquire(workspace);
            using var instance = LocalWorkspaceManager.AcquireInstance(workspace, instanceId);
            events?.Report(new(ServerState.Preparing, "HCSL-SERVER-DEPLOYING"));
            var progress = DeploymentProgress(events);
            if (ReadClient(lease, instanceId) is { Definition: { ClientExecutable: not null } } client)
                return DeployClient(lease, client, ct, progress);
            return new RuntimeDeploymentService().Deploy(lease, ExistingDeploymentOptions(lease, instanceId), progress, ct);
        }, ct);

    public Task<string> RecoverDeploymentAsync(WorkspaceRequest workspace, Guid instanceId,
        IProgress<ServerRuntimeEvent>? events = null, CancellationToken ct = default)
    {
        events?.Report(new(ServerState.Preparing, "HCSL-SERVER-DEPLOY-RECOVERING"));
        return Task.Run(() => new RuntimeDeploymentService().Recover(workspace, instanceId), ct);
    }

    public async Task<ServerOutcome> RunAsync(WorkspaceRequest workspace, Guid runId, ServerStartOptions options,
        IProgress<ServerRuntimeEvent> events, CancellationToken stop)
    {
        using var lease = new LocalWorkspaceManager().Acquire(workspace);
        using var instance = LocalWorkspaceManager.AcquireInstance(workspace, options.InstanceId);
        var entry = LocalInstanceStore.Load(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, options.InstanceId), options.InstanceId);
        if (entry.Definition is not { } definition)
            throw new ServerException("HCSL-SERVER-PRESET", "The instance definition is not available.");
        if (definition.ClientExecutable is not null) return await RunClientAsync(lease, entry, runId, options, events, stop);
        if (InstanceRules.Resolve(definition.Network).Mode != NetworkAccessMode.Loopback)
            throw new ServerException("HCSL-SERVER-NETWORK", "Windows dedicated-server startup currently requires loopback access.");
        var deployment = new RuntimeDeploymentService();
        var deploymentOptions = ExistingDeploymentOptions(lease, options.InstanceId);
        var plan = deployment.PrepareForStart(lease, deploymentOptions, stop);
        if (plan.RotationCollection is not null)
            throw new ServerException("HCSL-SERVER-WORKSHOP", "Windows startup currently supports installed maps only.");
        if (options.AutoDeploy && plan.Scope != DeploymentScope.None)
            deployment.Deploy(lease, deploymentOptions, DeploymentProgress(events), stop);
        var receipt = RuntimeDeploymentService.ValidateExisting(lease, options.InstanceId, plan.RuntimePath,
            verifyRotation: false, allowLegacy: false);
        if (receipt is null || ServerPreparation.IsStale(receipt, plan) || !RuntimeDeploymentService.RotationFileMatches(receipt, plan.RuntimePath))
            throw new ServerException("HCSL-SERVER-DEPLOY", "Deploy the current preset before starting it.");
        if (definition.Revision != plan.InstanceRevision ||
            entry.Presets.FirstOrDefault(p => p.Id == plan.PresetId && p.Revision == plan.PresetRevision) is not { } preset)
            throw new ServerException("HCSL-SERVER-PRESET", "The preset changed before startup.");
        var memory = GC.GetGCMemoryInfo();
        ServerPreparation.EnforceMemory(Math.Max(0, memory.TotalAvailableMemoryBytes - memory.MemoryLoadBytes), options.MemoryAllocationMiB);
        using var password = InstancePasswordConfig.Bind(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot,
            options.InstanceId), plan.PresetId);
        var game = Path.Combine(plan.RuntimePath, "game");
        var executable = Path.Combine(game, "bin", "win64", "cs2.exe");
        LocalPaths.RejectLink(executable);
        var start = new ProcessStartInfo(executable) { WorkingDirectory = game, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var arg in new[] { "-dedicated", "-insecure", "-nomaster", "-ip", "127.0.0.1", "-port", definition.GamePort.ToString(),
            "+sv_lan", "1", "+game_type", preset.GameType.ToString(), "+game_mode", preset.GameMode.ToString(), "+servercfgfile", InstancePasswordConfig.ExecName, "+map", preset.Map })
            start.ArgumentList.Add(arg);
        if (plan.RotationGroup is { } group) { start.ArgumentList.Insert(start.ArgumentList.Count - 2, "+mapgroup"); start.ArgumentList.Insert(start.ArgumentList.Count - 2, group); }
        var identity = new ServerPresetIdentity(preset.Id, preset.Revision, preset.Name, preset.Map);
        stop.ThrowIfCancellationRequested();
        events.Report(new(ServerState.Starting, "HCSL-SERVER-STARTING", Preset: identity));
        using var job = WindowsServerJob.Create(options.MemoryAllocationMiB);
        using var process = Process.Start(start) ?? throw new ServerException("HCSL-SERVER-START", "Could not start cs2.exe.");
        try { WindowsServerJob.Attach(job, process); }
        catch (System.ComponentModel.Win32Exception ex)
        {
            try { if (IsAlive(process)) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (!IsAlive(process)) { }
            catch (System.ComponentModel.Win32Exception) { return new("HCSL-SERVER-CLEANUP", null, false, false); }
            try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)); }
            catch (TimeoutException) { return new("HCSL-SERVER-CLEANUP", null, false, false); }
            throw new ServerException("HCSL-SERVER-JOB", "Could not attach cs2.exe to its Windows Job Object: " + ex.Message);
        }
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new ConsoleSession(process, stop);
        var output = PumpAsync(process.StandardOutput);
        var errors = PumpAsync(process.StandardError);
        var exited = process.WaitForExitAsync();
        _ = SampleDedicatedMemoryAsync();
        var deadline = Task.Delay(TimeSpan.FromSeconds(Math.Clamp(options.StartTimeoutSeconds, 1, 600)), stop);
        var winner = await Task.WhenAny(ready.Task, exited, deadline);
        if (winner == ready.Task && !stop.IsCancellationRequested && IsAlive(process))
        {
            sessions.TryAdd(runId, session);
            events.Report(new(ServerState.Running, "HCSL-SERVER-RUNNING", Map: preset.Map, Preset: identity));
            while (!exited.IsCompleted && !stop.IsCancellationRequested)
            {
                var sampleDelay = Task.Delay(TimeSpan.FromSeconds(1), stop);
                if (await Task.WhenAny(exited, sampleDelay) == exited) break;
            }
        }
        sessions.TryRemove(runId, out _);
        var timedOut = winner == deadline && !stop.IsCancellationRequested;
        if (!process.HasExited)
        {
            events.Report(new(ServerState.Stopping, "HCSL-SERVER-STOPPING"));
            job.Dispose();
        }
        try { await exited.WaitAsync(TimeSpan.FromSeconds(10)); }
        catch (TimeoutException) { return new("HCSL-SERVER-CLEANUP", null, ready.Task.IsCompleted, false); }
        // A child may still hold the output handles after the main process exits.
        job.Dispose();
        await Task.WhenAny(Task.WhenAll(output, errors), Task.Delay(TimeSpan.FromSeconds(2)));
        return new(timedOut ? "HCSL-SERVER-START-TIMEOUT" : stop.IsCancellationRequested ? "HCSL-SERVER-STOPPED" : "HCSL-SERVER-EXITED",
            process.ExitCode, ready.Task.IsCompleted, true);

        async Task SampleDedicatedMemoryAsync()
        {
            while (!exited.IsCompleted && !stop.IsCancellationRequested)
            {
                var memoryBytes = WindowsServerJob.MemoryUsageBytes(job) ?? TryProcessMemoryBytes(process);
                if (memoryBytes is { } usedBytes)
                    events.Report(new(ServerState.Starting, "HCSL-SERVER-MEMORY",
                        MemoryUsedMiB: (long)Math.Ceiling(usedBytes / (double)ServerMemoryPolicy.MiB)));
                try { await Task.Delay(TimeSpan.FromSeconds(1), stop); }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            }
        }

        async Task PumpAsync(StreamReader reader)
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                if (line.Contains("ss_loading -> ss_active", StringComparison.Ordinal)) ready.TrySetResult();
                events.Report(new(ready.Task.IsCompleted ? ServerState.Running : ServerState.LoadingMap,
                    "HCSL-SERVER-LOG", line, LogReceivedAt: DateTimeOffset.UtcNow));
            }
        }
    }

    public void Recover(WorkspaceRequest workspace, Guid instanceId, Guid? expectedRunId = null) =>
        throw new ServerException("HCSL-SERVER-RECOVERY", "Stop the verified CS2 process before recovering a Windows runtime.");
}

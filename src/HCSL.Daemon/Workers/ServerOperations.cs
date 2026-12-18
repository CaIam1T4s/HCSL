using System.Diagnostics;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Storage;
namespace HCSL.Daemon.Workers;

public sealed class ServerOperations : IAsyncDisposable
{
    private readonly IServerRuntimeService service;
    private WorkspaceRequest? runWorkspace;
    private readonly object sync = new();

    /// <param name="sessionMarker">Library session record; a leftover one means the previous daemon died
    /// with a server possibly alive, so a fresh daemon must not report an idle workspace.</param>
    /// <param name="instancesRoot">Instance directory; the last loaded map of a finished run is recorded there.</param>
    public ServerOperations(IServerRuntimeService service, string? sessionMarker = null, string? instancesRoot = null)
    {
        this.service = service;
        this.instancesRoot = instancesRoot;
        if (sessionMarker is null || !File.Exists(sessionMarker)) return;
        // The record names the instance and run that must be recovered, so a fresh frontend can act on it.
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(sessionMarker));
            if (document.RootElement.TryGetProperty("InstanceId", out var known) && known.TryGetGuid(out var id)) instanceId = id;
            if (document.RootElement.TryGetProperty("RunId", out var run) && run.TryGetGuid(out var recorded)) runId = recorded;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        state = ServerState.RecoveryRequired;
        code = "HCSL-SERVER-RECOVERY";
        clean = false;
        detail = "A previous server session was not closed; recover before starting.";
    }
 private bool closing, active; private Guid? runId, instanceId;
    private ServerState state; private string code = "HCSL-SERVER-IDLE"; private bool loaded, clean = true; private int? exit; private string? detail, map;
    private int? memoryAllocationMiB;
    private long? memoryUsedMiB;
    private ServerNetworkReadiness networkReadiness = new();
    private ServerPresetIdentity? preset;
    private ServerMapProgress mapProgress = new(ServerMapPhase.None);
    private long? networkWaitSince;
    private long sequence, lastBusy = Stopwatch.GetTimestamp(); private readonly Queue<ServerLogLine> logs = new();
    /// <summary>Commands just written, so the engine's echo of each one can be marked exactly once.</summary>
    private readonly ConsoleEchoWindow echoWindow = new();
    // A page must stay well inside the 64 KiB IPC frame even with long lines, and the ring must be
    // large enough that a client paging at its poll interval does not fall behind a chatty server.
    private const int LogPageSize = 128;
    private const int LogCapacity = 2048;
    private readonly string? instancesRoot;
    private Guid lastRunInstance; private DateTime lastRunStamp; private string? lastRunMap;
    private CancellationTokenSource? cancellation; private Task? pending;
    public bool CanIdle(TimeSpan timeout) { lock (sync) return !active && Stopwatch.GetElapsedTime(lastBusy) >= timeout; }
    public void CloseAdmission() { lock (sync) closing = true; }
    public bool Active { get { lock (sync) return active; } }
    public ServerSnapshot Snapshot(long? after = null, Guid? expected = null, Guid? hint = null)
    {
        lock (sync)
        {
            if (expected != null && expected != runId) throw new ServerException("HCSL-SERVER-STALE", "Log cursor belongs to another run.");
            if (after is < 0 || after > sequence) throw new ServerException("HCSL-SERVER-CURSOR", "Log cursor is outside this run; refresh status after a new run.");
            var page = after is { } cursor ? logs.Where(l => l.Sequence > cursor).Take(LogPageSize).ToArray() : [];
            var addresses = LocalServerAddresses.Discover();
            var reported = map; var historical = false;
            if (reported is null && !active && hint is { } wanted && wanted != Guid.Empty) { reported = LastRunMap(wanted); historical = reported is not null; }
            return new(runId, instanceId, state, active, code, loaded, clean, exit, after == null ? sequence : page.LastOrDefault()?.Sequence ?? after.Value,
                after != null && logs.Count > 0 && logs.Peek().Sequence > after + 1, page, detail,
                Mode: "Direct", Map: reported, MapHistorical: historical,
                BindAddress: addresses[0], Access: addresses[0] == "127.0.0.1" ? NetworkAccessMode.Loopback : NetworkAccessMode.Lan,
                ConnectionAddresses: addresses, Preset: preset, MapProgress: active ? mapProgress : new(ServerMapPhase.None),
                NetworkReadiness: active && state is ServerState.Preparing or ServerState.Starting or ServerState.LoadingMap or ServerState.Running
                    ? networkReadiness.WithElapsed(networkWaitSince is { } since ? Stopwatch.GetElapsedTime(since) : TimeSpan.Zero) : new(),
                MemoryAllocationMiB: memoryAllocationMiB, MemoryUsedMiB: memoryUsedMiB);
        }
    }
    /// <summary>Map of the last run that reached readiness, read from the instance directory on demand.
    /// Cached by file timestamp so a 700ms status poll does not re-read the record.</summary>
    private string? LastRunMap(Guid instance)
    {
        if (instancesRoot is null) return null;
        var stamp = ServerLastRunStore.Stamp(instancesRoot, instance);
        if (instance != lastRunInstance || stamp != lastRunStamp)
        {
            lastRunMap = ServerLastRunStore.ReadMap(instancesRoot, instance, out _);
            lastRunInstance = instance; lastRunStamp = stamp;
        }
        return lastRunMap;
    }
    private void Admit(Guid id, int? allocationMiB = null)
    {
        if (closing || active || pending is { IsCompleted: false }) throw new ServerException("HCSL-SERVER-BUSY", "A server is active, cleaning up, or the daemon is stopping.");
        if (id == Guid.Empty) throw new ServerException("HCSL-SERVER-ID", "Instance ID is required.");
        networkReadiness = new(); networkWaitSince = null; preset = null; mapProgress = new(ServerMapPhase.None);
        memoryAllocationMiB = allocationMiB; memoryUsedMiB = null;
        cancellation?.Dispose(); cancellation = new(); runId = Guid.NewGuid(); instanceId = id;
        loaded = false; clean = false; exit = null; map = null; active = true; state = ServerState.Preparing; code = "HCSL-SERVER-PREPARING"; logs.Clear(); sequence = 0; detail = null;
    }
    public ServerSnapshot Start(WorkspaceRequest workspace, ServerStartOptions options)
    {
        if (options.StartTimeoutSeconds is < 1 or > 300) throw new ServerException("HCSL-SERVER-OPTIONS", "Startup timeout must be 1..300 seconds.");
        lock (sync)
        {
            Admit(options.InstanceId, ServerMemoryPolicy.NormalizeAllocation(options.MemoryAllocationMiB)); runWorkspace = workspace; var current = runId!.Value; var token = cancellation!.Token;
            pending = Task.Run(async () =>
            {
                try
                {
                    var outcome = await service.RunAsync(workspace, current, options, new Sink(this, current), token);
                    lock (sync)
                    {
                        code = outcome.Code; loaded = outcome.MapLoaded; clean = outcome.CleanupConfirmed; exit = outcome.ExitCode;
                        state = !clean ? ServerState.RecoveryRequired : code is "HCSL-SERVER-STOPPED" or "HCSL-SERVER-EXITED" or "HCSL-SERVER-STOPPED-FORCED" ? ServerState.Stopped : ServerState.Failed;
                    }
                }
                catch (Exception e)
                {
                    lock (sync)
                    {
                        code = e switch { ServerException s => s.Code, WorkspaceException w => w.Code, DeploymentException d => d.Code, InstanceException i => i.Code, OperationCanceledException => "HCSL-SERVER-STOPPED", _ => "HCSL-SERVER-ERROR" };
                        detail = e is ServerException or WorkspaceException or DeploymentException or InstanceException ? e.Message[..Math.Min(e.Message.Length, 512)] : "Server task failed; inspect the redacted logs.";
                        // Runtime owns cleanup once it launches; thrown errors are preflight rejection or unknown failure.
                        clean = e is ServerException or WorkspaceException or DeploymentException or InstanceException or OperationCanceledException;
                        if (!clean)
                            HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", $"server start failed run={current}: {e.GetType().FullName}\n{e.StackTrace}");
                        state = clean ? code == "HCSL-SERVER-STOPPED" ? ServerState.Stopped : ServerState.Failed : ServerState.RecoveryRequired;
                    }
                }
                finally { lock (sync) { active = !clean; memoryUsedMiB = null; lastBusy = Stopwatch.GetTimestamp(); } }
            });
            return Snapshot();
        }
    }
    /// <summary>Deploy-only run: serialized with start/stop, never launches CS2 and never opens a console.</summary>
    public ServerSnapshot Deploy(WorkspaceRequest workspace, Guid id)
    {
        if (id == Guid.Empty) throw new ServerException("HCSL-SERVER-ID", "Instance ID is required.");
        lock (sync)
        {
            Admit(id); var current = runId!.Value; var token = cancellation!.Token;
            pending = Task.Run(async () =>
            {
                try
                {
                    var receipt = await service.DeployAsync(workspace, id, new Sink(this, current), token);
                    lock (sync)
                    {
                        code = "HCSL-SERVER-DEPLOYED";
                        detail = "Deployment published (" + receipt.CopyMode + ").";
                        loaded = false; exit = null; clean = true; state = ServerState.Stopped;
                    }
                }
                catch (Exception e)
                {
                    lock (sync)
                    {
                        code = e switch { ServerException s => s.Code, WorkspaceException w => w.Code, DeploymentException d => d.Code, InstanceException i => i.Code, OperationCanceledException => "HCSL-SERVER-STOPPED", _ => "HCSL-SERVER-ERROR" };
                        detail = e is ServerException or WorkspaceException or DeploymentException or InstanceException ? e.Message[..Math.Min(e.Message.Length, 512)] : "Deployment failed; inspect the redacted logs.";
                        clean = e is ServerException or WorkspaceException or DeploymentException or InstanceException or OperationCanceledException;
                        state = clean ? (code == "HCSL-SERVER-STOPPED" ? ServerState.Stopped : ServerState.Failed) : ServerState.RecoveryRequired;
                    }
                }
                finally { lock (sync) { active = !clean; lastBusy = Stopwatch.GetTimestamp(); } }
            });
            return Snapshot();
        }
    }

    /// <summary>Read-only deployment preview; the deployment service takes its own lease, so no run state changes.</summary>
    public Task<DeploymentPlan> PlanDeployment(WorkspaceRequest workspace, Guid id) =>
        service.PlanDeploymentAsync(workspace, id);

    /// <summary>Recover a leftover deployment journal; serialized with deploy/start/stop and never launches CS2.</summary>
    public ServerSnapshot RecoverDeployment(WorkspaceRequest workspace, Guid id)
    {
        if (id == Guid.Empty) throw new ServerException("HCSL-SERVER-ID", "Instance ID is required.");
        lock (sync)
        {
            Admit(id); var current = runId!.Value; var token = cancellation!.Token;
            pending = Task.Run(async () =>
            {
                try
                {
                    var outcome = await service.RecoverDeploymentAsync(workspace, id, new Sink(this, current), token);
                    lock (sync)
                    {
                        code = "HCSL-SERVER-DEPLOY-RECOVERED";
                        detail = outcome;
                        loaded = false; exit = null; clean = true; state = ServerState.Stopped;
                    }
                }
                catch (Exception e)
                {
                    lock (sync)
                    {
                        code = e switch { ServerException s => s.Code, WorkspaceException w => w.Code, DeploymentException d => d.Code, InstanceException i => i.Code, OperationCanceledException => "HCSL-SERVER-STOPPED", _ => "HCSL-SERVER-ERROR" };
                        detail = e is ServerException or WorkspaceException or DeploymentException or InstanceException ? e.Message[..Math.Min(e.Message.Length, 512)] : "Deployment recovery failed; inspect the redacted logs.";
                        clean = e is ServerException or WorkspaceException or DeploymentException or InstanceException or OperationCanceledException;
                        state = clean ? (code == "HCSL-SERVER-STOPPED" ? ServerState.Stopped : ServerState.Failed) : ServerState.RecoveryRequired;
                    }
                }
                finally { lock (sync) { active = !clean; lastBusy = Stopwatch.GetTimestamp(); } }
            });
            return Snapshot();
        }
    }

    /// <summary>Online roster for the current run. Never queues behind a stop; never invents an empty list.</summary>
    public Task<PlayerRoster> PlayersAsync(Guid target, CancellationToken ct = default)
    {
        Guid? current; ServerState current_state;
        lock (sync)
        {
            current = runId;
            current_state = state;
            if (closing || !active || current is null || (instanceId is { } running && target != Guid.Empty && running != target))
                return Task.FromException<PlayerRoster>(new ServerException(PlayerRosterErrorCodes.State, "The server is not running for this instance."));
            if (current_state != ServerState.Running)
                return Task.FromException<PlayerRoster>(new ServerException(PlayerRosterErrorCodes.State, "The server is " + current_state + "; the roster is only available while it runs."));
        }
        return service.QueryPlayersAsync(current.Value, ct);
    }

    /// <summary>
    /// Kick one connected client. The roster is re-read first so a recycled userid can never remove the
    /// wrong person; the receipt only means "written to the console", never "the client is gone".
    /// </summary>
    public async Task<ServerKickResult> KickAsync(ServerKickCommand command, CancellationToken ct = default)
    {
        Guid? current;
        lock (sync)
        {
            current = runId;
            if (closing || !active || current is null || current != command.RunId)
                throw new ServerException("HCSL-KICK-STATE", "That run is no longer active; refresh the roster.");
            if (state != ServerState.Running)
                throw new ServerException("HCSL-KICK-STATE", "The server is " + state + "; there is nobody to kick.");
        }
        var console = ServerKickRules.Command(command);
        var roster = await service.QueryPlayersAsync(current.Value, ct);
        var target = ServerKickRules.Target(roster, command);
        var receipt = await service.SendConsoleAsync(new(current.Value, Guid.NewGuid(), console, ConfirmMutation: true), ct);
        if (receipt.Delivery != ConsoleDelivery.Written)
            return new(false, receipt.Code, command.UserId, target.SteamId64, console, target);
        PlayerRoster? after = null;
        try { after = await service.QueryPlayersAsync(current.Value, ct); }
        catch (Exception e) when (e is ServerException or IOException or OperationCanceledException) { }
        return new(true, "HCSL-KICK-WRITTEN", command.UserId, target.SteamId64, console, target, after);
    }

    public async Task<ServerConsoleReceipt[]> SendCfgBatchAsync(CfgBatchCommand command, CancellationToken ct)
    {
        var snapshot = Snapshot();
        var workspace = runWorkspace;
        if (workspace is null || snapshot.RunId != command.RunId || snapshot.InstanceId != command.InstanceId ||
            snapshot.Preset?.Id != command.PresetId || snapshot.State != ServerState.Running || !snapshot.Active)
            throw new ServerException("HCSL-CFG-RUN", "Running target does not match.");
        if (command.Files is not { Length: >= 1 and <= 32 })
            throw new ServerException("HCSL-CFG-LIMIT", "Choose 1–32 CFG files.");
        var store = new HCSL.Infrastructure.Storage.LocalPresetCfgStore();
        var paths = new List<string>();
        foreach (var file in command.Files)
        {
            ct.ThrowIfCancellationRequested();
            if (file is not { Path.Length: > 0, Hash.Length: > 0 })
                throw new ServerException("HCSL-CFG-REQUEST", "CFG path and hash are required.");
            var path = PresetCfgRules.Path(file.Path, requireCfgFile: true);
            var saved = store.Execute(workspace, new(PresetCfgAction.Read, command.InstanceId, command.PresetId, Name: path));
            if (saved.Hash is null || saved.Hash != file.Hash)
                throw new ServerException("HCSL-CFG-CONFLICT", $"File changed: {path}");
            paths.Add(path);
        }
        CancellationToken runToken;
        lock (sync)
        {
            if (runId != command.RunId || !active || state != ServerState.Running || closing || cancellation?.IsCancellationRequested != false)
                throw new ServerException("HCSL-CFG-RUN", "Running target changed.");
            runToken = cancellation.Token;
        }
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, runToken);
        return await service.SendCfgBatchAsync(command.RunId, [.. paths], receipt =>
        {
            if (receipt is not { Delivery: ConsoleDelivery.Written, DisplayText: { } text }) return;
            lock (sync)
                if (receipt.RunId == runId && active) echoWindow.Record(text, DateTimeOffset.UtcNow);
        }, stop.Token);
    }

    public Task<ServerConsoleReceipt> SendConsoleAsync(ServerConsoleCommand command, CancellationToken ct = default)
    {
        ServerConsoleRules.ValidateConfirmed(command);
        lock (sync)
        {
            if (command.CommandId == Guid.Empty || command.RunId == Guid.Empty || command.RunId != runId)
                return Task.FromResult(new ServerConsoleReceipt(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-STALE"));
            if (closing || !active || state is not (ServerState.Starting or ServerState.LoadingMap or ServerState.Running) || cancellation?.IsCancellationRequested == true)
                return Task.FromResult(new ServerConsoleReceipt(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-STATE"));
            // Admission is synchronous up to the runtime's first await; stop marks cancellation before any later write.
            return SendAndTrackAsync(command, ct);
        }
    }

    /// <summary>
    /// Writes the command and remembers it, so the engine's echo of that line can be marked in the console. The
    /// echoed line itself comes from the server; HCSL never adds one (sensitive text stays redacted upstream).
    /// </summary>
    private async Task<ServerConsoleReceipt> SendAndTrackAsync(ServerConsoleCommand command, CancellationToken ct)
    {
        var receipt = await service.SendConsoleAsync(command, ct);
        if (receipt.Delivery != ConsoleDelivery.Written) return receipt;
        lock (sync)
        {
            if (command.RunId != runId || !active) return receipt;
            echoWindow.Record(receipt.DisplayText ?? command.Text, DateTimeOffset.UtcNow);
        }
        return receipt;
    }
    public ServerSnapshot Stop(Guid? expected)
    {
        lock (sync)
        {
            if (expected == null || expected != runId) throw new ServerException("HCSL-SERVER-STALE", "Stop requires the current run ID.");
            if (state == ServerState.RecoveryRequired) throw new ServerException("HCSL-SERVER-RECOVERY", "Inspect and recover the previous session first.");
            if (!active) return Snapshot();
            state = ServerState.Stopping; code = "HCSL-SERVER-STOPPING"; cancellation!.Cancel(); return Snapshot();
        }
    }
    public ServerSnapshot Recover(WorkspaceRequest workspace, Guid id, Guid? expected)
    {
        lock (sync)
        {
            if (closing || pending is { IsCompleted: false }) throw new ServerException("HCSL-SERVER-BUSY", "A task is still active.");
            if (id == Guid.Empty) throw new ServerException("HCSL-SERVER-ID", "Instance ID is required.");
            active = false; Admit(id); code = "HCSL-SERVER-RECOVERING";
            pending = Task.Run(() =>
            {
                try { service.Recover(workspace, id, expected); lock (sync) { clean = true; state = ServerState.Stopped; code = "HCSL-SERVER-RECOVERED"; } }
                catch (Exception e) { lock (sync) { clean = false; state = ServerState.RecoveryRequired; code = e is ServerException s ? s.Code : e is WorkspaceException w ? w.Code : "HCSL-SERVER-RECOVERY"; } }
                finally { lock (sync) { active = !clean; lastBusy = Stopwatch.GetTimestamp(); } }
            });
            return Snapshot();
        }
    }
    public static string? MapFrom(string line) => ServerLastRunStore.MapFrom(line);
    private sealed class Sink(ServerOperations owner, Guid run) : IProgress<ServerRuntimeEvent>
    {
        public void Report(ServerRuntimeEvent e)
        {
            lock (owner.sync)
            {
                if (owner.runId != run) return;
                if (owner.cancellation?.IsCancellationRequested != true && e.MemoryUsedMiB is { } usedMiB)
                    owner.memoryUsedMiB = usedMiB;
                if (e.Code == "HCSL-SERVER-MEMORY") return;
                if (owner.cancellation?.IsCancellationRequested != true && e.NetworkReadiness is { } readiness)
                    owner.networkReadiness = readiness;
                if (owner.cancellation?.IsCancellationRequested != true && e.MapProgress is { } progress) owner.mapProgress = progress;
                if (e.Log != null)
                {
                    var line = e.Log.Length > 512 ? e.Log[..512] : e.Log;
                    var receivedAt = e.LogReceivedAt ?? DateTimeOffset.UtcNow;
                    // The engine echoes a written command in its own output; mark that line instead of writing one.
                    var echo = owner.echoWindow.TryConsume(line, receivedAt, out _);
                    owner.logs.Enqueue(new(++owner.sequence, line, receivedAt, echo));
                    while (owner.logs.Count > LogCapacity) owner.logs.Dequeue();
                    // The map name only ever appears once, in the launch log; keep it so later status
                    // replies and log pages can still name the running map.
                    if (MapFrom(line) is { } name) owner.map = name;
                    return;
                }
                if (owner.cancellation?.IsCancellationRequested == true) return;
                if (e.Preset is { } preparedPreset) owner.preset = preparedPreset;
                if (e.Map is { } actualMap && ServerLastRunStore.IsMapName(actualMap)) owner.map = actualMap;
                if (e.State == ServerState.LoadingMap) { owner.loaded = false; owner.map = null; }
                owner.state = e.State; owner.code = e.Code;
                if (e.State == ServerState.Running)
                {
                    owner.loaded = true;
                    owner.networkWaitSince ??= Stopwatch.GetTimestamp();
                }
            }
        }
    }
    public async ValueTask DisposeAsync()
    {
        Task? task; lock (sync) { closing = true; cancellation?.Cancel(); task = pending; }
        if (task != null) await task; cancellation?.Dispose();
        lock (sync) if (active && !clean) throw new ServerException("HCSL-SERVER-RECOVERY", "Server cleanup was not confirmed; ownership markers were preserved.");
    }
}

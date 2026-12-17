using System.Diagnostics;
using HCSL.Core;
using HCSL.Application.Instances;
using System.IO.Pipes;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Contracts;
using HCSL.Daemon.Workers;
using HCSL.Daemon.Lifecycle;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Server;
using HCSL.Infrastructure.Storage;

namespace HCSL.Daemon.Ipc;

public sealed class LocalDaemonServer(string pipeName, SteamCmdOperations operations, TimeSpan? idleTimeout = null, ServerOperations? servers = null, WorkspacePaths? defaultWorkspace = null)
{
    private static readonly HCSL.Infrastructure.Frameworks.FrameworkManager Frameworks = new();
    /// <summary>Running framework installs, keyed by request id, so a later Cancel can abort the download.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, CancellationTokenSource> frameworkInstalls = new();
    /// <summary>Latest measured transfer per framework install, read by lightweight progress polls.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, TransferSnapshot> frameworkTransfers = new();
    private readonly object activity = new();
    private int activeRequests;
    private bool shutdownAccepted;
    internal Action? BeforeFrameworkCatalog { get; init; }
    private readonly bool traceTiming = Environment.GetEnvironmentVariable("HCSL_IPC_TIMING") == "1";
    private long traceSequence;
    private readonly object timingLock = new();
    private readonly List<string> timingEvents = new();
    private int droppedTimingEvents;
    private long lastActivity = Stopwatch.GetTimestamp();
    private readonly Guid instance = Guid.NewGuid();
    public async Task RunAsync(CancellationToken ct)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ct = lifetime.Token;
        var clients = new List<Task>();
        using var slots = new SemaphoreSlim(8);
        NamedPipeServerStream listener = CreateListener();
        HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "listening pipe=" + pipeName + " maxClients=8");
        var idle = WatchIdleAsync(lifetime);
        var timingFlush = traceTiming ? FlushTimingPeriodicallyAsync(lifetime.Token) : Task.CompletedTask;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await slots.WaitAsync(ct);
                bool handedOff = false;
                try
                {
                    try { await listener.WaitForConnectionAsync(ct); }
                    catch (IOException)
                    {
                        var failed = listener;
                        listener = CreateListener();
                        failed.Dispose();
                        continue;
                    }
                    var accepted = listener;
                    // Keep a listener alive before serving: a fast client may finish synchronously.
                    // Otherwise Unix's shared socket can disappear and reset queued connections.
                    listener = CreateListener();
                    lock (activity)
                    {
                        if (shutdownAccepted)
                        {
                            accepted.Dispose();
                            continue;
                        }
                        activeRequests++;
                    }
                    // A buffered read and synchronous handler work must never run on the accept loop.
                    // Do not cancel scheduling: ServeAsync owns the connection and releases its slot.
                    clients.Add(Task.Run(() => ServeAsync(accepted, slots, lifetime)));
                    handedOff = true;
                    clients.RemoveAll(t => t.IsCompleted);
                }
                finally { if (!handedOff) slots.Release(); }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally
        {
            lifetime.Cancel();
            listener.Dispose();
            await Task.WhenAll(clients);
            await idle;
            await timingFlush;
            if (traceTiming) FlushTiming();
        }
    }

    private async Task FlushTimingPeriodicallyAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(12));
        try
        {
            while (await timer.WaitForNextTickAsync(ct)) FlushTiming();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private void FlushTiming()
    {
        string[] batch;
        int dropped;
        lock (timingLock)
        {
            if (timingEvents.Count == 0) return;
            batch = timingEvents.ToArray();
            timingEvents.Clear();
            dropped = droppedTimingEvents;
            droppedTimingEvents = 0;
        }
        // Each buffered entry carries the event timestamp, not the time the batch reached disk.
        HCSL.Application.Diagnostics.DiagnosticsLog.Write("ipc-timing", $"pid={Environment.ProcessId} batch={batch.Length} dropped={dropped}"
            + Environment.NewLine + string.Join(Environment.NewLine, batch));
    }
    private async Task WatchIdleAsync(CancellationTokenSource lifetime)
    {
        var timeout = idleTimeout ?? TimeSpan.FromSeconds(60);
        if (timeout <= TimeSpan.Zero) return;
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                await Task.Delay(250, lifetime.Token);
                bool exit;
                lock (activity)
                {
                    exit = activeRequests == 0 && Stopwatch.GetElapsedTime(lastActivity) >= timeout
                        && (servers?.CanIdle(timeout) ?? true) && operations.TryBeginIdleShutdown(timeout);
                    if (exit) servers?.CloseAdmission();
                }
                if (exit)
                {
                    HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "idle exit: no requests for " + timeout.TotalSeconds + "s");
                    lifetime.Cancel();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
    }
    private NamedPipeServerStream CreateListener() => OperatingSystem.IsWindows()
        ? WindowsPipeAccess.Create(pipeName)
        : new(pipeName, PipeDirection.InOut, 16, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    private LocalResponse RequestIdleShutdown(LocalRequest request)
    {
        if (request.Version != LocalProtocol.Version)
            return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        lock (activity)
        {
            if (activeRequests != 1 || !(servers?.CanIdle(TimeSpan.Zero) ?? true) ||
                !operations.TryBeginIdleShutdown(TimeSpan.Zero))
                return new(LocalProtocol.Version, request.Id, false, "HCSL-DAEMON-BUSY");
            servers?.CloseAdmission();
            shutdownAccepted = true;
            return new(LocalProtocol.Version, request.Id, true);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, SemaphoreSlim slots, CancellationTokenSource lifetime)
    {
        var shutdown = lifetime.Token;
        var exitAfterReply = false;
        var traceId = traceTiming ? Interlocked.Increment(ref traceSequence) : 0;
        var accepted = traceTiming ? Stopwatch.GetTimestamp() : 0;
        long decoded = 0;
        RequestKind? kind = null;
        var outcome = "aborted";
        void Trace(string text)
        {
            var line = FormattableString.Invariant($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [ipc-timing] pid={Environment.ProcessId} seq={traceId} {text}");
            lock (timingLock)
            {
                if (timingEvents.Count < 2048) timingEvents.Add(line);
                else droppedTimingEvents++;
            }
        }
        if (traceTiming) Trace("accepted");
        using (pipe)
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(shutdown))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                var request = await LocalProtocol.ReadAsync<LocalRequest>(pipe, deadline.Token);
                if (traceTiming)
                {
                    decoded = Stopwatch.GetTimestamp();
                    kind = request.Kind;
                    Trace(FormattableString.Invariant($"start kind={kind} read_ms={Stopwatch.GetElapsedTime(accepted, decoded).TotalMilliseconds:F1}"));
                }
                if (request.Kind == RequestKind.Baseline)
                    deadline.CancelAfter(TimeSpan.FromMinutes(10));
                else if (request.Kind is RequestKind.FrameworkCheck or RequestKind.FrameworkInstall or RequestKind.FrameworkCatalog)
                    deadline.CancelAfter(TimeSpan.FromMinutes(20));
                else if (request.Kind == RequestKind.PluginCfg)
                    deadline.CancelAfter(TimeSpan.FromMinutes(5));
#if DEBUG
                else if (IsDirectoryMigration(request))
                    deadline.CancelAfter(TimeSpan.FromMinutes(29));
#endif
                LocalResponse response;
                try { response = request.Kind == RequestKind.ShutdownIfIdle ? RequestIdleShutdown(request)
                    : request.Kind == RequestKind.Baseline ? await BaselineAsync(request, deadline.Token)
                    : request.Kind == RequestKind.FrameworkProgress ? FrameworkProgress(request)
                    : request.Kind == RequestKind.FrameworkCatalog ? await FrameworkCatalogAsync(request, deadline.Token)
                    : request.Kind == RequestKind.FrameworkCheck ? await FrameworkCheckAsync(request, deadline.Token)
                    : request.Kind == RequestKind.FrameworkInstall ? await FrameworkInstallAsync(request, deadline.Token)
                    : request.Kind == RequestKind.Admin ? await AdminAsync(request, deadline.Token)
                    : request.Kind == RequestKind.Server && DeserializeServerAction(request) == ServerAction.Kick ? await KickAsync(request, deadline.Token)
                    : request.Kind == RequestKind.Server && DeserializeServerAction(request) == ServerAction.Players ? await PlayersAsync(request, deadline.Token)
                    : request.Kind == RequestKind.CfgBatch ? await CfgBatchAsync(request, deadline.Token)
                    : request.Kind == RequestKind.ServerConsole ? await ConsoleAsync(request, deadline.Token)
                    : request.Kind == RequestKind.Server && DeserializeServerAction(request) == ServerAction.PlanDeployment ? await PlanDeploymentAsync(request, deadline.Token)
                    : request.Kind == RequestKind.MapCatalog && request.Version == LocalProtocol.Version
                    ? await MapCatalogAsync(request, deadline)
                    : Dispatch(request); }
                catch (ServerException ex) { response = new(LocalProtocol.Version, request.Id, false, ex.Code, ex.Message); }
                catch (DeploymentException ex) { response = new(LocalProtocol.Version, request.Id, false, ex.Code, ex.Message); }
                catch (InstanceException ex) { response = new(LocalProtocol.Version, request.Id, false, ex.Code, ex.Message); }
                catch (WorkspaceException ex) { response = new(LocalProtocol.Version, request.Id, false, ex.Code, ex.Message); }
                catch (OperationRejected ex) { response = new(LocalProtocol.Version, request.Id, false, ex.Code, ex.Message); }
                catch (Exception ex) { response = new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-ERROR", "Local request failed."); HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "request failed kind=" + request.Kind + " error=" + ex.GetType().Name + ": " + ex.Message); }
                exitAfterReply = request.Kind == RequestKind.ShutdownIfIdle && response.Success;
                response = response with { InstanceId = instance, ProcessId = Environment.ProcessId, DaemonBuild = build };
                if (traceTiming)
                    Trace(FormattableString.Invariant($"handled kind={kind} handler_ms={Stopwatch.GetElapsedTime(decoded).TotalMilliseconds:F1}"));
                await LocalProtocol.WriteAsync(pipe, response, deadline.Token);
                outcome = response.Success ? "ok" : "rejected";
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or JsonException or InvalidDataException or ArgumentException)
            {
                outcome = deadline.IsCancellationRequested ? "cancelled" : "connection-error";
                // Broken/oversized clients are closed; request contents, especially secrets, are never logged.
                HCSL.Application.Diagnostics.DiagnosticsLog.Write("daemon", "client closed: " + ex.GetType().Name + (deadline.IsCancellationRequested ? " (request deadline)" : ""));
            }
            finally
            {
                if (traceTiming)
                    Trace(FormattableString.Invariant($"end kind={kind?.ToString() ?? "unread"} outcome={outcome} total_ms={Stopwatch.GetElapsedTime(accepted).TotalMilliseconds:F1}"));
                if (exitAfterReply) lifetime.Cancel();
                lock (activity) { activeRequests--; lastActivity = Stopwatch.GetTimestamp(); }
                slots.Release();
            }
        }
    }
#if DEBUG
    private static bool IsDirectoryMigration(LocalRequest request)
    {
        if (request.Kind != RequestKind.Instances || request.Version != LocalProtocol.Version) return false;
        try
        {
            return JsonSerializer.Deserialize(request.InstanceCommandJson ?? "null", InstancePayloadJsonContext.Default.InstanceCommand)
                ?.Action == InstanceAction.MigrateDirectoryNames;
        }
        catch (JsonException) { return false; }
    }
#endif

    private static ServerAction? DeserializeServerAction(LocalRequest request)
    {
        try { return ReadServerCommand(request)?.Action; }
        catch (JsonException) { return null; }
    }
    private static ServerCommand? ReadServerCommand(LocalRequest request) =>
        JsonSerializer.Deserialize(request.ServerCommandJson ?? "null", InstancePayloadJsonContext.Default.ServerCommand);

    private async Task<LocalResponse> PlanDeploymentAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        if (servers is null) throw new ServerException("HCSL-SERVER-UNAVAILABLE", "Server lifecycle service is unavailable.");
        var command = ReadServerCommand(request)
            ?? throw new ServerException("HCSL-SERVER-OPTIONS", "Server command is required.");
        var paths = request.Options?.Workspace ?? throw new ServerException("HCSL-OPTIONS", "Workspace is required.");
        var plan = await servers.PlanDeployment(new(paths.SettingsRoot, paths.DataRoot, paths.LibraryRoot), command.InstanceId);
        return new(LocalProtocol.Version, request.Id, true, DeploymentPlanJson: JsonSerializer.Serialize(plan, InstancePayloadJsonContext.Default.DeploymentPlan));
    }
    /// <summary>Startup baseline status/refresh. Refresh writes only the library-local baseline.</summary>
    private Task<LocalResponse> BaselineAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return Task.FromResult(new LocalResponse(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION"));
        var workspace = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.BaselineJson ?? "null", InstancePayloadJsonContext.Default.BaselineCommand)
            ?? throw new InstanceException("HCSL-BASELINE-REQUEST", "Baseline action is required.");
        if (!Enum.IsDefined(command.Action))
            throw new InstanceException("HCSL-BASELINE-REQUEST", "Unknown baseline action.");
        var layout = new WorkspaceLayout(workspace.SettingsRoot, workspace.DataRoot, workspace.LibraryRoot,
            Path.Combine(workspace.LibraryRoot, "steamcmd"), Path.Combine(workspace.DataRoot, "instances"),
            Path.Combine(workspace.LibraryRoot, "server"), Path.Combine(workspace.LibraryRoot, "runtime"));
        var stateFile = Path.Combine(layout.LibraryRoot, ".hcsl", "cs2-install.json");
        if (!File.Exists(stateFile))
            throw new InstanceException("HCSL-BASELINE-NOT-READY", "No managed CS2 installation is available.");
        using var state = JsonDocument.Parse(File.ReadAllText(stateFile));
        var status = state.RootElement.TryGetProperty("Status", out var statusValue) ? statusValue.GetString() : null;
        var buildId = state.RootElement.TryGetProperty("BuildId", out var buildValue) ? buildValue.GetString() : null;
        if (status != "Ready" || string.IsNullOrWhiteSpace(buildId))
            throw new InstanceException("HCSL-BASELINE-NOT-READY", "CS2 installation is not Ready; finish or repair it first.");
        if (command.Action == BaselineAction.Status)
        {
            var (source, installed, localBuild) = RuntimeDeploymentService.BaselineStatus(layout, buildId);
            return Task.FromResult(new LocalResponse(LocalProtocol.Version, request.Id, true,
                BaselineResultJson: JsonSerializer.Serialize(new BaselineResult(installed, source, localBuild.Length == 0 ? null : localBuild,
                    Path.Combine(layout.LibraryRoot, ".hcsl", "linux-startup-baseline.json")), InstancePayloadJsonContext.Default.BaselineResult)));
        }
        if (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running)
            throw new InstanceException("HCSL-BASELINE-BUSY", "Stop the server/SteamCMD and complete recovery before refreshing the baseline.");
        using (new LocalWorkspaceManager().Acquire(new WorkspaceRequest(workspace.SettingsRoot, workspace.DataRoot, workspace.LibraryRoot)))
            RuntimeDeploymentService.RebuildLocalBaseline(layout, buildId, Guid.NewGuid());
        var result = RuntimeDeploymentService.BaselineStatus(layout, buildId);
        return Task.FromResult(new LocalResponse(LocalProtocol.Version, request.Id, true,
            BaselineResultJson: JsonSerializer.Serialize(new BaselineResult(result.BuildId, result.Source, result.LocalBuildId,
                Path.Combine(layout.LibraryRoot, ".hcsl", "linux-startup-baseline.json")), InstancePayloadJsonContext.Default.BaselineResult)));
    }
    private async Task<LocalResponse> FrameworkCatalogAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        var paths = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.FrameworkCatalogJson ?? "null", InstancePayloadJsonContext.Default.FrameworkCatalogCommand)
            ?? throw new InstanceException("HCSL-FRAMEWORK-ID", "Framework catalog command is required.");
        BeforeFrameworkCatalog?.Invoke();
        var result = await Frameworks.CatalogAsync(new(paths.SettingsRoot, paths.DataRoot, paths.LibraryRoot), command, ct);
        return new(LocalProtocol.Version, request.Id, true, FrameworkCatalogJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.FrameworkCatalogResult));
    }

    private async Task<LocalResponse> FrameworkCheckAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        var paths = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = request.FrameworkCheckJson is { Length: > 0 } json
            ? JsonSerializer.Deserialize(json, InstancePayloadJsonContext.Default.FrameworkCheckCommand)
            : null;
        var result = await Frameworks.CheckAsync(new(paths.SettingsRoot, paths.DataRoot, paths.LibraryRoot), command?.Id, ct);
        return new(LocalProtocol.Version, request.Id, true, FrameworkCheckJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.FrameworkCheckResult));
    }
    /// <summary>
    /// Cancels whichever unit of work owns the id: a framework install in flight, otherwise the
    /// SteamCMD operation. The install's own cleanup runs in its finally block, so a cancelled
    /// download leaves no partial file behind.
    /// </summary>
    private OperationSnapshot CancelWork(Guid? operationId)
    {
        // A framework install is not a SteamCMD task; reporting it to operations.Cancel would raise
        // HCSL-TASK-NOTFOUND even though the cancel itself succeeded.
        if (operationId is { } id && frameworkInstalls.TryRemove(id, out var install))
        {
            install.Cancel();
            return operations.Snapshot();
        }
        return operations.Cancel(operationId);
    }

    private async Task<LocalResponse> FrameworkInstallAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        var paths = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.FrameworkInstallJson ?? "null", InstancePayloadJsonContext.Default.FrameworkInstallCommand)
            ?? throw new InstanceException("HCSL-FRAMEWORK-ID", "Framework install command is required.");
        if (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running)
            throw new InstanceException("HCSL-FRAMEWORK-BUSY", "Stop the server/SteamCMD and complete recovery before installing a framework.");
        using var install = CancellationTokenSource.CreateLinkedTokenSource(ct);
        frameworkInstalls[request.Id] = install;
        frameworkTransfers[request.Id] = new TransferSnapshot(HCSL.Contracts.TransferPhase.Idle);
        // Publish on the download's own execution path: queued callbacks can reorder samples
        // or repopulate the dictionary after the install removes its entry.
        var progress = new FrameworkTransferSink(request.Id);
        try
        {
            var result = await Frameworks.InstallAsync(new(paths.SettingsRoot, paths.DataRoot, paths.LibraryRoot), command, install.Token, progress);
            return new(LocalProtocol.Version, request.Id, true, FrameworkInstallResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.FrameworkInstallResult));
        }
        finally
        {
            frameworkInstalls.TryRemove(request.Id, out _);
            frameworkTransfers.TryRemove(request.Id, out _);
        }
    }

    private sealed class FrameworkTransferSink(Guid requestId) : IProgress<TransferProgress>
    {
        public void Report(TransferProgress value) =>
            frameworkTransfers[requestId] = new TransferSnapshot(Enum.Parse<HCSL.Contracts.TransferPhase>(value.Phase.ToString()),
                value.DoneBytes, value.TotalBytes, value.BytesPerSecond, value.Percent);
    }

    /// <summary>Read-only progress for one framework install; returns nothing once it finished.</summary>
    private static LocalResponse FrameworkProgress(LocalRequest request)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        var transfer = request.OperationId is { } id && frameworkTransfers.TryGetValue(id, out var value) ? value : null;
        return new(LocalProtocol.Version, request.Id, true, TransferJson: transfer is null ? null : JsonSerializer.Serialize(transfer, InstancePayloadJsonContext.Default.TransferSnapshot));
    }
    private async Task<LocalResponse> AdminAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.AdminJson ?? "null", InstancePayloadJsonContext.Default.AdminCommand)
            ?? throw new InstanceException("HCSL-ADMIN-REQUEST", "Admin command is required.");
        var workspace = new WorkspaceRequest(p.SettingsRoot, p.DataRoot, p.LibraryRoot);
        var store = new LocalAdminStore();
        if (command.Action == AdminAction.Reload)
        {
            var snapshot = store.Execute(workspace, command with { Action = AdminAction.List });
            var reload = await ReloadAdminsAsync(snapshot.Snapshot.SourceId, ct);
            var reloaded = new AdminResult(snapshot.Snapshot, "HCSL-ADMIN-RELOADED", [], reload);
            return new(LocalProtocol.Version, request.Id, true, AdminResultJson: JsonSerializer.Serialize(reloaded, InstancePayloadJsonContext.Default.AdminResult));
        }
        var result = store.Execute(workspace, command);
        if (command.Action == AdminAction.Apply || command.GroupMutations is not null)
            result = result with { Reload = await ReloadAdminsAsync(result.Snapshot.SourceId, ct) };
        return new(LocalProtocol.Version, request.Id, true, AdminResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.AdminResult));
    }

    /// <summary>Apply a written admin list: frameworks with a console command get it; native readers need a restart.</summary>
    private async Task<string?> ReloadAdminsAsync(string? sourceId, CancellationToken ct)
    {
        if (AdminRules.Capabilities(sourceId) is not { } capabilities) return null;
        if (capabilities.Reload == AdminReloadKind.Restart)
            return capabilities.SourceName + " reads this file in native code; restart the server to apply";
        if (capabilities.Reload == AdminReloadKind.HotReload)
            return capabilities.SourceName + " is expected to hot reload the file; verify in game";
        if (capabilities.ReloadCommand is not { } consoleCommand) return null;
        if (servers is null) return "daemon has no server runtime; applies at next start";
        var snapshot = servers.Snapshot();
        if (!snapshot.Active || snapshot.RunId is not { } runId
            || snapshot.State is not (ServerState.Starting or ServerState.LoadingMap or ServerState.Running))
            return "server is not running; applies at next start";
        var receipt = await servers.SendConsoleAsync(new(runId, Guid.NewGuid(), consoleCommand, ConfirmMutation: true), ct);
        return receipt.Delivery == ConsoleDelivery.Written
            ? consoleCommand + " sent (" + receipt.Code + ")"
            : consoleCommand + " rejected (" + receipt.Code + ")";
    }

    private async Task<LocalResponse> KickAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        if (servers is null) throw new ServerException("HCSL-SERVER-UNAVAILABLE", "Server lifecycle service is unavailable.");
        var command = JsonSerializer.Deserialize(request.ServerKickJson ?? "null", InstancePayloadJsonContext.Default.ServerKickCommand)
            ?? throw new ServerException("HCSL-KICK-TARGET", "Kick command is required.");
        var result = await servers.KickAsync(command, ct);
        return new(LocalProtocol.Version, request.Id, true, ServerKickResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.ServerKickResult));
    }

    private async Task<LocalResponse> PlayersAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        if (servers is null) throw new ServerException("HCSL-SERVER-UNAVAILABLE", "Server lifecycle service is unavailable.");
        var command = ReadServerCommand(request)
            ?? throw new ServerException("HCSL-SERVER-OPTIONS", "Server command is required.");
        var roster = await servers.PlayersAsync(command.InstanceId, ct);
        var snapshot = servers.Snapshot(hint: command.InstanceId == Guid.Empty ? null : command.InstanceId) with { PlayerRoster = roster };
        return new(LocalProtocol.Version, request.Id, true, ServerSnapshotJson: JsonSerializer.Serialize(snapshot, InstancePayloadJsonContext.Default.ServerSnapshot));
    }

    private async Task<LocalResponse> CfgBatchAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        if (servers is null) throw new ServerException("HCSL-CONSOLE-UNAVAILABLE", "Server runtime unavailable.");
        var command = JsonSerializer.Deserialize(request.PresetCfgJson ?? "null", InstancePayloadJsonContext.Default.CfgBatchCommand)
            ?? throw new ServerException("HCSL-CFG-REQUEST", "CFG batch required.");
        var receipts = await servers.SendCfgBatchAsync(command, ct);
        return new(LocalProtocol.Version, request.Id, true, ConsoleReceiptJson: JsonSerializer.Serialize(receipts, InstancePayloadJsonContext.Default.ServerConsoleReceiptArray));
    }

    private async Task<LocalResponse> ConsoleAsync(LocalRequest request, CancellationToken ct)
    {
        if (request.Version != LocalProtocol.Version) return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION");
        if (servers is null) throw new ServerException("HCSL-CONSOLE-UNAVAILABLE", "Server runtime unavailable.");
        var command = JsonSerializer.Deserialize(request.ServerConsoleJson ?? "null", InstancePayloadJsonContext.Default.ServerConsoleCommand)
            ?? throw new ServerException("HCSL-CONSOLE-INPUT", "Console query required.");
        var receipt = await servers.SendConsoleAsync(command, ct);
        return new(LocalProtocol.Version, request.Id, true, ConsoleReceiptJson: JsonSerializer.Serialize(receipt, InstancePayloadJsonContext.Default.ServerConsoleReceipt));
    }
    private LocalResponse Dispatch(LocalRequest request)
    {
        if (request.Version != LocalProtocol.Version)
            return new(LocalProtocol.Version, request.Id, false, "HCSL-IPC-VERSION", "Unsupported local protocol version.");
        return request.Kind switch
        {
            RequestKind.Hello => Hello(request),
            RequestKind.ContentStatus => new(LocalProtocol.Version, request.Id, true,
                ContentStatusJson: JsonSerializer.Serialize(HCSL.Infrastructure.Steam.Cs2ContentStatusReader.Read(RequiredOptions(request).Workspace.LibraryRoot),
                    InstancePayloadJsonContext.Default.Cs2ContentStatus)),
            RequestKind.Instances => Instances(request),
            RequestKind.PresetCfg => PresetCfg(request),
            RequestKind.MapPool => MapPool(request),
            RequestKind.MapPoolLibrary => MapPoolLibrary(request),
            RequestKind.Plugin => Plugin(request),
            RequestKind.PluginImport => PluginImport(request),
            RequestKind.PluginImportProbe => PluginImportProbe(request),
            RequestKind.PluginCfg => PluginCfg(request),
            RequestKind.Server => Server(request),
            RequestKind.Status => new(LocalProtocol.Version, request.Id, true, Snapshot: operations.Snapshot()),
            RequestKind.StartProbe => new(LocalProtocol.Version, request.Id, true, Snapshot: StartSteam(request)),
            RequestKind.InstallOrUpdate => new(LocalProtocol.Version, request.Id, true, Snapshot: StartSteam(request, installMode: SteamCmdInstallMode.InstallOrUpdate)),
            RequestKind.ValidateContent => new(LocalProtocol.Version, request.Id, true, Snapshot: StartSteam(request, installMode: SteamCmdInstallMode.Validate)),
            RequestKind.Recover => new(LocalProtocol.Version, request.Id, true, Snapshot: StartSteam(request, recover: true)),
            RequestKind.Cancel => new(LocalProtocol.Version, request.Id, true, Snapshot: CancelWork(request.OperationId)),
            RequestKind.SubmitInput => new(LocalProtocol.Version, request.Id, true, Snapshot: operations.Submit(request.OperationId, request.ChallengeId, request.Secret)),
            _ => throw new OperationRejected("HCSL-IPC-REQUEST", "Unknown request.")
        };
    }
    private OperationSnapshot StartSteam(LocalRequest request, bool recover = false, SteamCmdInstallMode? installMode = null)
    {
        if (servers?.Active == true) throw new ServerException("HCSL-SERVER-BUSY", "Stop the server and confirm cleanup before starting SteamCMD.");
        return operations.Start(RequiredOptions(request), recover: recover, installMode: installMode);
    }
    private LocalResponse Server(LocalRequest request)
    {
        if (servers == null) throw new ServerException("HCSL-SERVER-UNAVAILABLE", "Server lifecycle service is unavailable.");
        var command = ReadServerCommand(request) ?? throw new ServerException("HCSL-SERVER-OPTIONS", "Server command is required.");
        WorkspaceRequest Workspace()
        {
            var paths = request.Options?.Workspace ?? throw new ServerException("HCSL-OPTIONS", "Workspace is required.");
            return new(paths.SettingsRoot, paths.DataRoot, paths.LibraryRoot);
        }
        if (command.Action == ServerAction.Start && operations.Snapshot().Running) throw new ServerException("HCSL-TASK-BUSY", "SteamCMD task is active.");
        var snapshot = command.Action switch
        {
            ServerAction.Start => servers.Start(Workspace(), new(command.InstanceId, command.StartTimeoutSeconds, command.AutoDeploy, command.AllowLowMemory, command.MemoryAllocationMiB)),
            ServerAction.Status => servers.Snapshot(hint: command.InstanceId),
            ServerAction.Logs => servers.Snapshot(command.AfterSequence, command.RunId),
            ServerAction.Stop => servers.Stop(command.RunId),
            ServerAction.Deploy => servers.Deploy(Workspace(), command.InstanceId),
            ServerAction.RecoverDeployment => servers.RecoverDeployment(Workspace(), command.InstanceId),
            ServerAction.Recover => servers.Recover(Workspace(), command.InstanceId, command.RunId),
            _ => throw new ServerException("HCSL-SERVER-OPTIONS", "Unknown server action.")
        };
        return new(LocalProtocol.Version, request.Id, true, ServerSnapshotJson: JsonSerializer.Serialize(snapshot, InstancePayloadJsonContext.Default.ServerSnapshot));
    }
    private LocalResponse MapPool(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.MapPoolJson ?? "null", InstancePayloadJsonContext.Default.MapPoolCommand)
            ?? throw new InstanceException("HCSL-MAPPOOL-REQUEST", "Map pool command is required.");
        if (command.Action != MapPoolAction.Read &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-MAPPOOL-BUSY", "Stop server/SteamCMD and finish recovery before editing maps.");
        var result = new LocalPresetMapPoolStore().Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true, MapPoolResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.MapPoolResult));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-MAPPOOL-LIMIT", "Map pool response exceeds IPC frame limit.");
        return response;
    }
    /// <summary>Instance-level pool library; the write gate matches the other map editors.</summary>
    private LocalResponse MapPoolLibrary(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.MapPoolLibraryJson ?? "null", InstancePayloadJsonContext.Default.MapPoolLibraryCommand)
            ?? throw new InstanceException("HCSL-MAPPOOL-REQUEST", "Map pool library command is required.");
        if (command.Action != MapPoolLibraryAction.List &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-MAPPOOL-BUSY", "Stop server/SteamCMD and finish recovery before editing map pools.");
        var result = new LocalMapPoolLibraryStore().Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true,
            MapPoolLibraryResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.MapPoolLibraryResult));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-MAPPOOL-LIMIT", "Map pool library response exceeds the IPC frame limit.");
        return response;
    }
    /// <summary>
    /// Read-only map catalog for one instance: built-in maps and downloaded Workshop items from that runtime. It never
    /// executes anything, so it is safe while the server runs and while SteamCMD is busy.
    /// </summary>
    private async Task<LocalResponse> MapCatalogAsync(LocalRequest request, CancellationTokenSource deadline)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.MapCatalogJson ?? "null", InstancePayloadJsonContext.Default.MapCatalogCommand)
            ?? throw new InstanceException("HCSL-MAPCATALOG-REQUEST", "Map catalog request is required.");
        if (command.InstanceId == Guid.Empty) throw new InstanceException("HCSL-MAPCATALOG-REQUEST", "An instance id is required.");
        MapCatalogResult result;
        if (command.Remove is { } remove)
        {
            if (command.WorkshopId is not null || command.Register is not null)
                throw new InstanceException("HCSL-WORKSHOP-INPUT", "移除不能与识别或登记同时执行。");
            LocalWorkshopCatalog.Remove(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command.InstanceId, remove);
            result = new([], "workshop-removed");
        }
        else if (command.WorkshopId is { } id)
        {
            if (!ServerMapRules.TryValidateWorkshopId(id) || command.Register is not null)
                throw new InstanceException("HCSL-WORKSHOP-INPUT", "工坊 ID 无效。");
            // Leave time to return the Steam lookup's own 15-second timeout error over IPC.
            deadline.CancelAfter(TimeSpan.FromSeconds(20));
            result = new([], Workshop: await HCSL.Infrastructure.Steam.WorkshopLookup.ReadAsync(id, deadline.Token));
        }
        else
        {
            var scanned = MapCatalogScanner.ScanInstance(p.DataRoot, p.LibraryRoot, command.InstanceId);
            var registered = LocalWorkshopCatalog.Read(LocalInstanceStore.ResolveInstanceDirectory(Path.Combine(p.DataRoot, "instances"), command.InstanceId), command.Register);
            var titles = registered.ToDictionary(x => x.Id, x => x.Title, StringComparer.Ordinal);
            result = command.Register is not null ? new([], "workshop-registered") : scanned with
            {
                Entries = scanned.Entries.Select(x => x.WorkshopId is { } mapId && titles.TryGetValue(mapId, out var title)
                    ? x with { Name = title, InternalName = x.Incomplete ? null : x.InternalName ?? x.Name } : x).Concat(registered.Select(x =>
                    new MapCatalogEntry(x.Title, MapCatalogSource.Workshop, x.Id, Incomplete: true)))
                    .DistinctBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToArray()
            };
        }
        MapCatalogRules.Validate(result);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true, MapCatalogResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.MapCatalogResult));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-MAPCATALOG-LIMIT", "Map catalog response exceeds the IPC frame limit.");
        return response;
    }
    private LocalResponse PluginImportProbe(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.PluginImportProbeJson ?? "null", InstancePayloadJsonContext.Default.PluginImportProbeCommand)
            ?? throw new InstanceException("HCSL-PLUGIN-REQUEST", "Plugin import probe command is required.");
        var preview = new LocalPluginImporter().Probe(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        return new(LocalProtocol.Version, request.Id, true, PluginImportPreviewJson: JsonSerializer.Serialize(preview, InstancePayloadJsonContext.Default.PluginImportPreview));
    }
    private LocalResponse PluginImport(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.PluginImportJson ?? "null", InstancePayloadJsonContext.Default.PluginImportCommand)
            ?? throw new InstanceException("HCSL-PLUGIN-REQUEST", "Plugin import command is required.");
        if (command.Enable &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-PLUGIN-BUSY", "Stop the server/SteamCMD and complete recovery before enabling an imported package.");
        var result = new LocalPluginImporter().Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        return new(LocalProtocol.Version, request.Id, true, PluginImportResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.PluginImportResult));
    }
    private LocalResponse PluginCfg(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.PluginCfgJson ?? "null", InstancePayloadJsonContext.Default.PluginCfgCommand)
            ?? throw new InstanceException("HCSL-PLUGIN-REQUEST", "Plugin cfg command is required.");
        if (command.Action is PluginCfgAction.Apply or PluginCfgAction.CleanupApply &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-PLUGIN-BUSY", "Stop the server/SteamCMD and complete recovery before changing cfg files.");
        var sync = new HCSL.Infrastructure.Storage.LocalPluginCfgSync();
        var workspace = new WorkspaceRequest(p.SettingsRoot, p.DataRoot, p.LibraryRoot);
        var json = command.Action switch
        {
            PluginCfgAction.Apply => JsonSerializer.Serialize(sync.Apply(workspace, command), InstancePayloadJsonContext.Default.PluginCfgResult),
            PluginCfgAction.CleanupApply => JsonSerializer.Serialize(sync.CleanupApply(workspace, command), InstancePayloadJsonContext.Default.PluginCfgResult),
            _ => JsonSerializer.Serialize(command.Action == PluginCfgAction.Preview
                ? sync.Preview(workspace, command) : sync.CleanupPreview(workspace, command), InstancePayloadJsonContext.Default.PluginCfgPreview)
        };
        return new(LocalProtocol.Version, request.Id, true, PluginCfgResultJson: json);
    }
    private LocalResponse Plugin(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.PluginJson ?? "null", InstancePayloadJsonContext.Default.PluginCommand)
            ?? throw new InstanceException("HCSL-PLUGIN-REQUEST", "Plugin command is required.");
        if (command.Action != PluginAction.List &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-PLUGIN-BUSY", "Stop the server/SteamCMD and complete recovery before editing plugins.");
        var result = new LocalPluginStore().Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true, PluginResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.PluginResult));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-PLUGIN-LIMIT", "Plugin response exceeds the IPC limit.");
        return response;
    }
    private LocalResponse PresetCfg(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.PresetCfgJson ?? "null", InstancePayloadJsonContext.Default.PresetCfgCommand)
            ?? throw new InstanceException("HCSL-CFG-REQUEST", "CFG command is required.");
        if (command.Action is not (PresetCfgAction.List or PresetCfgAction.Read) &&
            (servers?.Active == true || servers?.Snapshot().State == ServerState.RecoveryRequired || operations.Snapshot().Running))
            throw new InstanceException("HCSL-CFG-BUSY", "Stop the server/SteamCMD and complete recovery before editing CFG.");
        var result = new LocalPresetCfgStore().Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true, PresetCfgResultJson: JsonSerializer.Serialize(result, InstancePayloadJsonContext.Default.PresetCfgResult));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-CFG-LIMIT", "CFG response exceeds the IPC limit.");
        return response;
    }
    private static LocalResponse Instances(LocalRequest request)
    {
        var p = request.Options?.Workspace ?? throw new InstanceException("HCSL-OPTIONS", "Workspace is required.");
        var command = JsonSerializer.Deserialize(request.InstanceCommandJson ?? "null", InstancePayloadJsonContext.Default.InstanceCommand)
            ?? throw new InstanceException("HCSL-INSTANCE-REQUEST", "Instance command is required.");
        var catalog = new InstanceService(new LocalInstanceStore()).Execute(new(p.SettingsRoot, p.DataRoot, p.LibraryRoot), command);
        var response = new LocalResponse(LocalProtocol.Version, request.Id, true, InstanceCatalogJson: JsonSerializer.Serialize(catalog, InstancePayloadJsonContext.Default.InstanceCatalog));
        if (JsonSerializer.SerializeToUtf8Bytes(response, InstancePayloadJsonContext.Default.LocalResponse).Length > LocalProtocol.MaxFrameBytes - 1024)
            throw new InstanceException("HCSL-INSTANCE-LIMIT", "Catalog exceeds the local IPC frame limit.");
        return response;
    }
    /// <summary>Write time of the running daemon assembly. A frontend compares it with the payload it would
    /// launch, so an old process left over from a previous build can be replaced instead of silently used.</summary>
    private static readonly string? build = BuildStamp();
    /// <summary>
    /// Identity of the running daemon: a hash of its managed assembly or native executable. A rebuild that changes nothing produces the
    /// same hash, so a file timestamp is no longer mistaken for new code.
    /// </summary>
    private static string? BuildStamp()
    {
        try
        {
            var path = DaemonBinary.Path;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            return "sha256:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) { return null; }
    }
    private LocalResponse Hello(LocalRequest request)
    {
        var paths = defaultWorkspace ?? new(LocalPaths.Defaults().SettingsRoot, LocalPaths.Defaults().DataRoot, LocalPaths.Defaults().LibraryRoot);
        return new(LocalProtocol.Version, request.Id, true,
            Defaults: paths, Snapshot: operations.Snapshot());
    }
    private static ProbeOptions RequiredOptions(LocalRequest request) => request.Options
        ?? throw new OperationRejected("HCSL-OPTIONS", "Probe options are required.");
}

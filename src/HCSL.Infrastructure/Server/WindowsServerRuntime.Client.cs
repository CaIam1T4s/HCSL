using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Storage;
using HCSL.Infrastructure.Platform;

namespace HCSL.Infrastructure.Server;

public sealed partial class WindowsServerRuntime
{
    private const string ClientReceiptName = ".hcsl-client-runtime.json";
    private readonly ConcurrentDictionary<Guid, ConsoleSession> clientSessions = new();

    internal sealed record WindowsClientDeploymentReceipt(int FormatVersion, Guid OperationId, string Status,
        Guid DataId, Guid LibraryId, Guid InstanceId, Guid PresetId, long InstanceRevision, long PresetRevision,
        string SourceExecutableSha256, DeploymentCopyMode CopyMode, DateTimeOffset CreatedAt,
        string? PluginSetHash = null, string? Framework = null, DeploymentMapping[]? PluginMappings = null);


    internal static void ClearOrphanedClientRunMarker(string markerPath, string executablePath, Func<string, bool>? processExists = null)
    {
        if (!File.Exists(markerPath)) return;
        LocalPaths.RejectLink(markerPath);
        var expectedExecutable = Path.GetFullPath(executablePath);
        if ((processExists ?? ClientProcessExists)(expectedExecutable))
            throw new ServerException("HCSL-SERVER-BUSY", "客户端运行目录仍有活动的 CS2 进程会话。");
        File.Delete(markerPath);
    }

    private static bool ClientProcessExists(string expectedExecutable)
    {
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(expectedExecutable)))
        {
            using (process)
            {
                try
                {
                    if (!process.HasExited && process.MainModule?.FileName is { } path &&
                        string.Equals(Path.GetFullPath(path), expectedExecutable, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception error)
                {
                    throw new ServerException("HCSL-SERVER-BUSY", "无法确认遗留 client 会话是否仍运行：" + error.NativeErrorCode);
                }
            }
        }
        return false;
    }

    private async Task<PlayerRoster> QueryClientPlayersAsync(ConsoleSession session, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, session.Stop);
        deadline.CancelAfter(PlayerRosterQueryPolicy.OverallTimeout);
        var rosterHeld = false;
        var phase = "等待 RCON";
        try
        {
            await session.Roster.WaitAsync(deadline.Token);
            rosterHeld = true;
            phase = "设置 RCON 密码";
            await session.Admission.WaitAsync(deadline.Token);
            try
            {
                if (session.ClientRconPassword is null)
                {
                    var password = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
                    await session.Process.StandardInput.WriteLineAsync($"\u001frcon:{password}".AsMemory(), deadline.Token);
                    await session.Process.StandardInput.FlushAsync(deadline.Token);
                    session.ClientRconPassword = password;
                    await Task.Delay(350, deadline.Token);
                }
            }
            finally { session.Admission.Release(); }
            phase = "连接 RCON";
            await using var rcon = await ConnectClientRconAsync(session, deadline.Token);
            phase = "执行 status";
            await SendRconStatusMarkerAsync(session, "begin", deadline.Token);
            string text;
            try { text = await rcon.ExecuteAsync("status", PlayerRosterQueryPolicy.ExecuteTimeout, deadline.Token); }
            finally { await SendRconStatusMarkerAsync(session, "end", CancellationToken.None); }
            var lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n');
            if (!PlayerRosterRules.TryParsePlayers(lines, out var parsed))
                throw new ServerException(PlayerRosterErrorCodes.Parse, "未收到完整的客户端玩家表。");
            var players = parsed
                .Select(player => player.IsBot ? player : player with { SteamId64 = session.Identities.Resolve(player.Address, player.UserId) })
                .ToArray();
            return new(DateTimeOffset.UtcNow, players);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ServerException(PlayerRosterErrorCodes.Timeout,
                session.Stop.IsCancellationRequested ? "客户端服务器正在停止，玩家查询已取消。"
                : session.Process.HasExited ? "CS2 客户端进程已退出，玩家查询无法完成。"
                : $"客户端玩家 {phase} 超时。请确认 RCON 可用后重试。");
        }
        catch (Exception error) when (error is IOException or System.Net.Sockets.SocketException)
        {
            throw new ServerException(PlayerRosterErrorCodes.Transport, "无法通过本机 RCON 查询客户端玩家。");
        }
        finally { if (rosterHeld) session.Roster.Release(); }
    }

    private static async Task SendRconStatusMarkerAsync(ConsoleSession session, string marker, CancellationToken ct)
    {
        await session.Admission.WaitAsync(ct);
        try
        {
            if (!session.Process.HasExited)
            {
                await session.Process.StandardInput.WriteLineAsync($"\u001frcon-status:{marker}".AsMemory(), ct);
                await session.Process.StandardInput.FlushAsync(ct);
            }
        }
        finally { session.Admission.Release(); }
    }

    private static async Task<RconClient> ConnectClientRconAsync(ConsoleSession session, CancellationToken ct)
    {
        // CS2 opens RCON asynchronously after accepting rcon_password; wait for the actual listener.
        ServerException? last = null;
        var deadline = Stopwatch.GetTimestamp() + PlayerRosterQueryPolicy.OverallTimeout.Ticks * Stopwatch.Frequency / TimeSpan.TicksPerSecond;
        while (Stopwatch.GetTimestamp() < deadline)
        {
            if (session.Process.HasExited)
                throw new ServerException(PlayerRosterErrorCodes.State, "CS2 客户端进程已退出，无法查询玩家。");
            var hosts = ClientRconHosts(session.ClientPort,
                System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners());
            foreach (var host in hosts)
            {
                try
                {
                    return await RconClient.ConnectAsync(host, session.ClientPort,
                        session.ClientRconPassword!, PlayerRosterQueryPolicy.ConnectTimeout, ct);
                }
                catch (ServerException error) when (error.Code is PlayerRosterErrorCodes.Transport or PlayerRosterErrorCodes.Timeout)
                {
                    last = error;
                }
            }
            await Task.Delay(250, ct);
        }
        if (IsTcpPortListening(session.ClientPort))
            throw new ServerException(PlayerRosterErrorCodes.PortInUse, $"TCP {session.ClientPort} 已有监听。");
        throw last ?? new ServerException(PlayerRosterErrorCodes.Timeout, "客户端 RCON 未就绪。");
    }

    internal static string[] ClientRconHosts(int port, IEnumerable<IPEndPoint> listeners)
    {
        var hosts = new List<IPAddress>();
        foreach (var endpoint in listeners.Where(endpoint => endpoint.Port == port))
        {
            var address = endpoint.Address.Equals(IPAddress.Any) ? IPAddress.Loopback
                : endpoint.Address.Equals(IPAddress.IPv6Any) ? IPAddress.IPv6Loopback
                : endpoint.Address;
            if (!hosts.Contains(address)) hosts.Add(address);
        }
        if (!hosts.Contains(IPAddress.Loopback)) hosts.Add(IPAddress.Loopback);
        return hosts.Select(address => address.ToString()).ToArray();
    }

    private static bool IsTcpPortListening(int port) =>
        System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Any(endpoint => endpoint.Port == port);

    private static InstanceEntry ReadClient(IWorkspaceLease lease, Guid id) =>
        LocalInstanceStore.Load(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, id), id);

    internal static PresetDefinition ClientPreset(IWorkspaceLease lease, InstanceEntry entry)
    {
        var definition = entry.Definition!;
        var preset = entry.Presets.Single(p => p.Id == definition.SelectedPresetId);
        var path = LocalInstanceStore.ResolvePresetDirectory(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), preset.Id);
        var pool = LocalPresetMapPoolStore.ReadForDeployment(Path.Combine(path, "maps.json")).Maps;
        if (entry.HasPassword)
            throw ClientConfigError("入服密码：客户端实例不支持入服密码，请清除密码后重试。");
        if (preset.MapKind != ServerMapKind.Standard)
            throw ClientConfigError("启动地图：客户端实例不支持 Workshop 启动地图，请选择普通地图。");
        if (!ServerMapRules.TryValidateStandard(preset.Map))
            throw ClientConfigError("启动地图：普通地图名称无效，请重新选择启动地图。");
        if (preset.GameType != 0 || preset.GameMode != 1)
            throw ClientConfigError("游戏模式：客户端实例仅支持默认竞技模式，请在当前预设中切换为竞技模式。");
        if (pool.Length > 1)
            throw ClientConfigError($"地图池：当前有 {pool.Length} 张地图，不支持轮换。请清空地图池或只保留启动地图 {preset.Map}。");
        if (pool is [var map] && (map.Kind != ServerMapKind.Standard ||
            !string.Equals(map.Value, preset.Map, StringComparison.OrdinalIgnoreCase)))
            throw ClientConfigError($"地图池：唯一的条目不是当前普通启动地图 {preset.Map}。请清空地图池或改为该地图。");
        RuntimeDeploymentService.ClientPluginSelection(path, lease.Layout.LibraryRoot);
        return preset;
    }

    private static DeploymentException ClientConfigError(string message) => new("HCSL-DEPLOY-CLIENT-CONFIG", message);

    internal static DeploymentReceipt DeployClient(IWorkspaceLease lease, InstanceEntry entry, CancellationToken ct,
        IProgress<DeploymentEvent>? progress = null) =>
        ToDeploymentReceipt(DeployClientReceipt(lease, entry, ct, progress));

    private static WindowsClientDeploymentReceipt DeployClientReceipt(IWorkspaceLease lease, InstanceEntry entry,
        CancellationToken ct, IProgress<DeploymentEvent>? progress = null)
    {
        var definition = entry.Definition!;
        var preset = ClientPreset(lease, entry);
        var target = LocalInstanceStore.ResolveRuntimeDirectory(lease.Layout.InstancesRoot, lease.Layout.RuntimeRoot, entry.Id);
        var existing = ReadClientDeployment(lease, entry.Id, target);
        var operationId = Guid.NewGuid();
        var sourceHash = ClientExecutableHash(definition.ClientExecutable!);
        var presetDirectory = LocalInstanceStore.ResolvePresetDirectory(
            LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), preset.Id);
        var selection = RuntimeDeploymentService.ClientPluginSelection(presetDirectory, lease.Layout.LibraryRoot);
        var receipt = new WindowsClientDeploymentReceipt(2, operationId, "DeployedClient", lease.Identity.DataId,
            lease.Identity.LibraryId, entry.Id, preset.Id, definition.Revision, preset.Revision, sourceHash,
            DeploymentCopyMode.SharedVpk, DateTimeOffset.UtcNow, selection.Hash, selection.Framework);
        var parent = Directory.GetParent(target) ?? throw new IOException("不能在卷根目录部署客户端实例。");
        CleanupClientTransactions(parent.FullName, target, entry.Id);
        var staged = existing is null ? target : Path.Combine(parent.FullName, ".client-replacement-" + entry.Id.ToString("N") + "-" + operationId.ToString("N"));
        try
        {
            var previousFramework = existing?.Framework;
            var previousMappings = existing?.PluginMappings ?? [];
            if (existing is not null)
            {
                var previousPreset = LocalInstanceStore.ResolvePresetDirectory(
                    LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), existing.PresetId);
                RuntimeDeploymentService.PreserveClientPluginData(target, previousPreset, lease.Layout.LibraryRoot, previousFramework, previousMappings);
            }
            using var plugins = PrepareClientStage();
            RuntimeDeploymentService.ClientPluginDeployment PrepareClientStage()
            {
                RuntimeDeploymentService.ClientPluginDeployment? deployment = null;
                try
                {
                    WindowsClientRuntimeStage.Prepare(definition.ClientExecutable!, staged, (stage, _) =>
                    {
                        deployment = new(stage, existing?.PresetId == preset.Id ? target : "", presetDirectory,
                            lease.Layout.LibraryRoot, LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id),
                            existing?.PresetId == preset.Id ? existing.Framework : null);
                        receipt = receipt with { PluginSetHash = deployment.Hash, Framework = deployment.Framework, PluginMappings = deployment.Mappings };
                        var presetCfg = Path.Combine(presetDirectory, "cfg");
                        WindowsClientCfg.Seed(definition.ClientExecutable!, presetCfg);
                        WindowsClientCfg.Publish(presetCfg, stage);
                        RuntimeDeploymentService.ValidateClientPluginMappings(stage, presetDirectory,
                            LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), deployment.Framework, deployment.Mappings);
                        File.WriteAllText(Path.Combine(stage, ClientReceiptName), JsonSerializer.Serialize(receipt, DeploymentJsonContext.Default.WindowsClientDeploymentReceipt));
                    }, ct, (completed, total) => progress?.Report(new("ClientRuntimeFiles", completed, total)));
                    return deployment!;
                }
                catch { deployment?.Dispose(); throw; }
            }
            if (existing is not null)
            {
                var previous = Path.Combine(parent.FullName, ".client-previous-" + entry.Id.ToString("N") + "-" + operationId.ToString("N"));
                Directory.Move(target, previous);
                try { Directory.Move(staged, target); }
                catch { Directory.Move(previous, target); throw; }
                TryDeleteOwnedTree(previous);
            }
            plugins.Commit();
            return receipt;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        { throw new DeploymentException("HCSL-DEPLOY-CLIENT-STAGE", error.Message); }
    }

    private static void CleanupClientTransactions(string parent, string target, Guid instanceId)
    {
        var replacementPrefix = ".client-replacement-" + instanceId.ToString("N") + "-";
        var previousPrefix = ".client-previous-" + instanceId.ToString("N") + "-";
        foreach (var directory in Directory.EnumerateDirectories(parent, ".client-*-*"))
        {
            if (string.Equals(Path.GetFullPath(directory), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) continue;
            var name = Path.GetFileName(directory);
            if (!name.StartsWith(replacementPrefix, StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith(previousPrefix, StringComparison.OrdinalIgnoreCase)) continue;
            LocalPaths.RejectLink(directory);
            TryDeleteOwnedTree(directory);
        }
    }

    private static void TryDeleteOwnedTree(string path)
    {
        try { WindowsSharedVpkFiles.DeleteOwnedTree(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    internal static WindowsClientDeploymentReceipt? ReadClientDeployment(IWorkspaceLease lease, Guid instanceId, string target)
    {
        var marker = Path.Combine(target, ClientReceiptName);
        LocalPaths.RejectLink(target);
        LocalPaths.RejectLink(marker);
        if (!Path.Exists(target)) return null;
        if (!File.Exists(marker))
            throw new ServerException("HCSL-SERVER-DEPLOY", "运行目录已存在，但没有客户端部署回执；不会覆盖该目录。");
        var receipt = JsonSerializer.Deserialize<WindowsClientDeploymentReceipt>(File.ReadAllText(marker),
            DeploymentJsonContext.Default.WindowsClientDeploymentReceipt)
            ?? throw new ServerException("HCSL-SERVER-DEPLOY", "客户端部署回执为空；不会覆盖该目录。");
        if (receipt.FormatVersion != 2 || receipt.OperationId == Guid.Empty || receipt.Status != "DeployedClient" ||
            receipt.DataId != lease.Identity.DataId || receipt.LibraryId != lease.Identity.LibraryId || receipt.InstanceId != instanceId)
            throw new ServerException("HCSL-SERVER-DEPLOY", "客户端部署回执归属不匹配；不会覆盖该目录。");
        if (receipt.PluginMappings is not null)
        {
            var instance = LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, instanceId);
            var preset = LocalInstanceStore.ResolvePresetDirectory(instance, receipt.PresetId);
            RuntimeDeploymentService.ValidateClientPluginMappings(target, preset, instance, receipt.Framework, receipt.PluginMappings);
        }
        return receipt;
    }

    private static DeploymentReceipt ToDeploymentReceipt(WindowsClientDeploymentReceipt receipt) =>
        new(2, receipt.OperationId, receipt.Status, receipt.DataId, receipt.LibraryId, receipt.InstanceId,
            receipt.PresetId, receipt.InstanceRevision, receipt.PresetRevision, "", receipt.CopyMode, receipt.CreatedAt,
            receipt.PluginMappings ?? [], PluginSetHash: receipt.PluginSetHash, Framework: receipt.Framework,
            FrameworkReadiness: FrameworkRules.ReadinessProfileFor(receipt.Framework));

    private static string ClientExecutableHash(string path)
    {
        for (var part = new FileInfo(path).Directory; part is not null; part = part.Parent) LocalPaths.RejectLink(part.FullName);
        LocalPaths.RejectLink(path);
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }

    private async Task<ServerOutcome> RunClientAsync(IWorkspaceLease lease, InstanceEntry entry, Guid runId,
        ServerStartOptions options, IProgress<ServerRuntimeEvent> events, CancellationToken stop)
    {
        var definition = entry.Definition!;
        var preset = ClientPreset(lease, entry);
        var target = LocalInstanceStore.ResolveRuntimeDirectory(lease.Layout.InstancesRoot, lease.Layout.RuntimeRoot, entry.Id);
        var receipt = ReadClientDeployment(lease, entry.Id, target);
        var exe = Path.Combine(target, "game", "bin", "win64", "cs2.exe");
        // Port and supported preset settings are launch arguments, not inputs to the runtime copy.
        var sourceHash = ClientExecutableHash(definition.ClientExecutable!);
        var presetDirectory = LocalInstanceStore.ResolvePresetDirectory(
            LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), preset.Id);
        var selection = RuntimeDeploymentService.ClientPluginSelection(presetDirectory, lease.Layout.LibraryRoot);
        var mapTracker = new ServerMapTracker(FrameworkRules.ReadinessProfileFor(selection.Framework));
        var stale = receipt is not null && (receipt.PresetId != preset.Id || receipt.PluginSetHash != selection.Hash ||
            receipt.PluginMappings is null || !File.Exists(exe) ||
            !string.Equals(sourceHash, ClientExecutableHash(exe), StringComparison.Ordinal) ||
            !string.Equals(receipt.SourceExecutableSha256, sourceHash, StringComparison.Ordinal));
        if (receipt is null || stale)
        {
            if (!options.AutoDeploy)
                throw new ServerException("HCSL-SERVER-DEPLOY", stale ? "客户端来源、预设或插件已变化，请重新部署实例。" : "请先部署客户端实例。");
            events.Report(new(ServerState.Preparing, "HCSL-SERVER-DEPLOYING"));
            DeployClientReceipt(lease, entry, stop, DeploymentProgress(events));
        }
        var presetCfg = Path.Combine(LocalInstanceStore.ResolvePresetDirectory(
            LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), preset.Id), "cfg");
        WindowsClientCfg.Seed(definition.ClientExecutable!, presetCfg);
        WindowsClientCfg.Publish(presetCfg, target);
        var runMarker = Path.Combine(target, ".hcsl-client-running.json");
        LocalPaths.RejectLink(runMarker);
        var logs = Path.Combine(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), "logs");
        LocalPaths.RejectLink(logs);
        Directory.CreateDirectory(logs);
        var log = Path.Combine(logs, "client-" + runId.ToString("N") + ".log");
        for (var part = new FileInfo(exe).Directory; part is not null && part.FullName != target; part = part.Parent)
            LocalPaths.RejectLink(part.FullName);
        LocalPaths.RejectLink(exe);
        LocalPaths.RejectLink(log);

        var host = Environment.ProcessPath ?? throw new ServerException("HCSL-SERVER-START", "无法定位守护进程。");
        var start = new ProcessStartInfo(host) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Assembly.GetEntryAssembly()!.Location);
        foreach (var arg in new[] { "--client-console", exe, definition.GamePort.ToString(), preset.Map, log }) start.ArgumentList.Add(arg);
        var identity = new ServerPresetIdentity(preset.Id, preset.Revision, preset.Name, preset.Map);
        stop.ThrowIfCancellationRequested();
        events.Report(new(ServerState.Starting, "HCSL-SERVER-STARTING", Preset: identity));
        using var job = WindowsServerJob.Create(options.MemoryAllocationMiB);
        using var helper = Process.Start(start) ?? throw new ServerException("HCSL-SERVER-START", "无法启动独立控制台进程。");
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new ConsoleSession(helper, stop)
        {
            ClientPort = definition.GamePort
        };
        var runMarkerCreated = false;
        Task exited = Task.CompletedTask;
        try
        {
            ClearOrphanedClientRunMarker(runMarker, exe);
            File.WriteAllText(runMarker, runId.ToString("D"));
            runMarkerCreated = true;
            WindowsServerJob.Attach(job, helper);
            await helper.StandardInput.WriteLineAsync("start");
            await helper.StandardInput.FlushAsync();
            // Do not let a synchronous Windows pipe read delay the startup/stop deadlines.
            var output = Task.Run(ReadOutputAsync);
            exited = helper.WaitForExitAsync();
            var stopping = Task.Delay(Timeout.Infinite, stop);
            _ = SampleClientMemoryAsync();
            var startup = await Task.WhenAny(ready.Task, exited, stopping, Task.Delay(TimeSpan.FromSeconds(options.StartTimeoutSeconds)));
            var timedOut = startup != ready.Task && startup != exited && !stop.IsCancellationRequested;
            if (startup == ready.Task)
            {
                clientSessions.TryAdd(runId, session);
                if (!stop.IsCancellationRequested && !helper.HasExited)
                    events.Report(new(ServerState.Running, "HCSL-SERVER-RUNNING", Map: preset.Map, Preset: identity,
                        MapProgress: new(ServerMapPhase.Ready)));
                await Task.WhenAny(exited, stopping);
            }
            if (!helper.HasExited)
            {
                await session.Admission.WaitAsync();
                try { await helper.StandardInput.WriteLineAsync("quit"); await helper.StandardInput.FlushAsync(); }
                catch (IOException) when (helper.HasExited) { }
                finally { session.Admission.Release(); }
                if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(15))) != exited)
                {
                    job.Dispose();
                    if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(5))) != exited)
                        return new("HCSL-SERVER-CLEANUP", null, ready.Task.IsCompletedSuccessfully, false);
                    return new(timedOut ? "HCSL-SERVER-START-TIMEOUT" : "HCSL-SERVER-STOPPED-FORCED", helper.ExitCode, ready.Task.IsCompletedSuccessfully, true);
                }
            }
            await output;
            return new(timedOut ? "HCSL-SERVER-START-TIMEOUT" : helper.ExitCode != 0 ? "HCSL-SERVER-CLIENT-FAILED" :
                stop.IsCancellationRequested ? "HCSL-SERVER-STOPPED" : "HCSL-SERVER-EXITED", helper.ExitCode, ready.Task.IsCompletedSuccessfully, true);
        }
        finally
        {
            clientSessions.TryRemove(runId, out _);
            if (IsAlive(helper))
            {
                job.Dispose();
                try { if (!helper.WaitForExit(1000)) helper.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) when (helper.HasExited) { }
            }
            if (runMarkerCreated && !IsAlive(helper) && File.Exists(runMarker) &&
                string.Equals(File.ReadAllText(runMarker), runId.ToString("D"), StringComparison.Ordinal))
                File.Delete(runMarker);
        }

        async Task SampleClientMemoryAsync()
        {
            var warning = false;
            HCSL.Application.Diagnostics.DiagnosticsLog.Write("server-memory", $"client sampling started helper={helper.Id}");
            while (!exited.IsCompleted && !stop.IsCancellationRequested)
            {
                var jobMemoryBytes = WindowsServerJob.MemoryUsageBytes(job);
                var processMemoryBytes = TryProcessMemoryBytes(helper);
                var memoryBytes = jobMemoryBytes ?? processMemoryBytes;
                if (memoryBytes is { } usedBytes)
                    events.Report(new(ServerState.Starting, "HCSL-SERVER-MEMORY",
                        MemoryUsedMiB: (long)Math.Ceiling(usedBytes / (double)ServerMemoryPolicy.MiB)));
                else if (!warning)
                {
                    warning = true;
                    HCSL.Application.Diagnostics.DiagnosticsLog.Write("server-memory",
                        $"client sample unavailable pid={helper.Id} exited={helper.HasExited} job={jobMemoryBytes?.ToString() ?? "null"} process={processMemoryBytes?.ToString() ?? "null"}");
                }
                try { await Task.Delay(TimeSpan.FromSeconds(1), stop); }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            }
        }

        async Task ReadOutputAsync()
        {
            var loadingReported = false;
            var reportedReadyMap = ready.Task.IsCompleted ? preset.Map : null;
            var networkReadiness = new ServerNetworkReadiness();
            while (await helper.StandardOutput.ReadLineAsync() is { } line)
            {
                if (line == "HCSL_CLIENT_READY")
                {
                    ready.TrySetResult();
                    continue;
                }
                // The GUI already adds its own receipt timestamp. Remove the native prefix only from the streamed copy.
                line = System.Text.RegularExpressions.Regex.Replace(line, @"^\d{2}/\d{2} \d{2}:\d{2}:\d{2} ", "");
                const string steamPrefix = "[SteamNetSockets] ";
                networkReadiness = networkReadiness.Observe(line.StartsWith(steamPrefix, StringComparison.Ordinal)
                    ? line[steamPrefix.Length..] : line);
                var mapLoading = mapTracker.Observe(line);
                if (mapLoading && (ready.Task.IsCompleted || !loadingReported))
                {
                    loadingReported = true;
                    events.Report(new(ServerState.LoadingMap, "HCSL-SERVER-MAP-LOADING", Preset: identity,
                        MapProgress: mapTracker.Progress));
                }
                if (ready.Task.IsCompleted && mapTracker.Complete && mapTracker.Map is { } loadedMap && loadedMap != reportedReadyMap)
                {
                    reportedReadyMap = loadedMap;
                    events.Report(new(ServerState.Running, "HCSL-SERVER-RUNNING", Map: loadedMap, Preset: identity,
                        MapProgress: mapTracker.Progress));
                }
                if (PlayerRosterRules.TrySteamNet(line, out var steamId, out var address))
                    session.Identities.BindAddress(address, steamId);
                else if (PlayerRosterRules.TryValidated(line, out var validatedId, out var userId))
                    session.Identities.BindUser(userId, validatedId);
                var display = System.Text.RegularExpressions.Regex.IsMatch(line, @"(?i)password|token|steamaccount|gslt|secret")
                    ? "[redacted sensitive configuration]" : line;
                events.Report(new(ServerState.Starting, "HCSL-SERVER-CLIENT-CONSOLE", display,
                    NetworkReadiness: networkReadiness, Preset: identity));
            }
        }
    }

    private static async Task<ServerConsoleReceipt> SendClientCommandAsync(ConsoleSession session, ServerConsoleCommand command, string query, CancellationToken ct)
    {
        if (!await session.Admission.WaitAsync(0, ct))
            return new(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-BUSY");
        try { return await WriteAsync(session, command, query, true, ct); }
        finally { session.Admission.Release(); }
    }
}

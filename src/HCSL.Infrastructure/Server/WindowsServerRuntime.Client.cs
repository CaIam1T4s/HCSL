#if DEBUG
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Infrastructure.Deployment;
using HCSL.Infrastructure.Storage;

namespace HCSL.Infrastructure.Server;

public sealed partial class WindowsServerRuntime
{
    private const string ClientReceiptName = ".hcsl-client-runtime.json";
    private readonly ConcurrentDictionary<Guid, ConsoleSession> clientSessions = new();

    private static InstanceEntry ReadClient(IWorkspaceLease lease, Guid id) =>
        LocalInstanceStore.Load(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, id), id);

    internal static PresetDefinition ClientPreset(IWorkspaceLease lease, InstanceEntry entry)
    {
        var definition = entry.Definition!;
        var preset = entry.Presets.Single(p => p.Id == definition.SelectedPresetId);
        var path = LocalInstanceStore.ResolvePresetDirectory(LocalInstanceStore.ResolveInstanceDirectory(lease.Layout.InstancesRoot, entry.Id), preset.Id);
        var pool = LocalPresetMapPoolStore.ReadForDeployment(Path.Combine(path, "maps.json")).Maps;
        var singleStartupMap = pool is [{ Kind: ServerMapKind.Standard } map] &&
            string.Equals(map.Value, preset.Map, StringComparison.OrdinalIgnoreCase);
        if (InstanceRules.Resolve(definition.Network).Mode != NetworkAccessMode.Loopback || entry.HasPassword ||
            preset.MapKind != ServerMapKind.Standard || !ServerMapRules.TryValidateStandard(preset.Map) ||
            preset.GameType != 0 || preset.GameMode != 1 ||
            RuntimeDeploymentService.HasClientPluginSelection(path, lease.Layout.LibraryRoot) ||
            (pool.Length != 0 && !singleStartupMap))
            throw new DeploymentException("HCSL-DEPLOY-CLIENT-CONFIG", "客户端实例仅支持回环、无密码、默认竞技模式、无插件；图池可留空或只包含当前普通启动地图，不支持轮换。");
        return preset;
    }

    private static DeploymentReceipt DeployClient(IWorkspaceLease lease, InstanceEntry entry, CancellationToken ct)
    {
        var definition = entry.Definition!;
        var preset = ClientPreset(lease, entry);
        var target = LocalInstanceStore.ResolveRuntimeDirectory(lease.Layout.InstancesRoot, lease.Layout.RuntimeRoot, entry.Id);
        var receipt = new DeploymentReceipt(2, Guid.NewGuid(), "DeployedClient", lease.Identity.DataId, lease.Identity.LibraryId,
            entry.Id, preset.Id, definition.Revision, preset.Revision, "", DeploymentCopyMode.SharedVpk, DateTimeOffset.UtcNow, []);
        try
        {
            WindowsClientRuntimeStage.Prepare(definition.ClientExecutable!, target, (stage, _) =>
                File.WriteAllText(Path.Combine(stage, ClientReceiptName), JsonSerializer.Serialize(receipt, DeploymentJsonContext.Default.DeploymentReceipt)), ct);
            return receipt;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        { throw new DeploymentException("HCSL-DEPLOY-CLIENT-STAGE", error.Message); }
    }

    private async Task<ServerOutcome> RunClientAsync(IWorkspaceLease lease, InstanceEntry entry, Guid runId,
        ServerStartOptions options, IProgress<ServerRuntimeEvent> events, CancellationToken stop)
    {
        var definition = entry.Definition!;
        var preset = ClientPreset(lease, entry);
        var target = LocalInstanceStore.ResolveRuntimeDirectory(lease.Layout.InstancesRoot, lease.Layout.RuntimeRoot, entry.Id);
        var marker = Path.Combine(target, ClientReceiptName);
        LocalPaths.RejectLink(target);
        LocalPaths.RejectLink(marker);
        if (!File.Exists(marker) && options.AutoDeploy) DeployClient(lease, entry, stop);
        if (!File.Exists(marker)) throw new ServerException("HCSL-SERVER-DEPLOY", "请先部署客户端实例。");
        var receipt = DeploymentFiles.Read<DeploymentReceipt>(marker);
        if (receipt.Status != "DeployedClient" || receipt.DataId != lease.Identity.DataId || receipt.LibraryId != lease.Identity.LibraryId ||
            receipt.InstanceId != entry.Id || receipt.InstanceRevision != definition.Revision || receipt.PresetId != preset.Id || receipt.PresetRevision != preset.Revision)
            throw new ServerException("HCSL-SERVER-DEPLOY", "客户端部署与当前实例或预设不匹配，请重新准备实例。");
        var exe = Path.Combine(target, "game", "bin", "win64", "cs2.exe");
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
        using var job = WindowsServerJob.Create();
        using var helper = Process.Start(start) ?? throw new ServerException("HCSL-SERVER-START", "无法启动独立控制台进程。");
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new ConsoleSession(helper, stop);
        try
        {
            WindowsServerJob.Attach(job, helper);
            await helper.StandardInput.WriteLineAsync("start");
            await helper.StandardInput.FlushAsync();
            // Do not let a synchronous Windows pipe read delay the startup/stop deadlines.
            var output = Task.Run(ReadOutputAsync);
            var exited = helper.WaitForExitAsync();
            var stopping = Task.Delay(Timeout.Infinite, stop);
            var startup = await Task.WhenAny(ready.Task, exited, stopping, Task.Delay(TimeSpan.FromSeconds(options.StartTimeoutSeconds)));
            var timedOut = startup != ready.Task && startup != exited && !stop.IsCancellationRequested;
            if (startup == ready.Task)
            {
                clientSessions.TryAdd(runId, session);
                if (!stop.IsCancellationRequested && !helper.HasExited)
                    events.Report(new(ServerState.Running, "HCSL-SERVER-RUNNING", Map: preset.Map, Preset: identity));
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
        }

        async Task ReadOutputAsync()
        {
            while (await helper.StandardOutput.ReadLineAsync() is { } line)
            {
                events.Report(new(ServerState.Starting, "HCSL-SERVER-CLIENT-CONSOLE", line, Preset: identity));
                if (line.StartsWith(preset.Map + " 已就绪 · ", StringComparison.Ordinal)) ready.TrySetResult();
            }
        }
    }

    private static async Task<ServerConsoleReceipt> SendClientCommandAsync(ConsoleSession session, ServerConsoleCommand command, string query, CancellationToken ct)
    {
        if (!query.Equals("status", StringComparison.Ordinal) && !query.Equals("quit", StringComparison.Ordinal))
            return new(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-CLIENT-COMMAND");
        if (!await session.Admission.WaitAsync(0, ct))
            return new(command.RunId, command.CommandId, ConsoleDelivery.Rejected, "HCSL-CONSOLE-BUSY");
        try { return await WriteAsync(session, command, query, true, ct); }
        finally { session.Admission.Release(); }
    }
}
#endif

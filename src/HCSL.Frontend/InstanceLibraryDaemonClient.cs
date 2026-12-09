using HCSL.Contracts;

namespace HCSL.Frontend;

/// <summary>Routes host instance operations without changing the daemon's default workspace or downloads.</summary>
public sealed class InstanceLibraryDaemonClient(IDaemonClient inner) : IDaemonClient
{
    public WorkspacePaths? Workspace { get; set; }
    /// <summary>Workspace captured by the active server session; library browsing may move independently.</summary>
    public WorkspacePaths? RunWorkspace { get; set; }

    public Task<LocalResponse> SendAsync(LocalRequest request, CancellationToken ct = default) =>
        SendCoreAsync(request, null, ct);

    public Task<LocalResponse> SendAsync(LocalRequest request, TimeSpan timeout, CancellationToken ct = default) =>
        SendCoreAsync(request, timeout, ct);

    private async Task<LocalResponse> SendCoreAsync(LocalRequest request, TimeSpan? timeout, CancellationToken ct)
    {
        var workspace = request.Kind == RequestKind.Server ? RunWorkspace ?? Workspace : Workspace;
        if (workspace is not null && request.Kind is RequestKind.Instances or RequestKind.Server or
            RequestKind.MapPool or RequestKind.MapPoolLibrary or RequestKind.MapCatalog or RequestKind.Admin or RequestKind.PresetCfg or RequestKind.PluginCfg or RequestKind.Plugin or RequestKind.PluginImport or RequestKind.PluginImportProbe)
            request = request with { Options = request.Options is { } options ? options with { Workspace = workspace } : new(workspace) };
        var response = timeout is { } limit ? await inner.SendAsync(request, limit, ct) : await inner.SendAsync(request, ct);
        return workspace is not null && request.Kind == RequestKind.Hello && response.Success
            ? response with { Defaults = workspace } : response;
    }
}

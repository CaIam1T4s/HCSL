using HCSL.Contracts;
using HCSL.Core;
using HCSL.Frontend;

namespace HCSL.ServerTests;

internal static class InstanceLibraryRoutingTests
{
    internal static async Task RunAsync()
    {
        var inner = new CaptureDaemon();
        var client = new InstanceLibraryDaemonClient(inner)
        {
            Workspace = new("settings-b", "data-b", "library-b"),
            RunWorkspace = new("settings-a", "data-a", "library-a")
        };
        await client.SendAsync(Request(RequestKind.Server, new ServerCommand(ServerAction.Stop)));
        Check(inner.Last?.Options?.Workspace?.DataRoot == "data-a", "server stop must use the captured run workspace after browsing another library");
        await client.SendAsync(Request(RequestKind.Server, new ServerCommand(ServerAction.Status)));
        Check(inner.Last?.Options?.Workspace?.DataRoot == "data-a", "server status must stay bound to the run workspace");
        await client.SendAsync(Request(RequestKind.Instances));
        Check(inner.Last?.Options?.Workspace?.DataRoot == "data-b", "instance browsing must use the selected library");
        client.RunWorkspace = null;
        await client.SendAsync(Request(RequestKind.Server, new ServerCommand(ServerAction.Start)));
        Check(inner.Last?.Options?.Workspace?.DataRoot == "data-b", "a new server run must use the currently selected library");
        Console.WriteLine("PASS instance-library.browsing-does-not-retarget-live-server");
    }

    private static LocalRequest Request(RequestKind kind, ServerCommand? command = null) => new(
        LocalProtocol.Version, Guid.NewGuid(), kind, ServerCommandJson: command is null ? null :
            System.Text.Json.JsonSerializer.Serialize(command, new System.Text.Json.JsonSerializerOptions
            { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));
    private static void Check(bool value, string error) { if (!value) throw new Exception(error); }

    private sealed class CaptureDaemon : IDaemonClient
    {
        public LocalRequest? Last { get; private set; }
        public Task<LocalResponse> SendAsync(LocalRequest request, CancellationToken ct = default)
        { Last = request; return Task.FromResult(new LocalResponse(LocalProtocol.Version, request.Id, true)); }
    }
}

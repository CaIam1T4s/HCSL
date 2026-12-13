using System.Net;
using HCSL.Infrastructure.Steam;

namespace HCSL.ServerTests;

internal static class SteamPersonaTests
{
    internal static async Task RunAsync()
    {
        const string id = "76561198000000000";
        using var handler = new ProfileHandler();
        using var client = new HttpClient(handler);
        var lookup = new SteamPersonaLookup(client);
        var name = await lookup.ResolveAsync(id);
        if (name != "Steam 玩家 & name" || await lookup.ResolveAsync(id) != name || handler.Requests != 1)
            throw new Exception("Steam persona lookup must decode the XML name and cache successful results.");
        if (await lookup.ResolveAsync("invalid/path") is not null || handler.Requests != 1)
            throw new Exception("Invalid Steam IDs must never enter the request URL.");

        handler.Xml = "<profile><steamID64>76561198000000002</steamID64><steamID>Wrong player</steamID></profile>";
        if (await lookup.ResolveAsync("76561198000000001") is not null)
            throw new Exception("A profile for another identity must not supply an admin's name.");
        handler.Xml = "<html>temporary error</html>";
        if (await lookup.ResolveAsync("76561198000000003") is not null)
            throw new Exception("An HTML/error response must leave the Steam name unavailable.");
        handler.Xml = new string('x', 65537);
        if (await lookup.ResolveAsync("76561198000000004") is not null)
            throw new Exception("Oversized Steam responses must be rejected.");
        handler.Failure = true;
        if (await lookup.ResolveAsync("76561198000000005") is not null)
            throw new Exception("Network failures must return a missing name.");
        var failedRequests = handler.Requests;
        if (await lookup.ResolveAsync("76561198000000005") is not null || handler.Requests != failedRequests)
            throw new Exception("Failed lookups must be briefly cached to avoid request storms.");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        try { await lookup.ResolveAsync(id, canceled.Token); throw new Exception("Cancellation was ignored."); }
        catch (OperationCanceledException) { }
        Console.WriteLine("PASS steam-persona.identity-cache-failure-and-cancellation");
    }

    private sealed class ProfileHandler : HttpMessageHandler
    {
        internal int Requests;
        internal bool Failure;
        internal string Xml = "<profile><steamID64>76561198000000000</steamID64><steamID><![CDATA[Steam 玩家 & name]]></steamID></profile>";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (Failure) throw new HttpRequestException("Offline");
            if (request.RequestUri?.Host != "steamcommunity.com" || request.RequestUri.Scheme != "https")
                throw new Exception("Steam profiles must use the public Steam Community HTTPS endpoint.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Xml) });
        }
    }
}

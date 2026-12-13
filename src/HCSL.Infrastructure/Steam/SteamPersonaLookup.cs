using System.Net.Http.Headers;
using System.Xml;
using System.Xml.Linq;
using HCSL.Application.Abstractions;
using HCSL.Core;

namespace HCSL.Infrastructure.Steam;

/// <summary>Resolves public Steam Community profile names without an API key; private/unavailable profiles return null.</summary>
public sealed class SteamPersonaLookup : ISteamPersonaLookup
{
    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromSeconds(6) };
    private readonly HttpClient client;
    private readonly SemaphoreSlim requests = new(4);
    private readonly Dictionary<string, (string? Name, DateTimeOffset Expires)> cache = [];

    public SteamPersonaLookup() : this(SharedClient) { }

    public SteamPersonaLookup(HttpClient client) => this.client = client;

    public async Task<string?> ResolveAsync(string steamId64, CancellationToken cancellationToken = default)
    {
        try { steamId64 = AdminRules.SteamId(steamId64); }
        catch (InstanceException) { return null; }

        await requests.WaitAsync(cancellationToken);
        try
        {
            lock (cache)
                if (cache.TryGetValue(steamId64, out var cached) && cached.Expires > DateTimeOffset.UtcNow)
                    return cached.Name;
            var name = await FetchAsync(steamId64, cancellationToken);
            lock (cache)
            {
                if (cache.Count >= 512) cache.Clear();
                cache[steamId64] = (name, DateTimeOffset.UtcNow.AddMinutes(name is null ? 1 : 15));
            }
            return name;
        }
        finally { requests.Release(); }
    }

    private async Task<string?> FetchAsync(string steamId64, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://steamcommunity.com/profiles/{steamId64}/?xml=1");
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("HCSL", "1.0"));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) return null;
            await response.Content.LoadIntoBufferAsync(64 * 1024, timeout.Token);
            var xml = await response.Content.ReadAsStringAsync(timeout.Token);
            if (xml.Length > 64 * 1024) return null;
            using var text = new StringReader(xml);
            using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null, MaxCharactersInDocument = 64 * 1024 });
            var document = XDocument.Load(reader);
            if (document.Root?.Name.LocalName != "profile"
                || document.Root.Element("steamID64")?.Value != steamId64) return null;
            var name = document.Root.Element("steamID")?.Value.Trim();
            if (string.IsNullOrWhiteSpace(name)) return null;
            try { return AdminRules.DisplayName(name[..Math.Min(name.Length, AdminRules.MaxNameLength)]); }
            catch (InstanceException) { return null; }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return null; }
        catch (HttpRequestException) { return null; }
        catch (IOException) { return null; }
        catch (XmlException) { return null; }
    }
}

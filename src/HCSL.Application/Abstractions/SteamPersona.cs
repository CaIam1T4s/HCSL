namespace HCSL.Application.Abstractions;

/// <summary>Display-only Steam profile lookup. A missing/private/unreachable profile returns null.</summary>
public interface ISteamPersonaLookup
{
    Task<string?> ResolveAsync(string steamId64, CancellationToken cancellationToken = default);
}

using HCSL.Core;
namespace HCSL.Frontend;

/// <summary>
/// Online roster and framework admin list for the host UI. Everything goes through the daemon; the page never
/// touches the filesystem, and the roster/kick gates are derived from the live server snapshot only.
/// </summary>
public sealed partial class HostServerController
{
    private AdminClient? admins;
    private AdminClient Admins => admins ??= new(daemon ?? throw new IOException("HCSL-ADMIN-REQUEST: This host has no daemon connection."));

    /// <summary>Roster is authoritative only after the run reaches Running.</summary>
    public bool CanQueryPlayers => !Busy && Server.Connected && Server.Snapshot is { Active: true, State: ServerState.Running };

    /// <summary>Admin lists may be edited while the server runs (the daemon reloads); only a busy host blocks it.</summary>
    public bool CanEditAdmins => !Busy && Server.Connected;

    public Task<string?> ResolveSteamNameAsync(string steamId64, CancellationToken cancellationToken = default) =>
        steamPersonas?.ResolveAsync(steamId64, cancellationToken) ?? Task.FromResult<string?>(null);

    public async Task<PlayerRoster> PlayersAsync()
    {
        if (!Server.Connected) throw new IOException(PlayerRosterErrorCodes.State + ": Host is disconnected.");
        if (Selected is not { } item) throw new IOException(PlayerRosterErrorCodes.State + ": Select an instance first.");
        if (!CanQueryPlayers)
            throw new IOException(PlayerRosterErrorCodes.State + ": The server is not running for this instance; start it first.");
        Busy = true; Notify();
        try { return await new ServerClient(daemon!).PlayersAsync(item.Entry.Id); }
        finally { Busy = false; Notify(); }
    }

    /// <summary>Kick is confirmed by the caller; the daemon re-reads the roster so a recycled userid cannot hit another player.</summary>
    public async Task<ServerKickResult> KickAsync(Guid instanceId, Guid runId, int userId, string? steamId64, string reason)
    {
        if (!Server.Connected) throw new IOException("HCSL-KICK-STATE: Host is disconnected.");
        if (!CanQueryPlayers) throw new IOException("HCSL-KICK-STATE: The server is not running; refresh the roster.");
        Busy = true; Notify();
        try { return await new ServerClient(daemon!).KickAsync(new(instanceId, runId, userId, steamId64, reason)); }
        finally { Busy = false; Notify(); }
    }

    public async Task<AdminResult> AdminsAsync(int offset = 0, int limit = 0, string? query = null)
    {
        if (Selected is not { } item) throw new IOException("HCSL-ADMIN-REQUEST: Select an instance first.");
        var preset = SelectedPreset ?? throw new IOException("HCSL-ADMIN-REQUEST: Select a preset first.");
        return await AdminsAsync(item.Entry.Id, preset.Id, offset, limit, query);
    }

    /// <summary>Admin list of one named preset, so the preset scope can work on a preset that is not the instance's current one.</summary>
    public async Task<AdminResult> AdminsAsync(Guid instanceId, Guid presetId, int offset = 0, int limit = 0, string? query = null)
    {
        if (!Server.Connected) throw new IOException("HCSL-ADMIN-REQUEST: Host is disconnected.");
        if (InstancePreset(instanceId, presetId) is null) throw new IOException("HCSL-ADMIN-REQUEST: Refresh the instance/preset selection.");
        Busy = true; Notify();
        try { return await Admins.ListAsync(instanceId, presetId, offset, limit, query); }
        finally { Busy = false; Notify(); }
    }

    public async Task<AdminResult> ApplyAdminAsync(AdminCommand command)
    {
        if (!CanEditAdmins) throw new IOException("HCSL-ADMIN-CONFLICT: Another operation is active; retry when it finishes.");
        if (InstancePreset(command.InstanceId, command.PresetId) is null)
            throw new IOException("HCSL-ADMIN-REQUEST: Refresh the instance/preset selection.");
        Busy = true; Notify();
        try { return await Admins.ApplyAsync(command); }
        finally { Busy = false; Notify(); }
    }

    public async Task<AdminResult> ReloadAdminsAsync()
    {
        if (Selected is not { } item || SelectedPreset is not { } preset)
            throw new IOException("HCSL-ADMIN-REQUEST: Select an instance and preset first.");
        return await ReloadAdminsAsync(item.Entry.Id, preset.Id);
    }

    public async Task<AdminResult> ReloadAdminsAsync(Guid instanceId, Guid presetId)
    {
        if (InstancePreset(instanceId, presetId) is null)
            throw new IOException("HCSL-ADMIN-REQUEST: Refresh the instance/preset selection.");
        if (!Server.Connected) throw new IOException("HCSL-ADMIN-REQUEST: Host is disconnected.");
        Busy = true; Notify();
        try { return await Admins.ReloadAsync(instanceId, presetId); }
        finally { Busy = false; Notify(); }
    }

    /// <summary>The catalog entry when both ids still belong together; null after a stale selection.</summary>
    private (HostInstanceItem Item, PresetDefinition Preset)? InstancePreset(Guid instanceId, Guid presetId) =>
        Instances.FirstOrDefault(i => i.Entry.Id == instanceId) is { } item &&
        item.Entry.Presets.FirstOrDefault(p => p.Id == presetId) is { } preset ? (item, preset) : null;
}

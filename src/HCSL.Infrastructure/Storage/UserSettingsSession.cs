namespace HCSL.Infrastructure.Storage;

/// <summary>Persists preferences while keeping the running workspace fixed until restart.</summary>
public sealed class UserSettingsSession(UserSettingsProfile profile, string? applicationDirectory = null, string? standardDirectory = null)
{
    public UserSettingsProfile Current { get; private set; } = profile;
    public UserSettingsProfile? Pending { get; private set; }
    public bool PortableRequested => (Pending ?? Current).Mode == UserSettingsMode.Portable;
    public event Action? Changed;
    private readonly string appDirectory = Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory);
    private readonly string userDirectory = Path.GetFullPath(standardDirectory ?? UserSettingsProfile.StandardDirectory);

    public void Update(Func<UserSettingsProfile, UserSettingsProfile> update)
    {
        var current = update(Current);
        var pending = Pending is null ? null : update(Pending);
        if (pending is { } target && Current.Mode == UserSettingsMode.Portable && target.Mode == UserSettingsMode.Standard)
            target.Save();
        else
        {
            current.Save();
            pending?.Save();
        }
        Current = current;
        Pending = pending;
        Changed?.Invoke();
    }

    public void RequestLibraryRoot(string path)
    {
        path = Path.GetFullPath(path);
        var target = (Pending ?? Current) with { LibraryRoot = path };
        LocalPaths.ValidateRoots(target.SettingsDirectory, target.DataRoot, path);
        target.Save();
        Pending = target;
        Changed?.Invoke();
    }

    public void RequestMode(UserSettingsMode mode)
    {
        if (mode == (Pending ?? Current).Mode) return;
        if (mode == Current.Mode)
        {
            if (Pending is { Mode: UserSettingsMode.Portable } stale)
                (stale with { Mode = UserSettingsMode.Standard }).Save();
            Current.Save();
            Pending = null;
            Changed?.Invoke();
            return;
        }

        var file = Path.Combine(mode == UserSettingsMode.Portable ? appDirectory : userDirectory, "settings.json");
        var target = Current.WithMode(mode, file);
        if (target.BackgroundAsset.Length > 0 && File.Exists(target.BackgroundAsset) &&
            !LocalPaths.Contains(target.SettingsFileDirectory, target.BackgroundAsset))
        {
            var assets = Path.Combine(target.SettingsFileDirectory, "assets");
            Directory.CreateDirectory(assets);
            var destination = Path.Combine(assets, "background-" + Guid.NewGuid().ToString("N") + Path.GetExtension(target.BackgroundAsset));
            File.Copy(target.BackgroundAsset, destination);
            target = target with { BackgroundAsset = destination };
        }
        var existed = File.Exists(target.SettingsFilePath);
        var previous = existed ? File.ReadAllText(target.SettingsFilePath) : null;
        target.Save();
        try
        {
            if (Current.Mode == UserSettingsMode.Portable && mode == UserSettingsMode.Standard)
                (Current with { Mode = UserSettingsMode.Standard }).Save();
            else Current.Save();
        }
        catch
        {
            if (previous is not null) UserSettingsProfile.AtomicWrite(target.SettingsFilePath, previous);
            else if (!existed) File.Delete(target.SettingsFilePath);
            throw;
        }
        Pending = target;
        Changed?.Invoke();
    }

    public string SaveBackground(Stream stream, string extension = ".png")
    {
        var oldCurrent = Current;
        var oldPending = Pending;
        var file = WriteBackground(Current, stream, extension);
        string? pendingFile = null;
        try
        {
            if (Pending is { } pending)
            {
                using var source = File.OpenRead(file);
                pendingFile = WriteBackground(pending, source, extension);
            }
            var previous = Current.BackgroundAsset;
            var previousPending = Pending?.BackgroundAsset;
            Current = Current with { BackgroundAsset = file };
            if (Pending is { } target) Pending = target with { BackgroundAsset = pendingFile! };
            if (Pending is { Mode: UserSettingsMode.Standard } && Current.Mode == UserSettingsMode.Portable)
                Pending.Save();
            else { Current.Save(); Pending?.Save(); }
            DeleteOwnedAsset(previous, Current.SettingsFileDirectory);
            if (Pending is { } next) DeleteOwnedAsset(previousPending, next.SettingsFileDirectory);
            Changed?.Invoke();
            return file;
        }
        catch
        {
            Current = oldCurrent;
            Pending = oldPending;
            File.Delete(file);
            if (pendingFile is not null) File.Delete(pendingFile);
            throw;
        }
    }

    public void ClearBackground()
    {
        var oldCurrent = Current;
        var oldPendingProfile = Pending;
        var previous = Current.BackgroundAsset;
        var previousPending = Pending?.BackgroundAsset;
        Current = Current with { BackgroundAsset = "" };
        if (Pending is { } pending) Pending = pending with { BackgroundAsset = "" };
        try
        {
            if (Pending is { Mode: UserSettingsMode.Standard } && Current.Mode == UserSettingsMode.Portable)
                Pending.Save();
            else { Current.Save(); Pending?.Save(); }
        }
        catch
        {
            Current = oldCurrent;
            Pending = oldPendingProfile;
            throw;
        }
        DeleteOwnedAsset(previous, Current.SettingsFileDirectory);
        if (Pending is { } next) DeleteOwnedAsset(previousPending, next.SettingsFileDirectory);
        Changed?.Invoke();
    }

    private static string WriteBackground(UserSettingsProfile profile, Stream source, string extension)
    {
        var assets = Path.Combine(profile.SettingsFileDirectory, "assets");
        Directory.CreateDirectory(assets);
        var file = Path.Combine(assets, "background-" + Guid.NewGuid().ToString("N") + extension);
        using var destination = File.Create(file);
        source.CopyTo(destination);
        return file;
    }
    private static void DeleteOwnedAsset(string? file, string directory)
    {
        if (string.IsNullOrEmpty(file) || !LocalPaths.Contains(Path.Combine(directory, "assets"), file)) return;
        try { File.Delete(file); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}

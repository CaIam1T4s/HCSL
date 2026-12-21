using System.ComponentModel;
using System.Globalization;
using HCSL.Application.Diagnostics;
using HCSL.Frontend;
using HCSL.Host.ViewModels;
using HCSL.Infrastructure.Storage;

namespace HCSL.Host.Services;

/// <summary>Desktop preference composition. Controllers remain independent of settings storage.</summary>
internal sealed class UserPreferencesBinding : IDisposable
{
    private readonly UserSettingsSession settings;
    private readonly ShellViewModel shell;
    internal event Action<Exception>? SaveFailed;

    public UserPreferencesBinding(UserSettingsSession settings, ShellViewModel shell)
    {
        this.settings = settings;
        this.shell = shell;
        shell.PropertyChanged += ShellChanged;
        shell.SteamCmd.PropertyChanged += SteamChanged;
    }

    private void ShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.ContentLibraryRoot))
        {
            if (shell.Servers.Busy || shell.Servers.Server.Active || !shell.Servers.Server.Connected ||
                shell.Servers.Server.State == HCSL.Core.ServerState.RecoveryRequired || shell.Servers.DownloadsInProgress)
            {
                shell.ContentLibraryRoot = settings.Pending?.LibraryRoot ?? settings.Current.LibraryRoot;
                SaveFailed?.Invoke(new InvalidOperationException("请先停止服务器、完成下载并确认宿主已连接，再更改默认内容库。"));
                return;
            }
            try { settings.RequestLibraryRoot(shell.ContentLibraryRoot); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            { SaveFailed?.Invoke(error); }
            return;
        }
        if (e.PropertyName is not (nameof(ShellViewModel.SelectedTheme) or nameof(ShellViewModel.SelectedAccent) or nameof(ShellViewModel.ExitPromptAction) or nameof(ShellViewModel.BackgroundOpacityPercent) or
            nameof(ShellViewModel.SidebarTintPercent) or nameof(ShellViewModel.SidebarBlurRadius) or nameof(ShellViewModel.MemoryAllocationMiB) or nameof(ShellViewModel.StartupInstanceId) or
            nameof(ShellViewModel.LogFontFamily) or nameof(ShellViewModel.LogFontSize) or nameof(ShellViewModel.LogCacheRetentionDays) or nameof(ShellViewModel.LogCacheMaxMiB))) return;
        Save(current => current with
        {
            Theme = shell.SelectedTheme switch { "浅色" => "light", "深色" => "dark", _ => "system" },
            Accent = shell.SelectedAccent,
            ExitPromptAction = shell.ExitPromptAction,
            BackgroundOpacityPercent = shell.BackgroundOpacityPercent,
            SidebarTintPercent = shell.SidebarTintPercent,
            SidebarBlurRadius = shell.SidebarBlurRadius,
            LogFontFamily = shell.LogFontFamily,
            LogFontSize = shell.LogFontSize,
            LogCacheRetentionDays = shell.LogCacheRetentionDays,
            LogCacheMaxMiB = shell.LogCacheMaxMiB,
            MemoryAllocationMiB = shell.MemoryAllocationMiB,
            StartupInstanceId = e.PropertyName == nameof(ShellViewModel.StartupInstanceId) ? shell.StartupInstanceId?.ToString("D") ?? "" : current.StartupInstanceId
        });
    }

    private void SteamChanged(object? sender, PropertyChangedEventArgs e)
    {
        var steam = shell.SteamCmd;
        if (e.PropertyName is not (nameof(SteamCmdController.ExecutablePath) or nameof(SteamCmdController.InstallIfMissing) or
            nameof(SteamCmdController.TimeoutSeconds) or nameof(SteamCmdController.InstallTimeoutSeconds))) return;
        Save(current => current with
        {
            SteamCmdExecutablePath = steam.ExecutablePath,
            SteamCmdInstallIfMissing = steam.InstallIfMissing,
            SteamCmdLoginTimeoutSeconds = int.TryParse(steam.TimeoutSeconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var login) && login is >= 1 and <= 3600 ? login : current.SteamCmdLoginTimeoutSeconds,
            SteamCmdInstallTimeoutSeconds = int.TryParse(steam.InstallTimeoutSeconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var install) && install is >= 1 and <= 86400 ? install : current.SteamCmdInstallTimeoutSeconds
        });
    }

    private void Save(Func<UserSettingsProfile, UserSettingsProfile> update)
    {
        try { settings.Update(update); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            DiagnosticsLog.Write("settings", "save failed: " + error.GetType().Name);
            SaveFailed?.Invoke(error);
        }
    }

    public void Dispose()
    {
        shell.PropertyChanged -= ShellChanged;
        shell.SteamCmd.PropertyChanged -= SteamChanged;
    }
}

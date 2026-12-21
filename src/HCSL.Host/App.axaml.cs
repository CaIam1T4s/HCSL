using Avalonia;
using Avalonia.Threading;
using HCSL.Frontend;
using HCSL.Core;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HCSL.Host.Services;
using HCSL.Host.ViewModels;
using HCSL.Host.Views;
using HCSL.UI.Shared.Styles.Themes;

namespace HCSL.Host;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        Resources = ThemeCatalog.CreateResources();
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var smoke = desktop.Args is ["--package-smoke"] ? new PackageTableSmoke() : null;
            var smokeSettingsFile = smoke is null ? null : Path.Combine(Path.GetTempPath(), smoke.Pipe, "settings.json");
            var userSettings = smoke is null
                ? HCSL.Infrastructure.Storage.UserSettingsProfile.Discover().PrepareStorage()
                : HCSL.Infrastructure.Storage.UserSettingsProfile.Defaults(HCSL.Infrastructure.Storage.UserSettingsMode.Standard, smokeSettingsFile);
            var settingsSession = new HCSL.Infrastructure.Storage.UserSettingsSession(userSettings);
            var pipe = HCSL.Contracts.LocalProtocol.ProfilePipeName(userSettings.SettingsFilePath, userSettings.UsesIsolatedDaemon);
            var bootstrapper = new DaemonBootstrapper(smoke?.Pipe ?? pipe, settingsFile: userSettings.SettingsFilePath,
                expectedWorkspace: smoke is null ? new(userSettings.SettingsDirectory, userSettings.DataRoot, userSettings.LibraryRoot) : null,
                stateDirectory: userSettings.DaemonStateDirectory);
            IDaemonClient daemon = smoke is null ? new DaemonClient(pipe) : smoke;
            var steamCmd = new SteamCmdController(daemon, action => Dispatcher.UIThread.Post(action), bootstrapper)
            {
                SettingsRoot = userSettings.SettingsDirectory,
                DataRoot = userSettings.DataRoot,
                LibraryRoot = userSettings.LibraryRoot,
                ExecutablePath = userSettings.SteamCmdExecutablePath,
                InstallIfMissing = userSettings.SteamCmdInstallIfMissing,
                TimeoutSeconds = userSettings.SteamCmdLoginTimeoutSeconds.ToString(),
                InstallTimeoutSeconds = userSettings.SteamCmdInstallTimeoutSeconds.ToString()
            };
            HCSL.Application.Diagnostics.DiagnosticsLog.Configure(userSettings.DiagnosticsDirectory, "host.log");
            if (smoke is null) HCSL.Infrastructure.Storage.LogCacheMaintenance.Cleanup(userSettings);
            HCSL.Application.Diagnostics.DiagnosticsLog.Write("host", "start pid=" + Environment.ProcessId + " v" + ProductVersion.Current);
            var baseline = new BaselineController(new BaselineClient(daemon,
                () => new(steamCmd.SettingsRoot, steamCmd.DataRoot, steamCmd.LibraryRoot)));
            var instanceDaemon = new InstanceLibraryDaemonClient(daemon);
            var servers = new HostServerController(
                new ServerController(instanceDaemon, action => Dispatcher.UIThread.Post(action), bootstrapper),
                new InstanceClient(instanceDaemon), new HCSL.Infrastructure.Storage.LocalDirectoryOpener(), instanceDaemon,
                new HCSL.Infrastructure.Steam.SteamPersonaLookup());
            desktop.Exit += (_, _) =>
            {
                SmokeTrace(smoke is not null, "desktop exit");
                HCSL.Application.Diagnostics.DiagnosticsLog.Write("host", "exit");
                SmokeTrace(smoke is not null, "disposing servers");
                servers.Dispose();
                SmokeTrace(smoke is not null, "disposing steam controller");
                steamCmd.Dispose();
                SmokeTrace(smoke is not null, "disposing baseline");
                baseline.Dispose();
                // Package smoke owns a private extracted daemon; host-package.ps1 stops that daemon after the
                // process exits. Avoid synchronously asking the daemon to shut down from its own polling setup.
                // The private daemon still holds the package-smoke workspace lock during Exit. The packaging
                // script removes that temporary workspace after it terminates the daemon.
                SmokeTrace(smoke is not null, "exit cleanup complete");
            };
            var shell = new ShellViewModel(new ThemeService(this), steamCmd, servers, baseline)
            {
                DefaultContentLibraryRoot = HCSL.Infrastructure.Storage.UserSettingsProfile.Defaults(userSettings.Mode, userSettings.SettingsFilePath).LibraryRoot,
                ContentLibraryRoot = userSettings.LibraryRoot,
                SelectedTheme = userSettings.Theme switch
                {
                    HCSL.Infrastructure.Storage.UserSettingsProfile.LightTheme => "浅色",
                    HCSL.Infrastructure.Storage.UserSettingsProfile.DarkTheme => "深色",
                    _ => "跟随系统"
                },
                SelectedAccent = userSettings.Accent,
                BackgroundOpacityPercent = userSettings.BackgroundOpacityPercent,
                SidebarTintPercent = userSettings.SidebarTintPercent,
                SidebarBlurRadius = userSettings.SidebarBlurRadius,
                LogFontFamily = HCSL.UI.Shared.Services.MonospaceFont.AvailableFamilies.FirstOrDefault(name =>
                    string.Equals(name, userSettings.LogFontFamily, StringComparison.OrdinalIgnoreCase)) ??
                    HCSL.UI.Shared.Services.MonospaceFont.PreferredFamilyName,
                LogFontSize = userSettings.LogFontSize,
                LogCacheRetentionDays = userSettings.LogCacheRetentionDays,
                LogCacheMaxMiB = userSettings.LogCacheMaxMiB,
                MemoryAllocationMiB = userSettings.MemoryAllocationMiB
            };
            var preferences = new UserPreferencesBinding(settingsSession, shell);
            desktop.Exit += (_, _) => preferences.Dispose();
            desktop.MainWindow = new MainWindow
            {
                DataContext = shell,
                InstanceLibraryConnection = instanceDaemon,
                ShutdownIdleDaemon = smoke is null ? () => ShutdownIdleDaemonAsync(daemon) : null
            };
            if (smoke is null)
            {
                preferences.SaveFailed += error => ((MainWindow)desktop.MainWindow).ShowInstanceNotification("设置未保存", error.Message);
                ((MainWindow)desktop.MainWindow).AttachUserSettings(settingsSession);
            }
            if (smoke is { } packageSmoke)
                desktop.MainWindow.Opened += async (_, _) =>
                {
                    try
                    {
                        SmokeTrace(true, "window opened");
                        await bootstrapper.EnsureRunningAsync();
                        SmokeTrace(true, "daemon ready");
                        await CheckPackagedDaemonAsync(packageSmoke);
                        SmokeTrace(true, "daemon tables checked");
                        await packageSmoke.CheckTablesAsync(desktop.MainWindow!, servers);
                        SmokeTrace(true, "UI tables checked");
                        Dispatcher.UIThread.Post(() =>
                        {
                            SmokeTrace(smoke is not null, "posting desktop shutdown");
                            desktop.Shutdown(0);
                        }, DispatcherPriority.Background);
                    }
                    catch (Exception error)
                    {
                        HCSL.Application.Diagnostics.DiagnosticsLog.Write("host", "package smoke failed: " + error);
                        Console.Error.WriteLine(error);
                        Dispatcher.UIThread.Post(() =>
                        {
                            SmokeTrace(smoke is not null, "posting desktop shutdown failure");
                            desktop.Shutdown(1);
                        }, DispatcherPriority.Background);
                    }
                };
            else
                desktop.MainWindow.Opened += async (_, _) =>
                {
                    await ((MainWindow)desktop.MainWindow).RestoreInstanceLibraryAsync();
                    var connection = steamCmd.ConnectAsync();
                    var serverInitialization = servers.InitializeAsync();
                    await Task.WhenAll(connection, serverInitialization);
                    if (Guid.TryParse(settingsSession.Current.StartupInstanceId, out var startup)) shell.RestoreStartupInstance(startup);
                    if (steamCmd.Connected) await baseline.RefreshStatusAsync();
                };
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static async Task ShutdownIdleDaemonAsync(IDaemonClient daemon)
    {
        try
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var response = await daemon.SendAsync(new(HCSL.Contracts.LocalProtocol.Version, Guid.NewGuid(),
                    HCSL.Contracts.RequestKind.ShutdownIfIdle));
                if (response.Success) return;
                if (response.Code != "HCSL-DAEMON-BUSY" || attempt == 2)
                {
                    HCSL.Application.Diagnostics.DiagnosticsLog.Write("host", "daemon declined idle shutdown: " + response.Code);
                    return;
                }
                await Task.Delay(100);
            }
        }
        catch (DaemonUnavailableException) { }
        catch (Exception error) when (error is IOException or DaemonProtocolException)
        {
            HCSL.Application.Diagnostics.DiagnosticsLog.Write("host", "idle daemon shutdown unavailable: " + error.GetType().Name);
        }
    }

    internal static void SmokeTrace(bool packageSmoke, string message, Action<string>? write = null)
    {
        if (!packageSmoke) return;
        HCSL.Application.Diagnostics.DiagnosticsLog.Write("package-smoke", message);
        (write ?? Console.Error.WriteLine)("package-smoke: " + message);
    }

    private static async Task CheckPackagedDaemonAsync(IDaemonClient client)
    {
        using var steam = new SteamCmdController(client, action => action());
        await steam.ConnectAsync();
        await steam.RefreshContentStatusAsync();
        if (!steam.Connected || steam.ContentInstalled is null)
            throw new IOException("Package smoke could not read the managed content status.");

        await new InstanceClient(client).ExecuteAsync(new(InstanceAction.List));
        await new ServerClient(client).SendAsync(new(ServerAction.Status));
        try { await new BaselineClient(client).StatusAsync(); }
        catch (IOException error) when (error.Message.StartsWith("HCSL-BASELINE-NOT-READY:", StringComparison.Ordinal))
        {
            // A clean runner has no managed CS2 installation.
        }
    }
}

using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.Services;
using HCSL.Host.ViewModels;
using HCSL.UI.Shared.Controls;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;

namespace HCSL.Host.Views;

public partial class MainWindow
{
    private HostServerController? shellServers;
    private ShellViewModel? shellModel;
    private bool themeTransitionInProgress;
    private bool transitionUpdatePosted;
    private bool reversePageTransition;
    private string? lastSidebarKind;
    private TextBlock? activeScopeTitle;
    private bool hideScopeTitleAfterTransition;
    private string BaseTitle = "";
    private (string Text, BadgeTone Tone, LucideIconKind Icon)? badgeState;

    private void InitializeHomeShell()
    {
        Title = $"Hello Counter Strike! Launcher v{ProductVersion.Current}";
        BaseTitle = Title;
        ShellTitleBar.Title = Title;
        DataContextChanged += (_, _) =>
        {
            if (shellServers is not null)
            {
                shellServers.PropertyChanged -= ShellServerChanged;
                shellServers.Server.ConnectionNotice -= ServerConnectionNotice;
            }
            if (shellModel is not null) shellModel.PropertyChanged -= ShellPageChanged;
            shellModel = DataContext as ShellViewModel;
            if (shellModel is not null) shellModel.PropertyChanged += ShellPageChanged;
            shellServers = shellModel?.Servers;
            if (shellServers is not null)
            {
                shellServers.PropertyChanged += ShellServerChanged;
                shellServers.Server.ConnectionNotice += ServerConnectionNotice;
            }
            UpdateShellStatus();
            QueueShellTransition(initial: true);
        };
        ActualThemeVariantChanged += (_, _) => UpdateThemeText();
        Closed += (_, _) =>
        {
            if (shellServers is not null)
            {
                shellServers.PropertyChanged -= ShellServerChanged;
                shellServers.Server.ConnectionNotice -= ServerConnectionNotice;
            }
            if (shellModel is not null) shellModel.PropertyChanged -= ShellPageChanged;
            shellModel = null;
            shellServers = null;
        };
        UpdateThemeText();
        UpdateShellStatus();
        // The sidebars are plain section lists; their icons are geometry, so they are resolved once here.
        foreach (var item in SettingsSidebar.Sections.SelectMany(section => section.Items))
            if (item.Key is "appearance" or "about")
                item.Icon = Lucide.Geometry(item.Key == "appearance" ? LucideIconKind.Palette : LucideIconKind.Info);
        foreach (var item in InstanceSidebar.Sections.SelectMany(section => section.Items))
            item.Icon = Lucide.Geometry(item.Key switch
            {
                "overview" => LucideIconKind.Gauge,
                "presets" => LucideIconKind.FileStack,
                "pools" => LucideIconKind.Map,
                "start" => LucideIconKind.Play,
                "console" => LucideIconKind.Terminal,
                _ => LucideIconKind.ShieldCheck
            });
        foreach (var item in PresetSidebar.Sections.SelectMany(section => section.Items))
            item.Icon = Lucide.Geometry(item.Key switch
            {
                "overview" => LucideIconKind.Info,
                "cfg" => LucideIconKind.FileCode,
                "content" => LucideIconKind.Layers,
                "plugins" => LucideIconKind.Puzzle,
                "pools" => LucideIconKind.Map,
                _ => LucideIconKind.ShieldCheck
            });
    }

    private void PresetSidebarItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        reversePageTransition = false;
        if (e.Item.Key is { } key && DataContext is ShellViewModel shell)
            shell.SelectPresetSection(key);
    }

    private void InstanceSidebarItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        reversePageTransition = false;
        if (e.Item.Key is not { } key) return;
        InvokeInstanceScopeAction(key);
        // The 运行 rows are actions rather than pages: keep the selection block on the current section.
        if (key is "start" or "console" && DataContext is ShellViewModel shell)
            InstanceSidebar.SelectedKey = shell.SelectedInstanceSection.Id;
    }

    /// <summary>The same arrow walks the scope stack: preset → instance → the page the scope was opened from.</summary>
    private void LeaveInstanceScope(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        reversePageTransition = true;
        if (DataContext is not ShellViewModel shell) return;
        if (shell.IsSettings) { shell.ExitSettings(); return; }
        if (shell.IsInstances) { shell.NavigateCommand.Execute("home"); return; }
        if (shell.IsPresetScope) { shell.ExitPresetScope(); return; }
        shell.ExitInstanceScope();
    }

    private GlassMenu? directoryMenu;

    private void BrowseDirectoriesInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        if (Servers is not { Busy: false, Server.Connected: true } model || model.Selected?.Entry.Definition is not { } instance) return;
        if (directoryMenu is { IsOpen: true } open) { open.Close(); return; }
        var menu = directoryMenu = new GlassMenu { Placement = Avalonia.Controls.PlacementMode.RightEdgeAlignedBottom };
        Avalonia.Automation.AutomationProperties.SetName(menu, "浏览实例目录");
        Add("实例目录", LucideIconKind.FolderOpen, () => model.OpenInstanceDirectoryAsync(instance.Id));
        Add("运行目录", LucideIconKind.Play, () => model.OpenRuntimeDirectoryAsync(instance.Id));
        Add("预设目录", LucideIconKind.Folder, () => model.OpenInstanceDirectoryAsync(instance.Id, presets: true));
        Add("当前预设 CFG", LucideIconKind.Settings, () => model.OpenPresetDirectoryAsync(instance.Id, instance.SelectedPresetId, "cfg"));
        Add("日志目录", LucideIconKind.ScrollText, () => model.OpenInstanceDirectoryAsync(instance.Id, logs: true));
        menu.Open(BrowseDirectoryMenuAnchor);

        void Add(string label, LucideIconKind icon, Func<Task<bool>> action)
        {
            var item = new GlassMenuItem { Content = label, Icon = Lucide.Geometry(icon) };
            item.Click += async (_, _) =>
            {
                menu.Close();
                if (model.Selected?.Entry.Definition is not { } selected || selected.Id != instance.Id ||
                    selected.SelectedPresetId != instance.SelectedPresetId) return;
                if (!await action()) ShowInstanceNotification("无法打开目录", model.Error);
            };
            menu.Items.Add(item);
        }
    }

    public void ShowInstanceNotification(string title, string? detail = null, ToastKind kind = ToastKind.Error) =>
        InstanceNotifications.Show(new ToastOptions { Title = title, Description = detail, Kind = kind });

    private void ShellServerChanged(object? sender, PropertyChangedEventArgs e)
    {
        // A failure snapshot can be overwritten by the next poll, so it is captured before any dispatch.
        CaptureStartFailure();
        Dispatcher.UIThread.Post(() =>
        {
            UpdateShellStatus();
            _ = CheckStartOutcomeAsync();
        });
    }

    /// <summary>Entering or leaving a scope changes the window title, not the server state.</summary>
    private void ShellPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ShellViewModel.SelectedPage) or nameof(ShellViewModel.IsHome) or
            nameof(ShellViewModel.IsInstance) or nameof(ShellViewModel.IsInstances) or nameof(ShellViewModel.IsDownloads) or
            nameof(ShellViewModel.IsSettings) or nameof(ShellViewModel.IsInstanceScopeVisible) or nameof(ShellViewModel.IsPresetScope) or
            nameof(ShellViewModel.IsPresetOverview) or nameof(ShellViewModel.IsPresetCfg) or nameof(ShellViewModel.IsPresetContent) or
            nameof(ShellViewModel.IsPresetFrameworkCatalog) or nameof(ShellViewModel.IsPresetPlugins) or nameof(ShellViewModel.IsPresetAdmins) or
            nameof(ShellViewModel.IsInstanceOverview) or nameof(ShellViewModel.IsInstancePresets) or nameof(ShellViewModel.IsInstancePools) or
            nameof(ShellViewModel.ManagedPresetName) or nameof(ShellViewModel.SelectedInstanceSection) or nameof(ShellViewModel.SelectedPresetSection))) return;
        QueueShellTransition();
    }

    private void QueueShellTransition(bool initial = false)
    {
        if (transitionUpdatePosted) return;
        transitionUpdatePosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            transitionUpdatePosted = false;
            UpdateShellStatus();
            ApplyShellTransition(initial);
            if (shellModel?.IsSettings == true) SettingsPageView.RefreshNavigation();
            reversePageTransition = false;
        }, DispatcherPriority.Loaded);
    }

    private void ApplyShellTransition(bool initial)
    {
        if (shellModel is not { } shell) return;
        var sidebarKind = shell.IsSettings ? "settings" : shell.IsPresetScope ? "preset" :
            shell.IsInstanceScopeVisible ? "instance" : shell.IsInstances ? "library" : "main";
        var sidebarChanged = lastSidebarKind is not null && lastSidebarKind != sidebarKind;
        var sidebar = sidebarKind switch
        {
            "settings" => SettingsSidebar as Control,
            "preset" => PresetSidebar,
            "instance" => InstanceSidebarHost,
            "library" => LibrarySidebar,
            _ => MainSidebar
        };
        Control outer = shell.IsHome ? HomeLaunchPage : MainWorkspace;
        Control pageHost = shell.IsPresetScope ? PresetScopeHost : shell.IsInstanceScopeVisible ? InstanceScopeHost :
            shell.IsSettings ? SettingsPageView : shell.IsDownloads ? Downloads : shell.IsInstances ? DefaultInstancesPage : HomeLaunchPage;
        var enteringNewHost = PageTransitionLayer.ActiveControl != pageHost;

        SidebarTransitionLayer.Show(sidebar, sidebarChanged ? DirectionalTransitionStyle.SlideFromLeft : DirectionalTransitionStyle.Fade,
            !initial && sidebarChanged);
        WorkspaceTransitionLayer.Show(outer, sidebarChanged ? DirectionalTransitionStyle.SlideFromRight : DirectionalTransitionStyle.FadeRise, !initial);
        if (!shell.IsHome)
            PageTransitionLayer.Show(pageHost, sidebarChanged ? DirectionalTransitionStyle.SlideFromRight : DirectionalTransitionStyle.FadeRise,
                !initial && enteringNewHost);
        if (shell.IsInstanceScopeVisible)
            InstancePageTransitionLayer.Show(shell.IsInstanceOverview ? InstanceOverview : shell.IsInstancePresets ? InstancePresets : InstanceMapPools,
                DirectionalTransitionStyle.FadeRise, !initial && !enteringNewHost);
        if (shell.IsPresetScope)
            PresetPageTransitionLayer.Show(shell.IsPresetOverview ? PresetOverview : shell.IsPresetCfg ? PresetCfg : shell.IsPresetContent ? PresetContent : shell.IsPresetPlugins ? PresetPlugins : PresetAdmins,
                DirectionalTransitionStyle.FadeRise, !initial && !enteringNewHost);
        lastSidebarKind = sidebarKind;
    }

    /// <summary>Link state changes are transient results, so they use the 3-second toast stack.</summary>
    private void ServerConnectionNotice(string message) => Dispatcher.UIThread.Post(() =>
        InstanceNotifications.Show(new ToastOptions
        {
            Title = message,
            Kind = message.Contains("重新连接", StringComparison.Ordinal) ? ToastKind.Success : ToastKind.Warning
        }));
    private void UpdateShellStatus()
    {
        var server = shellServers?.Server;
        var next = ServerBadgePresentation.For(server?.State ?? ServerState.Idle, server?.Connected == true, server?.Reconnecting == true);
        UpdateScopeFooter();
        // In a scope the title bar carries the back arrow and the breadcrumb, like the reference launcher; the scope name
        // replaces the icon and title text so both stay in one place.
        var shell = DataContext as ShellViewModel;
        var scopedName = shell?.IsInstance == true ? shellServers?.Selected?.Entry.Definition?.Name : null;
        var settingsScope = shell?.IsSettings == true;
        var inScope = scopedName is { Length: > 0 };
        var browsingLibraries = shell?.IsInstances == true;
        var titleScope = inScope || browsingLibraries || settingsScope;
        UpdateLibraryScope(browsingLibraries, shell?.IsInstance == true);
        ScopeBackButton.IsVisible = titleScope;
        var scopeTitle = settingsScope ? "设置" : browsingLibraries ? "实例列表" : !inScope ? ""
            : shell?.IsPresetScope == true ? $"预设管理 · {scopedName} / {shell.ManagedPresetName}"
            : $"实例管理 · {scopedName}";
        UpdateScopeTitle(titleScope, scopeTitle, reversePageTransition);
        if (ShellTitleBar.Title != (titleScope ? "" : BaseTitle)) ShellTitleBar.Title = titleScope ? "" : BaseTitle;
        var hideIcon = titleScope;
        if (hideIcon != (ShellTitleBar.Icon is null))
            ShellTitleBar.Icon = hideIcon ? null : new ArcGlyph { Data = ArcIcons.Server, Size = 16 };
        if (badgeState == next) return;
        badgeState = next;
        ServerStatusBadge.Content = next.Item1;
        ServerStatusBadge.Tone = next.Item2;
        ServerStatusBadge.Icon = server?.Reconnecting == true
            ? new MorphLoader { Size = 12, Variant = MorphLoaderVariant.Bars, Status = MorphLoaderStatus.Loading, IsDecorative = true }
            : new LucideIcon { Kind = next.Item3 };
    }

    private void UpdateScopeTitle(bool visible, string text, bool reverse)
    {
        var wasVisible = ScopeTitleTransition.IsVisible;
        if (!visible)
        {
            if (!wasVisible || activeScopeTitle is null) { ScopeTitleTransition.IsVisible = false; return; }
            var next = new TextBlock { Text = BaseTitle, Classes = { "scope-title" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            ScopeTitleTransition.Children.Add(next);
            hideScopeTitleAfterTransition = true;
            ScopeTitleTransition.Show(next, DirectionalTransitionStyle.TitleBackward, animate: true);
            activeScopeTitle = next;
            return;
        }

        ScopeTitleTransition.IsVisible = true;
        var current = activeScopeTitle?.Text ?? ScopeTitleText.Text;
        if (string.Equals(current, text, StringComparison.Ordinal) && ScopeTitleTransition.ActiveControl is not null) return;
        if (activeScopeTitle is null)
        {
            ScopeTitleText.Text = BaseTitle;
            ScopeTitleTransition.Show(ScopeTitleText, DirectionalTransitionStyle.Fade, animate: false);
            activeScopeTitle = ScopeTitleText;
            wasVisible = true;
        }
        var nextTitle = new TextBlock { Text = text, Classes = { "scope-title" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        ScopeTitleTransition.Children.Add(nextTitle);
        ScopeTitleTransition.Show(nextTitle, reverse ? DirectionalTransitionStyle.TitleBackward : DirectionalTransitionStyle.TitleForward, wasVisible);
        activeScopeTitle = nextTitle;
    }

    private void ScopeTitleTransitionCompleted()
    {
        if (!hideScopeTitleAfterTransition) return;
        hideScopeTitleAfterTransition = false;
        ScopeTitleTransition.IsVisible = false;
        activeScopeTitle = null;
    }

    private void UpdateThemeText() => SidebarThemeSwitcher.Text = ActualThemeVariant == ThemeVariant.Dark
        ? "切换到浅色模式" : "切换到深色模式";

    private async void SidebarThemeRequested(object? sender, ThemeSwitcherChangeRequestedEventArgs e)
    {
        e.Handled = true;
        if (themeTransitionInProgress || DataContext is not ShellViewModel model) return;
        themeTransitionInProgress = true;
        try
        {
            await ThemeSwitcher.RunTransitionAsync(e.Trigger, e.Variant, () =>
            {
                model.SelectedTheme = e.Next == ThemeSwitcherAppearance.Dark ? "深色" : "浅色";
                UpdateThemeText();
                return Task.CompletedTask;
            });
        }
        finally
        {
            themeTransitionInProgress = false;
        }
    }
}

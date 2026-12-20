using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using HCSL.Host.ViewModels;
using HCSL.UI.Shared.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using HCSL.Core;
using HCSL.Host.Services;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using TKCode.Arc.Icons.Lucide;

namespace HCSL.Host.Views;

public sealed partial class ServerLogWindow
{
    private (string Text, BadgeTone Tone, LucideIconKind Icon)? lastCertificateState;
    private string? lastStatusTip;
    private (string, BadgeTone, LucideIconKind)? lastBadgeState;
    private Vector consoleOffset;
    private MapsPage? mapsPage;
    private readonly List<IDisposable> shellBindings = new();
    private Action? detachChrome;

    /// <summary>
    /// The chrome (sidebar, pages, title badges) is declared in ServerLogWindow.axaml; this only wires the console
    /// page into its host and the lifecycle bindings that follow the owning window.
    /// </summary>
    private void InitializeShell(Control console)
    {
        shellBindings.Add(this.Bind(BackgroundProperty, owner.GetObservable(BackgroundProperty)));
        // Borrow the owner's wallpaper; its lifetime is managed by the main window.
        PropertyChanged += (_, change) =>
        {
            if (change.Property == WindowBackdrop.ImageSourceProperty)
                Classes.Set("has-wallpaper", WindowBackdrop.GetImageSource(this) is not null);
        };
        shellBindings.Add(this.Bind(WindowBackdrop.ImageSourceProperty, owner.GetObservable(WindowBackdrop.ImageSourceProperty)));
        shellBindings.Add(this.Bind(WindowBackdrop.StrengthProperty, owner.GetObservable(WindowBackdrop.StrengthProperty)));
        Closed += (_, _) => { detachChrome?.Invoke(); detachChrome = null; foreach (var binding in shellBindings) binding.Dispose(); shellBindings.Clear(); };
        navigation.Background = null;
        // Arc's sidebar icons are geometry, so this one Lucide glyph is resolved here rather than as a control.
        foreach (var item in navigation.Sections.SelectMany(s => s.Items))
            if (item.Key == "maps") item.Icon = Lucide.Geometry(LucideIconKind.Map);
            else if (item.Key == "cfg") item.Icon = Lucide.Geometry(LucideIconKind.FileCode);
        consoleHost.Content = console;
        memoryPopover.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(ReapplyMemoryMeterAfterOpen, Avalonia.Threading.DispatcherPriority.Loaded);
        playersHost.Content = BuildPlayersPage();
        mapsPage = new MapsPage();
        mapsHost.Content = mapsPage;
        pages.Children.Add(BuildShareDialog());
        if (owner.TitleBar is { } ownerTitleBar)
            shellBindings.Add(ConsoleTitleBar.Bind(BackgroundProperty, ownerTitleBar.GetObservable(BackgroundProperty)));
        SizeChanged += (_, _) => UpdateShellWidth();
        UpdateShellWidth();
        // The stop button must read as one row of the sidebar, so its height follows a realized navigation row rather
        // than a guessed token (Arc enforces its own minimum on HoldToConfirm).
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (closed) return;
            var row = navigation.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(c => c.DataContext is SidebarItem && c.Bounds.Height > 0);
            if (row is null) return;
            var height = row.Bounds.Height;
            StopHold.Height = height;
            StopHold.MinHeight = height;
            StopHold.MaxHeight = height;
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>The map page reads the selected instance/preset; without one it explains why it is empty.</summary>
    private async Task OpenMapsAsync()
    {
        if (mapsPage is null) return;
        if (model.Selected?.Entry is not { Definition: { } definition, Presets: { } presets } ||
            presets.FirstOrDefault(p => p.Id == definition.SelectedPresetId) is not { } preset)
        {
            notifications.Show(new ToastOptions
            {
                Title = "无法读取地图", Description = "先在实例列表中选择实例与预设", Kind = ToastKind.Warning
            });
            return;
        }
        await mapsPage.AttachAsync(new MapsPageContext(model, definition.Id, preset.Id,
            options => notifications.Show(options)));
    }

    /// <summary>Sidebar route: exactly one page is visible and the console restores the reader's position.</summary>
    private void OnNavigationItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        CloseConsoleMenus();
        if (consoleHost.IsVisible && scroll is not null) consoleOffset = scroll.Offset;
        consoleHost.IsVisible = e.Item.Key == "console";
        playersHost.IsVisible = e.Item.Key == "players";
        mapsHost.IsVisible = e.Item.Key == "maps";
        if (mapsHost.IsVisible) _ = OpenMapsAsync();
        cfgHost.IsVisible = e.Item.Key == "cfg";
        if (cfgHost.IsVisible) _ = OpenCfgPageAsync();
        else cfgHost.Content = null;
        if (!consoleHost.IsVisible) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (closed) return;
            if (scroll is not null && !following) scroll.Offset = consoleOffset;
            Update();
            if (following) ApplyBottom();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private async Task OpenCfgPageAsync()
    {
        (Guid Instance, Guid Preset, Guid? Run) target;
        if (model.Server.Active && model.Server.Snapshot is { InstanceId: { } instance, Preset.Id: var preset })
            target = (instance, preset, model.Server.RunId);
        else if (model.Selected?.Entry.Definition is { } selected)
            target = (selected.Id, selected.SelectedPresetId, null);
        else
        {
            cfgHost.Content = new TextBlock { Text = "请先选择实例和预设。", Margin = new Thickness(20) };
            return;
        }
        var page = new Pages.PresetCfgPage { ConsoleTarget = (model, target.Instance, target.Preset, target.Run), ConsoleOwner = owner };
        cfgHost.Content = page;
        await page.LoadForConsoleAsync();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<Border>("PART_Root") is { } root)
            root.BorderThickness = default;
        detachChrome?.Invoke();
        detachChrome = null;
        if (e.NameScope.Find<LShapedFrostedChrome>("PART_ShellChrome") is not { } chrome) return;

        void UpdateWidth(object? sender, SizeChangedEventArgs args) => chrome.SidebarWidth = navigation.Bounds.Width;
        void UpdateMaterial()
        {
            if (owner.DataContext is ShellViewModel shell)
            {
                chrome.BlurRadius = shell.SidebarBlurRadius;
                chrome.TintOpacity = shell.SidebarTintOpacity;
            }
            else
            {
                chrome.ClearValue(LShapedFrostedChrome.BlurRadiusProperty);
                chrome.ClearValue(LShapedFrostedChrome.TintOpacityProperty);
            }
        }
        void MaterialChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName is null or "" or nameof(ShellViewModel.SidebarBlurRadius) or nameof(ShellViewModel.SidebarTintOpacity))
                UpdateMaterial();
        }
        ShellViewModel? observed = null;
        void OwnerContextChanged(object? sender, EventArgs args)
        {
            if (observed is not null) observed.PropertyChanged -= MaterialChanged;
            observed = owner.DataContext as ShellViewModel;
            if (observed is not null) observed.PropertyChanged += MaterialChanged;
            UpdateMaterial();
        }
        chrome.SidebarWidth = navigation.Bounds.Width;
        navigation.SizeChanged += UpdateWidth;
        owner.DataContextChanged += OwnerContextChanged;
        OwnerContextChanged(owner, EventArgs.Empty);
        detachChrome = () =>
        {
            navigation.SizeChanged -= UpdateWidth;
            owner.DataContextChanged -= OwnerContextChanged;
            if (observed is not null) observed.PropertyChanged -= MaterialChanged;
        };
    }

    /// <summary>Steam certificate acquisition for the active run; unknown means no evidence yet, not "ready".</summary>
    private void UpdateCertificateBadge()
    {
        var server = model.Server;
        var readiness = server.Snapshot?.NetworkReadiness;
        (string Text, BadgeTone Tone, LucideIconKind Icon)? next = null;
        if (server.Active && readiness is not null)
            next = readiness switch
            {
                { Authentication: SteamAuthenticationState.Ready } => ("证书就绪", BadgeTone.Success, LucideIconKind.CircleCheckBig),
                { Authentication: SteamAuthenticationState.Failed } => ("重试中", BadgeTone.Warning, LucideIconKind.RotateCw),
                { Configuration: SdrConfigurationState.Retrying } or { Delayed: true } => ("重试中", BadgeTone.Warning, LucideIconKind.RotateCw),
                { ClientCertificateRejected: true } => ("重试中", BadgeTone.Warning, LucideIconKind.RotateCw),
                _ => ("获取中", BadgeTone.Info, LucideIconKind.LoaderCircle)
            };
        certificateBadge.IsVisible = next is not null;
        if (next is not { } state || lastCertificateState == (state.Text, state.Tone, state.Icon)) return;
        lastCertificateState = (state.Text, state.Tone, state.Icon);
        certificateBadge.Content = state.Text;
        certificateBadge.Tone = state.Tone;
        // A retry/acquire is ongoing work, so it moves with Arc's own loader instead of a frozen glyph.
        if (state.Tone == BadgeTone.Success)
            certificateBadge.Icon = new LucideIcon { Kind = LucideIconKind.CircleCheckBig };
        else
        {
            var loader = new MorphLoader
            {
                Size = 12, IsDecorative = true, Status = MorphLoaderStatus.Loading,
                Variant = MorphLoaderVariant.Ring
            };
            ArcTokens.Bind(loader, MorphLoader.ForegroundProperty,
                state.Tone == BadgeTone.Warning ? ArcDesignTokenKind.Warning : ArcDesignTokenKind.AccentStrong);
            certificateBadge.Icon = loader;
        }
    }

    /// <summary>Short, single-line reason on the status badge; the full text stays in the log and detail line.</summary>
    private void UpdateStatusBadgeTip()
    {
        var snapshot = model.Server.Snapshot;
        string? tip = null;
        if (snapshot is { State: ServerState.Failed })
        {
            var reason = model.Server.DetailText;
            if (string.IsNullOrWhiteSpace(reason)) reason = snapshot.Code;
            tip = reason.ReplaceLineEndings(" ").Trim();
            if (tip.Length > 60) tip = tip[..60].TrimEnd() + "…";
        }
        if (lastStatusTip == tip) return;
        lastStatusTip = tip;
        if (tip is null) statusBadge.ClearValue(Tooltip.TipProperty);
        else statusBadge.SetValue(Tooltip.TipProperty, tip);
    }

    private void UpdateShellWidth()
    {
        var width = Bounds.Width > 0 ? Bounds.Width : Width;
        navigation.IsCollapsed = width < 900;
        mapBadge.IsVisible = width >= 900;
        playersBadge.IsVisible = width >= 1080;
        // The rail has no room for a label: it shows a trash icon that opens the same hold in a popover.
        StopHold.IsVisible = !navigation.IsCollapsed;
        StopIcon.IsVisible = navigation.IsCollapsed;
        if (navigation.IsCollapsed) StopPopover.IsOpen = false;
    }

    /// <summary>Stop is offered only while a server runs; the hold says so in its own label instead of a tooltip.</summary>
    private void UpdateStopAction()
    {
        var active = model.Server.Active;
        StopHold.IsEnabled = active;
        StopIcon.IsEnabled = active;
        StopHold.Label = active ? "长按停止服务器" : "服务器未运行";
        StopHoldCompact.Label = StopHold.Label;
        AutomationProperties.SetName(StopIcon, active ? "停止服务器" : "服务器未运行");
    }

    private void OpenStopPopover(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!model.Server.Active) return;
        StopPopover.ShowAt(StopIcon);
    }

    /// <summary>Hold confirmed: report progress through the toast stack, then stop the run that was current.</summary>
    private async void StopConfirmed(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        StopPopover.IsOpen = false;
        if (model.Server.RunId is not { } run || !model.Server.Active)
        {
            notifications.Show(new ToastOptions { Title = "没有可停止的服务器", Kind = ToastKind.Warning });
            return;
        }
        notifications.Show(new ToastOptions { Title = "正在停止服务器", Kind = ToastKind.Info });
        var stopped = await model.Server.StopAsync();
        if (closed || model.Server.RunId != run && model.Server.Active) return;
        notifications.Show(stopped
            ? new ToastOptions { Title = "已请求停止服务器", Kind = ToastKind.Success }
            : new ToastOptions { Title = "停服未提交", Description = model.Server.DetailText, Kind = ToastKind.Error });
        // Arc's hold keeps its done state (and the accent fill that goes with it) until it is reset; without this the
        // button stayed purple on "正在停止…" after the run had already stopped.
        StopHold.IsConfirmed = false;
        StopHoldCompact.IsConfirmed = false;
        UpdateStopAction();
    }

    private void UpdateShellHeader()
    {
        var server = model.Server;
        var instance = model.Instances.FirstOrDefault(i => i.Entry.Id == server.Snapshot?.InstanceId);
        var name = instance?.Entry.Definition?.Name;
        Title = string.IsNullOrWhiteSpace(name) ? "服务器控制台" : "服务器控制台 · " + name;
        var next = ServerBadgePresentation.For(server.State, server.Connected, server.Reconnecting);
        if (lastBadgeState != next)
        {
            lastBadgeState = next;
            statusBadge.Content = next.Item1;
            statusBadge.Tone = next.Item2;
            // Reconnecting is ongoing work: Arc's loader carries the motion instead of a frozen glyph.
            statusBadge.Icon = server.Reconnecting
                ? new MorphLoader { Size = 12, Variant = MorphLoaderVariant.Bars, Status = MorphLoaderStatus.Loading, IsDecorative = true }
                : new LucideIcon { Kind = next.Item3 };
        }
        mapBadge.Content = server.Active && server.State == ServerState.LoadingMap ? "加载地图…"
            : server.Active && server.Snapshot is { MapLoaded: true, MapHistorical: false, Map: { } map } ? map : "地图 -";
        UpdateMemoryBadge();
        mapBadge.Tone = server.Active && server.State == ServerState.LoadingMap ? BadgeTone.Info : BadgeTone.Neutral;
        // Frontend refreshes the actual run's roster while the log window is open; stale/failing queries stay unknown.
        var roster = server.LivePlayerRoster;
        playersBadge.Content = roster is not null ? roster.Humans + " 人在线" : "人数 -";
    }

    private readonly HashSet<Control> observedMemoryLegendItems = [];
    private Control? observedMemoryMeterBar;
    private string? memoryBarHoverKey;

    private void ReapplyMemoryMeterAfterOpen()
    {
        if (closed || model.Server.Snapshot?.MemoryUsedMiB is not { } used) return;
        var usedGiB = used / 1024d;
        // UsageMeter may create its popup template after the first snapshot update. Replaying the same stable segment
        // value after the popup is mounted makes Arc's amount, bar and legend animation layer consume that value.
        memoryUsedSegment.Value = 0;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (closed) return;
            memoryUsedSegment.Value = usedGiB;
            UpdateMemoryCaption();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void UpdateMemoryBadge()
    {
        var snapshot = model.Server.Snapshot;
        if (!model.Server.Active || snapshot?.MemoryAllocationMiB is not { } allocation)
        {
            memoryBadgeButton.IsVisible = false;
            memoryPopover.Close();
            return;
        }
        memoryBadgeButton.IsVisible = true;
        WireMemoryUsageInteractions();
        var allocationGiB = allocation / 1024d;
        if (snapshot.MemoryUsedMiB is not { } used)
        {
            var unknownLabel = $"内存 - / {allocationGiB:0.#} GiB";
            if (!Equals(memoryBadge.Content, unknownLabel)) memoryBadge.Content = unknownLabel;
            if (memoryBadge.Tone != BadgeTone.Neutral) memoryBadge.Tone = BadgeTone.Neutral;
            if (memoryUsageMeter.IsVisible) memoryUsageMeter.IsVisible = false;
            if (!memoryUnavailableText.IsVisible) memoryUnavailableText.IsVisible = true;
            return;
        }
        var usedGiB = used / 1024d;
        var label = $"内存 {usedGiB:0.#} / {allocationGiB:0.#} GiB";
        var tone = usedGiB >= allocationGiB ? BadgeTone.Danger : usedGiB >= allocationGiB * 0.8 ? BadgeTone.Warning : BadgeTone.Neutral;
        if (!Equals(memoryBadge.Content, label)) memoryBadge.Content = label;
        if (memoryBadge.Tone != tone) memoryBadge.Tone = tone;
        if (Math.Abs(memoryUsedSegment.Value - usedGiB) >= 0.05) memoryUsedSegment.Value = usedGiB;
        if (Math.Abs(memoryUsageMeter.Limit - allocationGiB) >= 0.05) memoryUsageMeter.Limit = allocationGiB;
        if (!memoryUsageMeter.IsVisible) memoryUsageMeter.IsVisible = true;
        if (memoryUnavailableText.IsVisible) memoryUnavailableText.IsVisible = false;
        UpdateMemoryCaption();
    }

    private void WireMemoryUsageInteractions()
    {
        foreach (var item in memoryUsageMeter.GetVisualDescendants().OfType<Control>()
                     .Where(control => control.GetType().Name == "UsageMeterLegendItem"))
        {
            if (!observedMemoryLegendItems.Add(item)) continue;
            item.PointerEntered += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryCaption);
            item.PointerExited += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryCaption);
            item.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryCaption);
            item.LostFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryCaption);
            item.PointerPressed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryCaption);
        }
        var bar = memoryUsageMeter.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.GetType().Name == "UsageMeterBar");
        if (bar is null || ReferenceEquals(bar, observedMemoryMeterBar)) return;
        observedMemoryMeterBar = bar;
        bar.PointerMoved += (_, e) =>
        {
            var total = model.Server.Snapshot?.MemoryAllocationMiB / 1024d ?? 0;
            var used = model.Server.Snapshot?.MemoryUsedMiB / 1024d ?? 0;
            memoryBarHoverKey = e.GetPosition(bar).X <= bar.Bounds.Width * (total <= 0 ? 0 : used / total) ? "used" : "free";
            UpdateMemoryCaption();
        };
        bar.PointerExited += (_, _) => { memoryBarHoverKey = null; UpdateMemoryCaption(); };
    }

    private void UpdateMemoryCaption()
    {
        var snapshot = model.Server.Snapshot;
        if (snapshot?.MemoryAllocationMiB is not { } allocation || snapshot.MemoryUsedMiB is not { } used) return;
        var totalGiB = allocation / 1024d;
        var usedGiB = used / 1024d;
        var activeIndex = memoryUsageMeter.GetVisualDescendants().OfType<Control>()
            .Where(control => control.GetType().Name == "UsageMeterLegendItem")
            .Select((item, index) => (item, index))
            .FirstOrDefault(pair => pair.item.IsFocused || pair.item.Classes.Contains(":pointerover") || pair.item.Classes.Contains(":checked"));
        var key = activeIndex.item is not null ? activeIndex.index == 0 ? "used" : "free" : memoryBarHoverKey;
        var caption = key switch
        {
            "used" => $"GiB 系统已用 · 占总内存 {usedGiB / totalGiB * 100:0}%",
            "free" => $"GiB 可用内存 · 占总内存 {(totalGiB - usedGiB) / totalGiB * 100:0}%",
            _ => $"GiB / {totalGiB:0.#} GiB 已用"
        };
        var target = memoryUsageMeter.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.Name == "PART_Caption");
        SetMemoryText(target, caption);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with a stable Text property.")]
    private static void SetMemoryText(Control? control, string text)
    {
        if (control is null) return;
        var type = control.GetType();
        var property = type.GetProperty("Text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (string.Equals(property?.GetValue(control) as string, text, StringComparison.Ordinal)) return;
        property?.SetValue(control, text);
    }
}

using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HCSL.Host.ViewModels;
using HCSL.Infrastructure.Storage;
using HCSL.Frontend;
using TKCode.Arc;
using TKCode.Arc.Motion;

namespace HCSL.Host.Views.Pages;

public partial class SettingsPage : UserControl
{
    private readonly (string Key, Control Heading)[] sections;

    private (string Key, double Offset)? navigationTarget;
    private string? pendingSectionKey;
    private readonly MotionValue<double> sectionScrollMotion;
    private double? animatedScrollOffset;
    public string ActiveSection { get; private set; } = "appearance";
    public event Action<string>? ActiveSectionChanged;

    private bool syncingPreviewScroll;
    private DispatcherTimer? memoryUsageTimer;
    public SettingsPage()
    {
        InitializeComponent();
        LogFontPreviewScroll.ScrollChanged += (_, _) => SyncPreviewScrollBar();
        LogFontPreviewScroll.LayoutUpdated += (_, _) => SyncPreviewScrollBar();
        LogFontPreviewScrollBar.PropertyChanged += (_, e) =>
        {
            if (e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty || syncingPreviewScroll) return;
            LogFontPreviewScroll.Offset = new Vector(LogFontPreviewScrollBar.Value, LogFontPreviewScroll.Offset.Y);
        };
        SettingsContent.LayoutUpdated += (_, _) =>
        {
            HideSliderBubbles();
            if (pendingSectionKey is { } key) TryShowSection(key);
        };
        LogFontSelector.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e.GetPosition(LogFontSelector).X >= LogFontSelector.Bounds.Width - 36)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => LogFontSelector.IsOpen = true);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        LogFontSelector.TemplateApplied += (_, _) =>
        {
            var chevron = LogFontSelector.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
                string.Equals(control.Name, "PART_Chevron", StringComparison.Ordinal));
            chevron?.AddHandler(InputElement.PointerPressedEvent, (_, _) =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => LogFontSelector.IsOpen = true),
                RoutingStrategies.Tunnel, handledEventsToo: true);
        };
        LogFontSelector.LostFocus += (_, _) =>
        {
            if (Model is { } model)
            {
                model.RestoreDefaultLogFontFamily();
            }
        };
        // The destination is measured after layout and a new click must retarget the running spring.
        // Arc owns scheduling and Reduced/Off behavior; a theme transition cannot coordinate scroll cancellation.
        sectionScrollMotion = new MotionValue<double>(this, SettingsScrollViewer.Offset.Y, MotionVectors.Double);
        sectionScrollMotion.Changed += offset =>
        {
            animatedScrollOffset = Math.Clamp(offset,
                0, Math.Max(0, SettingsScrollViewer.Extent.Height - SettingsScrollViewer.Viewport.Height));
            SettingsScrollViewer.Offset = new Vector(0, animatedScrollOffset.Value);
        };
        sections = [("appearance", AppearanceHeading), ("server", ServerHeading), ("storage", StorageHeading), ("logs", LogCacheHeading), ("downloads", DownloadsHeading), ("about", AboutHeading)];
        PortableModeSwitch.PropertyChanged += (_, e) =>
        {
            if (e.Property == TKCode.Arc.Switch.IsCheckedProperty)
                PortableModeChanged();
        };
        SettingsScrollViewer.ScrollChanged += (_, _) =>
        {
            var currentOffset = SettingsScrollViewer.Offset.Y;
            if (animatedScrollOffset is { } expected && Math.Abs(currentOffset - expected) < 0.5)
                animatedScrollOffset = null;
            else
            {
                animatedScrollOffset = null;
                navigationTarget = null;
                sectionScrollMotion.Jump(currentOffset);
            }
            RefreshNavigation();
        };
        Loaded += (_, _) =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(HideSliderBubbles);
            if (IsVisible) StartMemoryUsageTimer();
        };
        Unloaded += (_, _) => memoryUsageTimer?.Stop();
        PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            if (IsVisible) StartMemoryUsageTimer(); else memoryUsageTimer?.Stop();
        };
        foreach (var slider in this.GetVisualDescendants().OfType<TKCode.Arc.Slider>())
        {
            slider.TemplateApplied += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(HideSliderBubbles);
            slider.AddHandler(InputElement.PointerPressedEvent, (_, _) => HideSliderBubbles(), RoutingStrategies.Tunnel);
            slider.AddHandler(InputElement.PointerPressedEvent, (_, _) => HideSliderBubbles(), RoutingStrategies.Bubble, handledEventsToo: true);
            slider.GotFocus += (_, _) => HideSliderBubbles();
        }
    }

    private void StartMemoryUsageTimer()
    {
        if (memoryUsageTimer is null)
        {
            memoryUsageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            memoryUsageTimer.Tick += (_, _) =>
            {
                Model?.RefreshSystemMemoryUsage();
                UpdateMemoryMeterText();
            };
        }
        Model?.RefreshSystemMemoryUsage();
        UpdateMemoryMeterText();
        if (!memoryUsageTimer.IsEnabled) memoryUsageTimer.Start();
    }

    private readonly HashSet<Control> observedSliderBubbles = [];
    private void HideSliderBubbles()
    {
        foreach (var bubble in this.GetVisualDescendants().OfType<Control>()
                     .Where(control => control.GetType().FullName == "TKCode.Arc.SliderBubble"))
        {
            if (observedSliderBubbles.Add(bubble))
                bubble.PropertyChanged += (_, e) =>
                {
                    if (e.Property == Visual.IsVisibleProperty && bubble.IsVisible) bubble.IsVisible = false;
                };
            if (bubble.IsVisible) bubble.IsVisible = false;
        }
        UpdateMemoryMeterText();
    }

    private readonly HashSet<Control> overriddenMemoryBadges = [];
    private readonly HashSet<Control> observedMemoryMeterBars = [];
    private readonly HashSet<Control> observedMemoryLegendItems = [];
    private readonly Dictionary<Control, string> memoryBarHoverKeys = [];
    private void UpdateMemoryMeterText()
    {
        if (Model is not { } model) return;
        foreach (var meter in this.GetVisualDescendants().OfType<TKCode.Arc.UsageMeter>())
        {
            var badgeText = meter.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(control => control.Name == "PART_BadgeText");
            SetUsageMeterBadgeText(badgeText, model.IsMemoryAllocationOverAvailable ? model.MemoryAllocationBadgeLabel : null);
            WireMemoryMeterBar(meter, model);
            WireMemoryLegendItems(meter);
            var captionText = meter.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(control => control.Name == "PART_Caption");
            var activeLegend = GetActiveUsageLegendIndex(meter);
            var activeKey = activeLegend switch
            {
                0 => "used",
                1 => "free",
                _ => meter.GetVisualDescendants().OfType<Control>()
                    .Select(bar => memoryBarHoverKeys.TryGetValue(bar, out var key) ? key : null)
                    .FirstOrDefault(key => key is not null)
            };
            var caption = activeKey switch
            {
                "used" => $"GiB 系统已用 · 占总内存 {model.SystemMemoryUsedGiB / model.SystemMemoryTotalGiB * 100:0}%",
                "free" => $"GiB 可用内存 · 占总内存 {model.SystemMemoryAvailableGiB / model.SystemMemoryTotalGiB * 100:0}%",
                _ => $"GiB / {model.SystemMemoryTotalGiB:0.#} GiB 已用"
            };
            SetUsageMeterText(captionText, caption);
        }
    }

    private void WireMemoryMeterBar(Control meter, ShellViewModel model)
    {
        var bar = meter.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.GetType().Name == "UsageMeterBar");
        if (bar is null || !observedMemoryMeterBars.Add(bar)) return;
        bar.PointerMoved += (_, e) =>
        {
            var total = model.SystemMemoryTotalGiB;
            var usedShare = total <= 0 ? 0 : model.SystemMemoryUsedGiB / total;
            memoryBarHoverKeys[bar] = e.GetPosition(bar).X <= bar.Bounds.Width * usedShare ? "used" : "free";
            UpdateMemoryMeterText();
        };
        bar.PointerExited += (_, _) =>
        {
            memoryBarHoverKeys.Remove(bar);
            UpdateMemoryMeterText();
        };
    }

    private void WireMemoryLegendItems(Control meter)
    {
        foreach (var item in meter.GetVisualDescendants().OfType<Control>()
                     .Where(control => control.GetType().Name == "UsageMeterLegendItem"))
        {
            if (!observedMemoryLegendItems.Add(item)) continue;
            item.PointerEntered += (_, _) => Dispatcher.UIThread.Post(UpdateMemoryMeterText);
            item.PointerExited += (_, _) => Dispatcher.UIThread.Post(UpdateMemoryMeterText);
            item.GotFocus += (_, _) => Dispatcher.UIThread.Post(UpdateMemoryMeterText);
            item.LostFocus += (_, _) => Dispatcher.UIThread.Post(UpdateMemoryMeterText);
            item.PointerPressed += (_, _) => Dispatcher.UIThread.Post(UpdateMemoryMeterText);
        }
    }

    private static int? GetActiveUsageLegendIndex(Control meter)
    {
        var items = meter.GetVisualDescendants().OfType<Control>()
            .Where(control => control.GetType().Name == "UsageMeterLegendItem")
            .ToArray();
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index];
            if (item.IsFocused || item.Classes.Contains(":pointerover") || item.Classes.Contains(":checked")) return index;
        }
        return null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with stable Text properties.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with stable TextProperty fields.")]
    private void SetUsageMeterBadgeText(Control? control, string? text)
    {
        if (control is null) return;
        var type = control.GetType();
        var property = type.GetProperty("Text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        var current = property?.GetValue(control) as string;
        if (!string.IsNullOrEmpty(text))
        {
            if (string.Equals(current, text, StringComparison.Ordinal)) return;
            overriddenMemoryBadges.Add(control);
            SetUsageMeterText(control, text);
            return;
        }
        if (overriddenMemoryBadges.Remove(control))
            ClearUsageMeterText(control);
    }

    private static bool HasActiveUsageLegend(Control meter)
    {
        return meter.GetVisualDescendants().OfType<Control>().Any(control =>
            control.GetType().Name == "UsageMeterLegendItem" &&
            (control.IsFocused || control.Classes.Contains(":pointerover") || control.Classes.Contains(":checked")));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with stable Text properties.")]
    private static string? GetUsageMeterText(Control? control)
    {
        if (control is null) return null;
        var property = control.GetType().GetProperty("Text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        return property?.GetValue(control) as string;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with stable TextProperty fields.")]
    private static void ClearUsageMeterText(Control? control)
    {
        if (control is null) return;
        var avaloniaProperty = control.GetType().GetField("TextProperty", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as AvaloniaProperty;
        if (avaloniaProperty is not null) control.ClearValue(avaloniaProperty);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Arc UsageMeter template parts are published controls with stable Text properties and TextProperty fields.")]
    private static void SetUsageMeterText(Control? control, string? text)
    {
        if (control is null) return;
        var type = control.GetType();
        var property = type.GetProperty("Text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        var current = property?.GetValue(control) as string;
        if (string.Equals(current, text, StringComparison.Ordinal)) return;
        var avaloniaProperty = type.GetField("TextProperty", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as AvaloniaProperty;
        if (string.IsNullOrEmpty(text) && avaloniaProperty is not null)
            control.ClearValue(avaloniaProperty);
        else
            property?.SetValue(control, text);
    }

    private void SyncPreviewScrollBar()
    {
        syncingPreviewScroll = true;
        var maximum = Math.Max(0, LogFontPreviewScroll.Extent.Width - LogFontPreviewScroll.Viewport.Width);
        LogFontPreviewScrollBar.Maximum = maximum;
        LogFontPreviewScrollBar.ViewportSize = LogFontPreviewScroll.Viewport.Width;
        LogFontPreviewScrollBar.Value = Math.Clamp(LogFontPreviewScroll.Offset.X, 0, maximum);
        LogFontPreviewScrollBar.IsVisible = maximum > 0.5;
        syncingPreviewScroll = false;
    }

    public void RefreshNavigation()
    {
        if (SettingsScrollViewer.Viewport.Height <= 0) return;
        // A short final section shares the bottom offset with the section above it.
        if (navigationTarget is { } target)
        {
            SetActiveSection(target.Key);
            return;
        }
        var anchors = sections
            .Select(section => (section.Key, Position: section.Heading.TranslatePoint(default, SettingsContent)))
            .Where(section => section.Position is not null)
            .Select(section => (section.Key, Y: section.Position!.Value.Y))
            .ToArray();
        if (anchors.Length == 0) return;
        var maxOffset = Math.Max(0, SettingsScrollViewer.Extent.Height - SettingsScrollViewer.Viewport.Height);
        var progress = maxOffset <= 0.5 ? 0 : Math.Clamp(SettingsScrollViewer.Offset.Y / maxOffset, 0, 1);
        var sectionSpan = Math.Max(0, anchors[^1].Y - anchors[0].Y);
        var referenceY = anchors[0].Y + sectionSpan * Math.Max(0, progress - 0.12);
        var active = progress >= 1 - 0.005 ? anchors[^1].Key : anchors[0].Key;
        foreach (var anchor in anchors)
        {
            if (anchor.Y > referenceY + 0.5) continue;
            if (progress < 1 - 0.005) active = anchor.Key;
        }
        SetActiveSection(active);
    }

    private void SetActiveSection(string key)
    {
        if (key == ActiveSection) return;
        ActiveSection = key;
        ActiveSectionChanged?.Invoke(key);
    }

    public void ShowSection(string key)
    {
        if (sections.All(section => section.Key != key)) return;
        pendingSectionKey = key;
        Dispatcher.UIThread.Post(() => TryShowSection(key), DispatcherPriority.Loaded);
    }

    private void TryShowSection(string key)
    {
        if (pendingSectionKey != key) return;
        var section = sections.FirstOrDefault(section => section.Key == key);
        if (section.Heading is not { } heading || heading.TranslatePoint(default, SettingsContent) is not { } position)
            return;
        pendingSectionKey = null;
        var offset = Math.Min(position.Y, Math.Max(0, SettingsScrollViewer.Extent.Height - SettingsScrollViewer.Viewport.Height));
        navigationTarget = (section.Key, offset);
        SetActiveSection(section.Key);
        _ = sectionScrollMotion.AnimateTo(offset, MotionSpec.Spring(ArcSpring.Quick));
    }

    public void ShowDownloadSettings() => ShowSection("downloads");
    private ShellViewModel? Model => DataContext as ShellViewModel;

    private UserSettingsSession? settings;
    private bool refreshingStorage;

    internal void AttachSettings(UserSettingsSession session)
    {
        settings = session;
        session.Changed += RefreshStorage;
        RefreshStorage();
        Unloaded += (_, _) => session.Changed -= RefreshStorage;
    }

    private void RefreshStorage()
    {
        refreshingStorage = true;
        PortableModeSwitch.IsChecked = settings?.PortableRequested == true;
        var profile = settings?.Pending ?? settings?.Current;
        DefaultWorkspacePath.Text = profile?.DataRoot ?? "-";
        DefaultLibraryPath.Text = profile?.LibraryRoot ?? "-";
        LogDirectoryPath.Text = profile?.DiagnosticsDirectory ?? "-";
        CacheDirectoryPath.Text = profile?.CacheDirectory ?? "-";
        refreshingStorage = false;
    }

    private async void OpenDefaultWorkspace(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window && settings is { } session)
            try { await new LocalDirectoryOpener().OpenAsync((session.Pending ?? session.Current).DataRoot); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { window.ShowInstanceNotification("无法打开目录", error.Message); }
    }

    private void PortableModeChanged()
    {
        if (refreshingStorage || settings is not { } session) return;
        var targetMode = PortableModeSwitch.IsChecked == true ? UserSettingsMode.Portable : UserSettingsMode.Standard;
        if ((targetMode == UserSettingsMode.Portable) == session.PortableRequested) return;
        if (Model is { } model && (!model.SteamCmd.Connected || !model.SteamCmd.CanEdit || model.Servers.Busy || model.Servers.Server.Active ||
            !model.Servers.Server.Connected || model.Servers.Server.State == HCSL.Core.ServerState.RecoveryRequired || model.Servers.DownloadsInProgress))
        {
            RefreshStorage();
            (TopLevel.GetTopLevel(this) as MainWindow)?.ShowInstanceNotification("暂时不能切换存储模式", "请先停止服务器、完成下载并确认宿主已连接。", ToastKind.Warning);
            return;
        }
        try
        {
            session.RequestMode(targetMode);
            if (TopLevel.GetTopLevel(this) is MainWindow window)
                window.ShowInstanceNotification("存储模式已保存", "重启应用后生效，原目录中的数据保留。", ToastKind.Success);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            RefreshStorage();
            if (TopLevel.GetTopLevel(this) is MainWindow window) window.ShowInstanceNotification("无法切换存储模式", error.Message);
        }
    }

    private async void OpenDefaultLibrary(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window && settings is { } session)
            try { await new LocalDirectoryOpener().OpenAsync((session.Pending ?? session.Current).LibraryRoot); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { window.ShowInstanceNotification("无法打开目录", error.Message); }
    }

    private async void OpenLogDirectory(object? sender, RoutedEventArgs e) => await OpenManagedDirectoryAsync(profile => profile.DiagnosticsDirectory);
    private async void OpenCacheDirectory(object? sender, RoutedEventArgs e) => await OpenManagedDirectoryAsync(profile => profile.CacheDirectory);
    private async Task OpenManagedDirectoryAsync(Func<UserSettingsProfile, string> path)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window || settings is not { } session) return;
        try
        {
            var directory = path(session.Pending ?? session.Current);
            Directory.CreateDirectory(directory);
            await new LocalDirectoryOpener().OpenAsync(directory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        { window.ShowInstanceNotification("无法打开目录", error.Message); }
    }

    private void ResetSetting(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model || (sender as TKCode.Arc.Button)?.Tag is not string key) return;
        if (key is "library" or "executable" or "login-timeout" or "install-timeout" or "memory" && !model.SteamCmd.CanEdit) return;
        switch (key)
        {
            case "theme": model.SelectedTheme = "跟随系统"; break;
            case "accent": model.SelectedAccent = "violet"; break;
            case "opacity": model.BackgroundOpacityPercent = 100; break;
            case "tint": model.SidebarTintPercent = 72; break;
            case "blur": model.SidebarBlurRadius = 18; break;
            case "memory": model.MemoryAllocationMiB = HCSL.Core.ServerMemoryPolicy.DefaultAllocationMiB; break;
            case "exit-action": model.ExitPromptAction = "prompt"; break;
            case "log-font": model.LogFontFamily = HCSL.UI.Shared.Services.MonospaceFont.PreferredFamilyName; break;
            case "log-size": model.LogFontSize = 14; break;
            case "log-retention": model.LogCacheRetentionDays = 30; break;
            case "log-size-limit": model.LogCacheMaxMiB = 512; break;
            case "library": model.ContentLibraryRoot = model.DefaultContentLibraryRoot; break;
            case "executable": model.SteamCmd.ExecutablePath = ""; break;
            case "login-timeout": model.SteamCmd.TimeoutSeconds = "600"; break;
            case "install-timeout": model.SteamCmd.InstallTimeoutSeconds = "21600"; break;
        }
    }

    private async void ChooseLibrary(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window || Model is not { SteamCmd.CanEdit: true } model) return;
        try
        {
            var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                { Title = "选择内容库文件夹", AllowMultiple = false });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path && model.SteamCmd.CanEdit)
                model.ContentLibraryRoot = path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        { window.ShowInstanceNotification("无法选择文件夹", error.Message); }
    }

    private async void ChooseExecutable(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window || Model is not { SteamCmd.CanEdit: true } model) return;
        try
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 SteamCMD 可执行文件", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("SteamCMD") { Patterns = ["*.exe", "steamcmd", "steamcmd.sh"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path && model.SteamCmd.CanEdit)
                model.SteamCmd.ExecutablePath = path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        { window.ShowInstanceNotification("无法选择 SteamCMD", error.Message); }
    }

    internal void UpdateBackgroundReset(bool hasCustomImage) => BackgroundResetPresence.IsPresent = hasCustomImage;

    private async void ChooseBackground(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window) return;
        try
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择窗口背景", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("背景图片")
                { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }]
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            window.SetBackground(stream);
        }
        catch (Exception)
        {
            window.ShowInstanceNotification("无法读取图片", "请选择有效的 PNG 或 JPEG 文件。");
        }
    }

    private void ResetBackground(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window) window.ResetBackground();
    }
}

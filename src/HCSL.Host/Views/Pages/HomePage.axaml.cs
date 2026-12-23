using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Avalonia.Threading;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.ViewModels;

namespace HCSL.Host.Views.Pages;

/// <summary>Home projections over existing instance/preset/map-pool use cases.</summary>
public partial class HomePage : UserControl
{
    private HostServerController? model;
    private bool updating, editing, reading, hasCollection;
    private string? lastFeedbackToast;
    private bool poolNoticeToastShown;
    private (Guid Instance, Guid Preset, long Revision)? loaded;
    private ServerMapTarget[] maps = [];
    private string? failure, configurationFailure;
    private int generation;
    private MainWindow? Owner => TopLevel.GetTopLevel(this) as MainWindow;
    private PresetDefinition? CurrentPreset => model?.Selected?.Entry.Presets
        .FirstOrDefault(p => p.Id == model.Selected.Entry.Definition?.SelectedPresetId);

    internal bool CanLaunchSelected { get; private set; }
    internal event Action? LaunchAvailabilityChanged;

    public HomePage()
    {
        InitializeComponent();
        // Arc 1.1.0 documents MenuMinWidth but exposes its setter as non-public. Keep the closed fields compact
        // while widening only the opened selector menus until the package exposes the setter normally.
        var menuMinWidth = typeof(TKCode.Arc.Select).GetProperty("MenuMinWidth",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        menuMinWidth?.SetValue(InstancePicker, 220d);
        menuMinWidth?.SetValue(PresetPicker, 220d);
        menuMinWidth?.SetValue(MapPicker, 220d);
        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && IsVisible) { loaded = null; Update(); } };
        // Arc 1.1.0 measures the action using PART_Row.Margin, not Button.Padding.
        // Forward the dynamic Arc padding preset without imposing a minimum width.
        LaunchButton.Loaded += (_, _) =>
        {
            var row = LaunchButton.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "PART_Row");
            row.Bind(MarginProperty, LaunchButton.GetObservable(PaddingProperty));
            row.HorizontalAlignment = LaunchButton.IsExpanded ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        };
        LaunchButton.PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == "IsExpanded" &&
                LaunchButton.GetVisualDescendants().OfType<StackPanel>().FirstOrDefault(p => p.Name == "PART_Row") is { } row)
                row.HorizontalAlignment = LaunchButton.IsExpanded ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        };
        ConfigurationPopover.Closed += (_, _) =>
            InstancePicker.IsOpen = PresetPicker.IsOpen = MapPicker.IsOpen = false;
        InstancePicker.TextSelector = value => (value as HostInstanceItem)?.Entry.Definition?.Name ?? value?.ToString();
        PresetPicker.TextSelector = value => (value as PresetDefinition)?.Name;
        MapPicker.TextSelector = value => value is ServerMapTarget map ? ServerMapRules.Label(map) : null;
        DataContextChanged += (_, _) => Subscribe();
        AttachedToVisualTree += (_, _) => Subscribe();
        DetachedFromVisualTree += (_, _) =>
        {
            if (model is not null) model.PropertyChanged -= Changed;
            ConfigurationPopover.IsOpen = false;
            model = null; generation++; loaded = null;
        };
        InstancePicker.SelectionChanged += (_, _) =>
        {
            if (!updating && !editing && model is { } m)
            {
                if (InstancePicker.SelectedItem is HostInstanceItem item && DataContext is ShellViewModel shell)
                    shell.SelectStartupInstance(item);
                Update();
            }
        };
        PresetPicker.SelectionChanged += async (_, _) =>
        {
            if (!updating && PresetPicker.SelectedItem is PresetDefinition preset)
                await SelectPresetAsync(preset);
        };
        MapPicker.SelectionChanged += async (_, _) =>
        {
            if (!updating && MapPicker.SelectedItem is ServerMapTarget map)
                await SelectMapAsync(map);
        };
    }

    private void Subscribe()
    {
        if (model is not null) model.PropertyChanged -= Changed;
        model = (DataContext as ShellViewModel)?.Servers;
        if (model is not null) model.PropertyChanged += Changed;
        loaded = null; generation++;
        Update();
    }
    private void Changed(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(Update);
    private void Update()
    {
        if (model is not { } m) return;
        if (IsEffectivelyVisible && m.CanSelectInstance && DataContext is ShellViewModel { IsHome: true } shell &&
            shell.StartupInstanceId is { } startup && m.Selected?.Entry.Id != startup &&
            m.Instances.FirstOrDefault(i => i.Entry.Id == startup) is { } startupItem)
            m.Selected = startupItem;
        var instance = m.Selected?.Entry.Definition;
        var preset = CurrentPreset;
        var hasInstance = instance is not null;
        var selectable = !editing && !reading && !m.Busy && !m.Server.Busy;
        var writable = m.CanMutate && selectable;
        if (m.CanMutate) configurationFailure = null;
        updating = true;
        try
        {
            InstancePicker.ItemsSource = m.Instances;
            InstancePicker.SelectedItem = m.Selected;
            PresetPicker.ItemsSource = m.Selected?.Entry.Presets;
            PresetPicker.SelectedItem = preset;
            MapPicker.ItemsSource = maps;
            MapPicker.SelectedItem = maps.FirstOrDefault(x => x.Kind == preset?.MapKind && x.Value == preset.Map);
            InstancePicker.IsVisible = PresetPicker.IsVisible = VacSwitch.IsVisible = hasInstance;
            ConfigurationButton.IsEnabled = hasInstance;
            ConfigurationButton.IsDisabled = !hasInstance;
            if (!hasInstance) ConfigurationPopover.IsOpen = false;
            InstanceRow.IsVisible = PresetRow.IsVisible = hasInstance;
            InstancePicker.IsEnabled = selectable && m.CanSelectInstance;
            PresetPicker.IsEnabled = MapPicker.IsEnabled = selectable;
            MapRow.IsVisible = MapPicker.IsVisible = hasInstance && maps.Length > 0;
            MapPicker.IsEnabled = selectable && failure is null;
            PoolButton.IsVisible = hasInstance && preset is not null && instance is not null && !reading
                && loaded == (instance.Id, preset.Id, preset.Revision)
                && failure is null && maps.Length == 0 && !hasCollection;
            PoolButton.IsEnabled = selectable && PoolButton.IsVisible;
            RetryButton.IsVisible = hasInstance && failure is not null;
            RetryButton.IsEnabled = !m.Busy && !reading;
            var canLaunch = instance is not null && writable && !m.DownloadsInProgress && preset is not null &&
                loaded == (instance.Id, preset.Id, preset.Revision) && failure is null && maps.Any(x => x.Kind == preset.MapKind && x.Value == preset.Map) && m.Server.CanStart;
            LaunchButton.IsDisabled = hasInstance && !canLaunch;
            if (CanLaunchSelected != canLaunch)
            {
                CanLaunchSelected = canLaunch;
                LaunchAvailabilityChanged?.Invoke();
            }
            LaunchButton.Label = !hasInstance ? "实例列表" : m.Server.Active ? "服务器运行中" : reading ? "读取地图池…" : "启动服务器";
            LaunchButton.Icon = hasInstance ? TKCode.Arc.ArcIcons.Play : TKCode.Arc.ArcIcons.List;
        }
        finally { updating = false; }
        NotifyHomeState(hasInstance, hasCollection, failure ?? configurationFailure ?? (m.Error.Length > 0 ? m.Error : null));
        if (IsEffectivelyVisible && DataContext is ShellViewModel { IsHome: true } && instance is not null && preset is not null &&
            m.Server.Connected && !m.Busy && !reading && !editing)
        {
            var key = (instance.Id, preset.Id, preset.Revision);
            if (loaded != key) _ = BeginPoolReadAsync();
        }
    }

    private Task? poolRead;

    internal void InvalidateLaunchPool()
    {
        loaded = null;
        generation++;
        Update();
    }

    internal async Task<string?> PrepareLaunchAsync()
    {
        if (model is null && DataContext is ShellViewModel) Subscribe();
        if (model?.Selected?.Entry.Definition is not { } instance || CurrentPreset is not { } preset)
            return "请先选择实例和预设。";
        var key = (instance.Id, preset.Id, preset.Revision);
        if (poolRead is { IsCompleted: false } pending) await pending;
        if (model?.Selected?.Entry.Definition is not { } current || current.Id != instance.Id || CurrentPreset?.Revision != preset.Revision || CurrentPreset?.Id != preset.Id)
            return "实例或预设已切换，请重试。";
        var hasStartupMap = maps.Any(x => x.Kind == preset.MapKind && x.Value == preset.Map);
        if (loaded != key || failure is not null || !hasStartupMap) await BeginPoolReadAsync();
        return CanLaunchSelected ? null : failure ?? "当前启动地图不可用或实例正忙，请检查预设后重试。";
    }

    private Task BeginPoolReadAsync() => reading ? poolRead ?? Task.CompletedTask : poolRead = ReadPoolAsync();

    private async Task ReadPoolAsync()
    {
        if (reading || model is not { } m || m.Selected?.Entry.Definition is not { } instance || CurrentPreset is not { } preset) return;
        var ticket = ++generation;
        loaded = (instance.Id, preset.Id, preset.Revision);
        reading = true; maps = []; failure = null; hasCollection = false; Update();
        try
        {
            var library = await m.MapPoolsAsync(new(MapPoolLibraryAction.List, instance.Id));
            var poolMaps = library.Library.PoolOf(preset.Id)?.Maps
                ?? (await m.MapPoolAsync(new(MapPoolAction.Read, instance.Id, preset.Id))).Pool.Maps;
            if (ticket == generation && m.Selected?.Entry.Id == instance.Id && CurrentPreset?.Id == preset.Id)
            {
                hasCollection = poolMaps.Any(x => x.Kind == ServerMapKind.WorkshopCollection);
                maps = poolMaps.Where(x => x.Kind != ServerMapKind.WorkshopCollection).ToArray();
                // A client install is not a managed map catalog. An empty pool can still display the preset's startup map.
                if (poolMaps.Length == 0 && instance.ClientExecutable is not null && preset.MapKind == ServerMapKind.Standard)
                    maps = [new(ServerMapKind.Standard, preset.Map)];
            }
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException)
        { if (ticket == generation) failure = e.Message; }
        finally { reading = false; Update(); }
    }

    private async Task SelectPresetAsync(PresetDefinition preset)
    {
        if (editing || model is not { } m || Owner is not { } owner ||
            m.Selected?.Entry.Definition is not { } instance || preset.Id == instance.SelectedPresetId) return;
        if (!CanChangeConfiguration(m)) return;
        ConfigurationPopover.IsOpen = false;
        editing = true; Update();
        try
        {
            if (await owner.ChooseAsync("选择配置预设", $"选择“{preset.Name}”？下次启动生效，不会立即换图。", "取消", "选择") == 1
                && m.Selected?.Entry.Id == instance.Id)
            {
                if (!await m.SelectPresetAsync(instance.Id, instance.Revision, preset.Id)) failure = m.Error;
                else { loaded = null; maps = []; }
            }
        }
        finally { editing = false; Update(); }
    }
    private async Task SelectMapAsync(ServerMapTarget map)
    {
        if (editing || model is not { } m || Owner is not { } owner ||
            m.Selected?.Entry.Definition is not { } instance || CurrentPreset is not { } preset ||
            (preset.MapKind == map.Kind && preset.Map == map.Value)) return;
        if (!CanChangeConfiguration(m)) return;
        ConfigurationPopover.IsOpen = false;
        editing = true; Update();
        try
        {
            if (await owner.ChooseAsync("选择启动地图", $"保存启动地图为“{ServerMapRules.Label(map)}”？下次启动生效。", "取消", "保存") == 1
                && m.Selected?.Entry.Id == instance.Id && CurrentPreset?.Id == preset.Id)
            {
                if (!await m.UpdatePresetAsync(instance.Id, instance.Revision, preset with { MapKind = map.Kind, Map = map.Value })) failure = m.Error;
                else loaded = null;
            }
        }
        finally { editing = false; Update(); }
    }
    private bool CanChangeConfiguration(HostServerController controller)
    {
        configurationFailure = null;
        if (controller.CanMutate) return true;
        configurationFailure = "当前无法保存启动配置；请连接宿主、停止服务器并完成正在进行的操作或恢复。";
        Update();
        return false;
    }
    private void NotifyHomeState(bool hasInstance, bool hasCollection, string? feedback)
    {
        if (feedback is { Length: > 0 })
        {
            var key = "error\n" + feedback;
            if (Owner is { } notificationWindow && lastFeedbackToast != key)
            {
                lastFeedbackToast = key;
                notificationWindow.ShowInstanceNotification("操作未完成", feedback);
            }
        }
        else lastFeedbackToast = null;

        if (!hasInstance || !hasCollection)
        {
            poolNoticeToastShown = false;
            return;
        }
        if (poolNoticeToastShown || Owner is not { } poolNotificationWindow) return;
        poolNoticeToastShown = true;
        poolNotificationWindow.ShowInstanceNotification("地图池包含工坊合集",
            "合集不是单张启动地图；请在实例管理中配置合集启动。", TKCode.Arc.ToastKind.Info);
    }

    private void ToggleConfiguration(object? sender, RoutedEventArgs e)
    {
        if (ConfigurationButton.IsDisabled) return;
        if (ConfigurationPopover.IsOpen) ConfigurationPopover.IsOpen = false;
        else ConfigurationPopover.ShowAt(LaunchAnchor);
    }
    private async void Launch(object? sender, RoutedEventArgs e)
    {
        if (model is null || LaunchButton.IsDisabled) return;
        if (model.Selected?.Entry.Definition is null)
        {
            (DataContext as ShellViewModel)?.NavigateCommand.Execute("instances");
            return;
        }
        if (Owner is { } owner)
        {
            ConfigurationPopover.IsOpen = false;
            await owner.StartHomeServerAsync();
        }
    }
    private void ManagePool(object? sender, RoutedEventArgs e)
    {
        if (!PoolButton.IsEnabled) return;
        ConfigurationPopover.IsOpen = false;
        (DataContext as ShellViewModel)?.OpenInstanceSection("pools");
    }
    private async void RetryPool(object? sender, RoutedEventArgs e) => await BeginPoolReadAsync();
}

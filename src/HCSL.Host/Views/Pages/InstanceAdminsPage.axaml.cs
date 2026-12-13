using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.ViewModels;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;

namespace HCSL.Host.Views.Pages;

/// <summary>管理员: authorization only. The online roster stays in the console window.</summary>
public partial class InstanceAdminsPage : UserControl
{
    public sealed record AdminRow(AdminEntry Entry)
    {
        public string DisplayName => Entry.DisplayName ?? "—";
        public string SteamId => Entry.SteamId64;
        public string Groups => Entry.Groups.Length == 0 ? "—" : string.Join("、", Entry.Groups);
        public bool CanEdit => Entry.SteamId64.Length == 17;
    }

    private HostServerController? subscribed;
    private bool operating, loaded, loading, reloadAfterLoad;
    private string? query;
    private CancellationTokenSource? searchDelay;
    private AdminListSnapshot? snapshot;
    private HostServerController? Model => (DataContext as ShellViewModel)?.Servers;
    private MainWindow? Owner => TopLevel.GetTopLevel(this) as MainWindow;

    public InstanceAdminsPage()
    {
        InitializeComponent();
        ToolbarActions.DefaultExpandedItem = AddAction;
        AddAction.Icon = Lucide.Geometry(LucideIconKind.Plus);
        RefreshAction.Icon = Lucide.Geometry(LucideIconKind.RotateCw);
        GroupsAction.Icon = Lucide.Geometry(LucideIconKind.Shield);
        ReloadAction.Icon = Lucide.Geometry(LucideIconKind.RefreshCw);
        DataContextChanged += (_, _) => Subscribe();
        AttachedToVisualTree += (_, _) => Subscribe();
        DetachedFromVisualTree += (_, _) => Unsubscribe();
        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && IsVisible && !loaded) _ = LoadAsync(); };
        Filters.PropertyChanged += (_, e) =>
        {
            if (e.Property.Name != nameof(FilterToolbar.SearchText)) return;
            RenderRows();
            ScheduleSearch();
        };
    }

    private void Subscribe()
    {
        Unsubscribe();
        subscribed = Model;
        if (subscribed is not null) subscribed.PropertyChanged += Changed;
        if (IsVisible) _ = LoadAsync();
    }

    private void Unsubscribe()
    {
        if (subscribed is not null) subscribed.PropertyChanged -= Changed;
        searchDelay?.Cancel();
        searchDelay?.Dispose();
        searchDelay = null;
        subscribed = null;
        loaded = false;
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsVisible) return;
        Update();
        // The list only depends on which instance/preset is selected. Every other notification (Busy, server state,
        // log growth) must not start another read, or the page reloads itself forever.
        if (loading || operating || Model is not { } m || m.Busy) return;
        if (m.Selected?.Entry.Definition is not { } definition) return;
        if ((definition.Id, ScopedPreset(definition)?.Id ?? definition.SelectedPresetId) == loadedKey) return;
        Dispatcher.UIThread.Post(() => { loaded = false; _ = LoadAsync(); });
    }

    private (Guid Instance, Guid Preset) loadedKey;

    /// <summary>The preset scope names its preset; outside it the instance's current preset applies.</summary>
    private PresetDefinition? ScopedPreset(InstanceDefinition definition)
    {
        if (Model is not { } m) return null;
        var id = (DataContext as ShellViewModel)?.ManagedPresetId ?? definition.SelectedPresetId;
        return m.Selected?.Entry.Presets.FirstOrDefault(p => p.Id == id);
    }

    private async void ScheduleSearch()
    {
        searchDelay?.Cancel();
        searchDelay?.Dispose();
        searchDelay = new CancellationTokenSource();
        var token = searchDelay.Token;
        try { await Task.Delay(250, token); }
        catch (OperationCanceledException) { return; }
        query = string.IsNullOrWhiteSpace(Filters.SearchText) ? null : Filters.SearchText.Trim();
        loaded = false;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (loading) { reloadAfterLoad = true; return; }
        if (Model is not { } m || m.Selected?.Entry.Definition is not { } definition || !m.Server.Connected || operating) return;
        if (ScopedPreset(definition) is not { } preset) return;
        loading = true;
        loaded = true;
        loadedKey = (definition.Id, preset.Id);
        try
        {
            var result = await m.AdminsAsync(definition.Id, preset.Id, query: query);
            snapshot = result.Snapshot;
            UpdateGroupFilter();
            RenderRows();
        }
        catch (IOException error) { Error("读取管理员失败", error.Message); loaded = false; }
        finally
        {
            loading = false;
            Update();
            if (reloadAfterLoad)
            {
                reloadAfterLoad = false;
                Dispatcher.UIThread.Post(() => _ = LoadAsync());
            }
        }
    }

    private void Update()
    {
        if (Model is not { } m) return;
        var ready = !operating && m.CanEditAdmins;
        AddAction.IsDisabled = !ready || snapshot?.Writable != true;
        RefreshAction.IsDisabled = operating || !m.Server.Connected;
        GroupsAction.IsDisabled = operating || snapshot?.Writable != true;
        ReloadAction.IsDisabled = operating || !m.CanEditAdmins;
    }

    private string? selectedGroup;

    private void UpdateGroupFilter()
    {
        if (Filters.Fields.OfType<FilterField>().FirstOrDefault(field => field.Id == "group") is not { } field) return;
        field.Options.Clear();
        foreach (var item in snapshot?.Groups ?? []) field.Options.Add(new FilterOption { Value = item.Name, Label = item.Name });
    }

    private void FiltersChanged(object? sender, FilterToolbarFiltersChangedEventArgs e)
    {
        selectedGroup = e.ActiveFilters.FirstOrDefault(filter => filter.Id == "group")?.Value;
        RenderRows();
        ScheduleSearch();
    }

    private void RenderRows()
    {
        var query = Filters.SearchText?.Trim();
        Admins.ItemsSource = (snapshot?.Entries ?? []).Where(admin => (string.IsNullOrEmpty(query)
            || admin.SteamId64.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (admin.DisplayName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || admin.Groups.Any(group => group.Contains(query, StringComparison.OrdinalIgnoreCase)))
            && (selectedGroup is null || admin.Groups.Contains(selectedGroup, StringComparer.Ordinal)))
            .Select(admin => new AdminRow(admin)).ToArray();
    }

    private async Task EditEntryAsync(AdminEntry? entry)
    {
        if (operating || Model is not { } model || snapshot is not { Writable: true } current
            || model.Selected?.Entry.Definition is not { } instance || ScopedPreset(instance) is not { } preset) return;
        operating = true; Update();
        try
        {
            var result = await AdminEntryEditor.ShowAsync(this, model, instance.Id, preset.Id, current, entry);
            if (result is null) return;
            snapshot = result.Snapshot; UpdateGroupFilter(); RenderRows();
            NotifyApplied(entry is null ? "已添加管理员" : "已保存管理员", result);
        }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async void AddAdmin(object? sender, RoutedEventArgs e) => await EditEntryAsync(null);

    private async void EditAdmin(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is AdminRow row) await EditEntryAsync(row.Entry);
    }

    private async void RemoveAdmin(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not AdminRow row || operating || Model is not { } model
            || snapshot is not { Writable: true } current || model.Selected?.Entry.Definition is not { } instance
            || ScopedPreset(instance) is not { } preset) return;
        if (await Dialog.ConfirmAsync(this, "移除管理员", $"移除 {row.Entry.DisplayName ?? row.Entry.SteamId64} 的管理员授权？", "移除管理员", "取消") != true) return;
        operating = true; Update();
        try
        {
            var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, current.Hash,
                [new(AdminMutationKind.Remove, row.Entry.SteamId64, Key: row.Entry.DisplayName)]));
            snapshot = result.Snapshot; RenderRows(); NotifyApplied("已移除管理员", result);
        }
        catch (Exception failure) { Error("移除管理员失败", failure.Message); }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private void NotifyApplied(string title, AdminResult result)
    {
        var reload = result.Reload;
        if (reload?.Contains("not running", StringComparison.OrdinalIgnoreCase) == true)
            Owner?.ShowInstanceNotification("权限已保存", "服务器未运行，将在下次启动时生效。", ToastKind.Info);
        else if (reload?.Contains("restart", StringComparison.OrdinalIgnoreCase) == true)
            Owner?.ShowInstanceNotification("权限已保存", "需要重启服务器后生效。", ToastKind.Info);
        else
            Owner?.ShowInstanceNotification(title, reload ?? string.Join(", ", result.Applied),
                reload is null ? ToastKind.Info : ToastKind.Success);
    }


    private void Error(string title, string? detail = null) => Owner?.ShowInstanceNotification(title, detail);

    private async void ManageGroups(object? sender, RoutedEventArgs e)
    {
        if (operating || Model is not { } model || snapshot is not { Writable: true } || Owner is not { } owner
            || model.Selected?.Entry.Definition is not { } instance || ScopedPreset(instance) is not { } preset) return;
        operating = true; Update();
        try { await owner.ManageAdminGroupsAsync(model, instance, preset); }
        catch (IOException error) { Error("无法读取权限组", error.Message); }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async void Reload(object? sender, RoutedEventArgs e)
    {
        if (operating || Model is not { } m || m.Selected?.Entry.Definition is not { } definition) return;
        if (ScopedPreset(definition) is not { } preset) return;
        operating = true;
        Update();
        try
        {
            var result = await m.ReloadAdminsAsync(definition.Id, preset.Id);
            var detail = result.Reload ?? result.Code;
            if (detail.Contains("not running", StringComparison.OrdinalIgnoreCase))
                Owner?.ShowInstanceNotification("尚未重载权限", "服务器未运行，请启动服务器后再重载。", ToastKind.Info);
            else if (detail.Contains("restart", StringComparison.OrdinalIgnoreCase))
                Owner?.ShowInstanceNotification("该框架需要重启", "请重启服务器以重新读取权限。", ToastKind.Info);
            else Owner?.ShowInstanceNotification("已重载权限", detail, ToastKind.Success);
        }
        catch (IOException error) { Error("重载未完成", error.Message); }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async void Refresh(object? sender, RoutedEventArgs e)
    {
        if (operating) return;
        loaded = false;
        await LoadAsync();
    }
}

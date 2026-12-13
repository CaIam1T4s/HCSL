using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.ViewModels;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using TKCode.Arc.Icons.Lucide;

namespace HCSL.Host.Views.Pages;

/// <summary>管理员: authorization only. The online roster stays in the console window.</summary>
public partial class InstanceAdminsPage : UserControl
{
    public sealed record AdminRow(AdminEntry Entry, string? SteamName = null)
    {
        public string DisplayName => SteamName ?? Entry.SteamId64;
        public string SteamId => Entry.SteamId64;
        public string Groups => Entry.Groups.Length == 0 ? "-" : string.Join("、", Entry.Groups);
        public bool CanEdit => Entry.SteamId64.Length == 17;
    }

    public sealed record GroupRow(AdminGroupInfo? Group, bool CanManage, string? Permission = null, string? ParentName = null)
    {
        public string Key => Permission is null ? "group:" + Name : "permission:" + ParentName + ":" + Permission;
        public string Name => Permission is null ? Group!.Name : Permission;
        public string PermissionSummary => Permission is null ? $"{Group!.Flags.Length} 项权限" : AdminGroupEditor.PermissionLabel(Permission);
        public string ImmunityText => Permission is null ? Group!.Immunity?.ToString() ?? "-" : "";
        public GroupRow[] Children => Group?.Flags.Select(flag => new GroupRow(null, false, flag, Group.Name)).ToArray() ?? [];
    }

    private HostServerController? subscribed;
    private bool operating, loaded, loading, reloadAfterLoad, groupsInitialized;
    private HashSet<object> expandedGroupKeys = [];
    private string? query;
    private CancellationTokenSource? searchDelay, personaLookup;
    private readonly Dictionary<string, string?> steamNames = new(StringComparer.Ordinal);
    private AdminListSnapshot? snapshot;
    private HostServerController? Model => (DataContext as ShellViewModel)?.Servers;
    private MainWindow? Owner => TopLevel.GetTopLevel(this) as MainWindow;

    public InstanceAdminsPage()
    {
        InitializeComponent();
        ToolbarActions.DefaultExpandedItem = AddAction;
        AddAction.Icon = Lucide.Geometry(LucideIconKind.Plus);
        RefreshAction.Icon = Lucide.Geometry(LucideIconKind.RotateCw);
        GroupActions.DefaultExpandedItem = CreateGroupButton;
        CreateGroupButton.Icon = Lucide.Geometry(LucideIconKind.Plus);
        RefreshGroupsAction.Icon = Lucide.Geometry(LucideIconKind.RotateCw);
        GroupFilterMenu.Icon = Lucide.Geometry(LucideIconKind.Plus);
        GroupFilterMenu.Opened += (_, _) => SyncGroupFilterMenu();
        TreeTableHeaderAlignment.Attach(Groups);
        Groups.ChildrenSelector = node => (node as GroupRow)?.Children;
        Groups.KeySelector = node => ((GroupRow)node).Key;
        Groups.RowExpandedChanged += (_, _) =>
            expandedGroupKeys = Groups.ExpandedKeys?.ToHashSet() ?? [];
        GroupsTab.PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == nameof(GroupsTab.IsSelected)) Update();
        };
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
        personaLookup?.Cancel();
        personaLookup?.Dispose();
        personaLookup = null;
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
        var text = string.IsNullOrWhiteSpace(Filters.SearchText) ? null : Filters.SearchText.Trim();
        // The daemon searches file keys, not Steam personas. Translate known display-name matches
        // to identities so the delayed server search does not erase an already matched row.
        var matchingIds = text is null ? [] : steamNames.Where(pair =>
            pair.Value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true).Select(pair => pair.Key).ToArray();
        query = matchingIds.Length switch { 1 => matchingIds[0], > 1 => null, _ => text };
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
            RenderGroups();
            _ = ResolveNamesAsync(m, result.Snapshot);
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
        CreateGroupButton.IsDisabled = !ready || snapshot is not { Writable: true, SourceId: AdminRules.CounterStrikeSharp };
        RefreshGroupsAction.IsDisabled = operating || !m.Server.Connected;
    }

    private string? selectedGroup;

    private void UpdateGroupFilter()
    {
        GroupFilterMenu.Items.Clear();
        foreach (var group in snapshot?.Groups ?? [])
            GroupFilterMenu.Items.Add(new MenuEntry
            {
                Header = group.Name, CommandParameter = group.Name, ToggleType = MenuEntryToggleType.Radio,
                GroupName = "admin-group", IsChecked = selectedGroup == group.Name
            });
        GroupFilterMenu.IsEnabled = GroupFilterMenu.Items.Count > 0;
    }

    private void SyncGroupFilterMenu()
    {
        foreach (var entry in GroupFilterMenu.Items.OfType<MenuEntry>())
            entry.IsChecked = Equals(entry.CommandParameter, selectedGroup);
    }

    private void GroupFilterClicked(object? sender, MenuEntryClickedEventArgs e)
    {
        if (e.Entry.CommandParameter is string group)
            Filters.AddFilter(new FilterChip("group", "组", group));
    }

    private void RenderGroups()
    {
        Groups.EmptyMessage = snapshot is null ? "正在读取权限组" : "还没有权限组";
        var groupRows = (snapshot?.Groups ?? []).Select(group => new GroupRow(group,
            !operating && Model is { CanEditAdmins: true } && snapshot is { Writable: true, SourceId: AdminRules.CounterStrikeSharp })).ToArray();
        Groups.ItemsSource = groupRows;
        var validKeys = groupRows.Select(row => row.Key).ToHashSet(StringComparer.Ordinal);
        expandedGroupKeys.RemoveWhere(key => !validKeys.Contains((string)key));
        if (!groupsInitialized)
        {
            expandedGroupKeys.Clear();
            groupsInitialized = true;
        }
        Groups.ExpandedKeys = expandedGroupKeys.ToArray();
    }

    private void FiltersChanged(object? sender, FilterToolbarFiltersChangedEventArgs e)
    {
        selectedGroup = e.ActiveFilters.FirstOrDefault(filter => filter.Id == "group")?.Value;
        SyncGroupFilterMenu();
        RenderRows();
        ScheduleSearch();
    }

    private async Task ResolveNamesAsync(HostServerController model, AdminListSnapshot current)
    {
        personaLookup?.Cancel();
        personaLookup?.Dispose();
        personaLookup = new CancellationTokenSource();
        var token = personaLookup.Token;
        var ids = current.Entries.Select(entry => entry.SteamId64).Distinct(StringComparer.Ordinal).ToArray();
        if (steamNames.Count > 512) steamNames.Clear();
        try
        {
            await Task.WhenAll(ids.Select(async id =>
            {
                var name = await model.ResolveSteamNameAsync(id, token);
                if (token.IsCancellationRequested || !ReferenceEquals(snapshot, current)) return;
                steamNames[id] = name;
                RenderRows();
            }));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void RenderRows()
    {
        var query = Filters.SearchText?.Trim();
        Admins.ItemsSource = (snapshot?.Entries ?? []).Where(admin => (string.IsNullOrEmpty(query)
            || admin.SteamId64.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (steamNames.GetValueOrDefault(admin.SteamId64)?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (admin.DisplayName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || admin.Groups.Any(group => group.Contains(query, StringComparison.OrdinalIgnoreCase)))
            && (selectedGroup is null || admin.Groups.Contains(selectedGroup, StringComparer.Ordinal)))
            .Select(admin => new AdminRow(admin, steamNames.GetValueOrDefault(admin.SteamId64))).ToArray();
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
            snapshot = result.Snapshot; UpdateGroupFilter(); RenderRows(); RenderGroups();
            NotifyApplied(entry is null ? "已添加管理员" : "已保存管理员", result);
        }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async void AddAdmin(object? sender, RoutedEventArgs e) => await EditEntryAsync(null);

    private async void EditAdmin(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is AdminRow row) await EditEntryAsync(row.Entry);
    }

    private async Task<bool?> ConfirmRemoveAdminAsync(AdminRow row)
    {
        var description = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Inlines = new Avalonia.Controls.Documents.InlineCollection
            {
                new Avalonia.Controls.Documents.Run("移除 "),
                new Avalonia.Controls.Documents.Run(row.SteamName ?? row.Entry.SteamId64)
                    { FontWeight = Avalonia.Media.FontWeight.SemiBold },
                new Avalonia.Controls.Documents.Run(" 的管理员授权？")
            }
        };
        var actions = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        actions.Classes.Add("dialog-actions");
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        var cancel = new TKCode.Arc.Button { Content = "取消", Variant = ButtonVariant.Secondary };
        var confirm = new TKCode.Arc.Button { Content = "移除", Variant = ButtonVariant.Danger };
        actions.Children.Add(cancel);
        actions.Children.Add(confirm);
        var dialog = new Dialog { Title = "移除管理员", Content = description, Actions = actions,
            CloseOnOutsidePress = false };
        cancel.Click += (_, _) => dialog.Close(null);
        confirm.Click += (_, _) => dialog.Close(true);
        return await dialog.ShowAsync(this) as bool?;
    }

    private async void RemoveAdmin(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not AdminRow row || operating || Model is not { } model
            || snapshot is not { Writable: true } current || model.Selected?.Entry.Definition is not { } instance
            || ScopedPreset(instance) is not { } preset) return;
        if (await ConfirmRemoveAdminAsync(row) != true) return;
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

    private async void CreateGroup(object? sender, RoutedEventArgs e) => await EditGroupAsync(null);

    private async void EditGroup(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is GroupRow { Group: { } group, CanManage: true } row) await EditGroupAsync(group);
    }

    private async Task EditGroupAsync(AdminGroupInfo? group)
    {
        if (operating || Model is not { } model || snapshot is not { Writable: true, SourceId: AdminRules.CounterStrikeSharp } current
            || model.Selected?.Entry.Definition is not { } instance || ScopedPreset(instance) is not { } preset) return;
        operating = true; Update(); RenderGroups();
        try
        {
            var mutation = await AdminGroupEditor.ShowAsync(this, group);
            if (mutation is null) return;
            var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, current.Hash,
                GroupMutations: [mutation], ExpectedGroupsHash: current.GroupsHash));
            snapshot = result.Snapshot;
            UpdateGroupFilter(); RenderRows(); RenderGroups();
            NotifyApplied(group is null ? "已创建权限组" : "已保存权限组", result);
        }
        catch (Exception error) { Error(group is null ? "创建权限组失败" : "保存权限组失败", error.Message); }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async Task<bool?> ConfirmRemoveGroupAsync(AdminGroupInfo group,
        Guid instanceId, Guid presetId, HostServerController model)
    {
        var offset = 0;
        var inUse = false;
        while (true)
        {
            var page = await model.AdminsAsync(instanceId, presetId, offset, AdminRules.MaxPageSize, group.Name);
            if (page.Snapshot.Entries.Any(admin => admin.Groups.Contains(group.Name, StringComparer.Ordinal)))
            { inUse = true; break; }
            if (!page.Snapshot.HasMore) break;
            offset += page.Snapshot.Entries.Length;
        }

        var check = new Checkbox
        {
            Content = "同时删除使用该组的管理员", IsChecked = false, IsVisible = inUse,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        var description = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Inlines = new Avalonia.Controls.Documents.InlineCollection
            {
                new Avalonia.Controls.Documents.Run("确定删除权限组 "),
                new Avalonia.Controls.Documents.Run(group.Name) { FontWeight = Avalonia.Media.FontWeight.SemiBold },
                new Avalonia.Controls.Documents.Run("？")
            }
        };
        var actions = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        actions.Classes.Add("dialog-actions");
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        var cancel = new TKCode.Arc.Button { Content = "取消", Variant = ButtonVariant.Secondary };
        var confirm = new TKCode.Arc.Button { Content = "确认", Variant = ButtonVariant.Danger, IsEnabled = !inUse };
        actions.Children.Add(cancel);
        actions.Children.Add(confirm);
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        ArcTokens.Bind(footer, Grid.ColumnSpacingProperty, ArcDesignTokenKind.Space3);
        footer.Children.Add(check);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        var dialog = new Dialog { Title = "删除权限组", Content = description, Actions = footer,
            CloseOnOutsidePress = false };
        check.PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == nameof(Checkbox.IsChecked)) confirm.IsEnabled = check.IsChecked == true;
        };
        cancel.Click += (_, _) => dialog.Close(null);
        confirm.Click += (_, _) => dialog.Close(inUse && check.IsChecked == true);
        var result = dialog.ShowAsync(this);
        dialog.Surface?.Classes.Add("permission-group-removal");
        return await result as bool?;
    }

    private async void RemoveGroup(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not GroupRow { Group: { } group, CanManage: true } || operating || Model is not { } model
            || snapshot is not { Writable: true } current || model.Selected?.Entry.Definition is not { } instance
            || ScopedPreset(instance) is not { } preset) return;
        if (await ConfirmRemoveGroupAsync(group, instance.Id, preset.Id, model) is not { } removeAdmins) return;
        operating = true; Update(); RenderGroups();
        try
        {
            var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, current.Hash,
                GroupMutations: [new(AdminGroupMutationKind.Remove, group.Name, RemoveReferencingAdmins: removeAdmins)],
                ExpectedGroupsHash: current.GroupsHash));
            snapshot = result.Snapshot;
            UpdateGroupFilter(); RenderRows(); RenderGroups();
            NotifyApplied("已删除权限组", result);
        }
        catch (Exception error) { Error("删除权限组失败", error.Message); }
        finally { operating = false; loaded = false; Update(); await LoadAsync(); }
    }

    private async void Refresh(object? sender, RoutedEventArgs e)
    {
        if (operating) return;
        loaded = false;
        await LoadAsync();
    }
}

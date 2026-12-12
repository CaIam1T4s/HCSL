using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.ViewModels;
using TKCode.Arc;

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
            SourceText.Text = snapshot.SourceName + (snapshot.Writable ? "" : " · 只读")
                + " · " + preset.Name;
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
        AddButton.IsEnabled = ready && snapshot?.Writable == true;
        RefreshButton.IsEnabled = !operating && m.Server.Connected;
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
        if (operating || Model is not { } model || snapshot is not { Writable: true } current || Owner is null
            || model.Selected?.Entry.Definition is not { } instance || ScopedPreset(instance) is not { } preset) return;
        if (current.Groups.Length == 0)
        {
            Error("无法添加管理员", "请先在“更多操作 → 权限组”中初始化配置。");
            return;
        }
        var steam = new Input { Label = "Steam64 ID", Text = entry?.SteamId64 ?? "", IsReadOnly = entry is not null, PlaceholderText = "7656119…" };
        var group = new Select
        {
            Label = "组",
            Description = entry is { Groups.Length: > 1 } ? "保存后会将该管理员的组替换为所选组。" : null,
            ItemsSource = current.Groups.Select(item => new SelectOption(item.Name, item.Name)).ToArray(),
            SelectedIndex = entry is { Groups.Length: > 0 }
                ? Array.FindIndex(current.Groups, item => item.Name == entry.Groups[0]) : -1
        };
        var form = new StackPanel { Spacing = 12, Children = { steam, group } };
        while (true)
        {
            var accepted = await Dialog.ShowAsync(this, entry is null ? "添加管理员" : "编辑管理员", form,
                entry is null ? "输入 Steam64 ID 并选择一个权限组。" : "更改该管理员所属的权限组；其他权限保持不变。",
                new DialogAction("取消", false), new DialogAction(entry is null ? "添加管理员" : "保存更改", true, ButtonVariant.Primary));
            if (accepted is not true) return;
            string steamId;
            try { steamId = AdminRules.SteamId(steam.Text); steam.ErrorMessage = null; }
            catch (InstanceException invalid) { steam.ErrorMessage = invalid.Message; continue; }
            if (group.SelectedIndex < 0 || group.SelectedIndex >= current.Groups.Length)
            { Error("尚未选择组", "请选择一个权限组后再保存。"); continue; }
            var duplicate = current.Entries.Any(admin => admin.SteamId64 == steamId && admin.SteamId64 != entry?.SteamId64);
            if (duplicate) { steam.ErrorMessage = "该 Steam64 ID 已属于另一条管理员记录。"; continue; }
            operating = true; Update();
            try
            {
                var groupName = current.Groups[group.SelectedIndex].Name;
                var mutation = new AdminMutation(entry is null ? AdminMutationKind.Upsert : AdminMutationKind.SetGroups,
                    steamId, Groups: [groupName]);
                var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, current.Hash, [mutation]));
                snapshot = result.Snapshot; UpdateGroupFilter(); RenderRows();
                NotifyApplied(entry is null ? "已添加管理员" : "已保存管理员", result);
                return;
            }
            catch (Exception failure) { Error(entry is null ? "添加管理员失败" : "保存管理员失败", failure.Message); return; }
            finally { operating = false; loaded = false; Update(); await LoadAsync(); }
        }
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
        if (operating || Model is not { } model || snapshot is not { Writable: true } current || Owner is null
            || model.Selected?.Entry.Definition is not { } instance || ScopedPreset(instance) is not { } preset) return;
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock { Text = current.Groups.Length == 0
            ? "当前没有权限组。可以创建 HCSL 提供的基础管理员组（含踢出、封禁、换图和练习模式权限）。"
            : "当前权限组：" + string.Join("、", current.Groups.Select(group => group.Name))
                + "。权限组定义由框架配置文件管理；此处仅提供 HCSL 基础组的初始化。", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        if (current.Groups.Length != 0) { await Dialog.ShowAsync(this, "权限组", body, null, new DialogAction("关闭", false)); return; }
        if (await Dialog.ShowAsync(this, "初始化权限组", body, null,
                new DialogAction("取消", false), new DialogAction("创建基础组", true, ButtonVariant.Primary)) is not true) return;
        operating = true; Update();
        try
        {
            var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, current.Hash, [], InitGroups: true));
            snapshot = result.Snapshot; UpdateGroupFilter(); RenderRows();
            Owner.ShowInstanceNotification("已创建基础权限组", "可在添加管理员时选择。", ToastKind.Success);
        }
        catch (Exception error) { Error("初始化权限组失败", error.Message); }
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
            Owner?.ShowInstanceNotification("已重载权限", result.Reload ?? result.Code,
                result.Reload is null ? ToastKind.Info : ToastKind.Success);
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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using HCSL.Core;
using HCSL.Frontend;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using ArcButton = TKCode.Arc.Button;

namespace HCSL.Host.Views;

/// <summary>One grant form shared by the preset table and the online-player shortcut.</summary>
internal static class AdminEntryEditor
{
    internal static async Task<AdminResult?> ShowAsync(Visual owner, HostServerController model,
        Guid instance, Guid preset, AdminListSnapshot snapshot, AdminEntry? entry = null,
        string? initialSteamId = null)
    {
        var supportsDisplayName = snapshot.Capabilities?.Key == AdminKeyKind.DisplayName;
        var name = new Input
        {
            Name = "AdminDisplayName", Label = "Steam 名称", IsReadOnly = true,
            PlaceholderText = "根据 SteamID64 自动获取", Text = ""
        };
        var steam = new Input
        {
            Name = "AdminSteamId", Label = "SteamID64", Text = entry?.SteamId64 ?? initialSteamId ?? "",
            IsReadOnly = entry is not null, MaxLength = 17, PlaceholderText = "输入 17 位 SteamID64"
        };
        // Keep hand-maintained memberships even when their definitions are missing from the source file.
        var groups = snapshot.Groups.Select(group => group.Name).Concat(entry?.Groups ?? [])
            .Distinct(StringComparer.Ordinal).ToArray();
        var options = groups.Length == 0
            ? [new SelectOption("", "没有可用的组")]
            : groups.Select(name => new SelectOption(name, name)).ToArray();
        var single = new Select
        {
            Name = "AdminGroup", Label = "组", Placeholder = groups.Length == 0 ? "没有可用的组" : "选择权限组",
            ItemsSource = options, SelectedIndex = groups.Length == 0 ? 0 : -1, IsEnabled = groups.Length > 0
        };
        var multiple = new MultiSelect
        {
            Name = "AdminGroups", Placeholder = "选择权限组", ItemsSource = options,
            SearchPlaceholder = "搜索权限组", EmptyText = "没有匹配的权限组"
        };
        if (entry is not null)
            multiple.SelectedItems = new List<object>(options.Where(option =>
                entry.Groups.Contains((string)option.Value!, StringComparer.Ordinal)).Cast<object>());
        var groupsField = new Field { Label = entry is null ? null : "组", Content = entry is null ? single : multiple };
        var form = new StackPanel { Children = { steam, name, groupsField } };
        ArcTokens.Bind(form, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        var validation = new Field { Content = form };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        actions.Classes.Add("dialog-actions");
        var cancel = new ArcButton { Content = "取消", Variant = ButtonVariant.Secondary };
        var save = new ArcButton
        {
            Content = entry is null ? "添加管理员" : "保存更改", Variant = ButtonVariant.Primary,
            IsEnabled = groups.Length > 0 || entry is { Flags.Length: > 0 }
        };
        save.Classes.Add("dialog-primary");
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        var dialog = new Dialog
        {
            Title = entry is null ? "添加管理员" : "编辑管理员", Content = validation, Actions = actions,
            CloseButtonName = "关闭", CloseOnOutsidePress = false
        };
        using var lookupLifetime = new CancellationTokenSource();
        var lookupVersion = 0;
        async Task UpdateNameAsync()
        {
            var version = ++lookupVersion;
            var id = steam.Text?.Trim() ?? "";
            name.Text = "";
            try { id = AdminRules.SteamId(id); }
            catch (InstanceException) { return; }
            name.Text = "正在获取 Steam 名称…";
            try
            {
                await Task.Delay(250, lookupLifetime.Token);
                if (version != lookupVersion) return;
                var persona = await model.ResolveSteamNameAsync(id, lookupLifetime.Token);
                if (version == lookupVersion && !lookupLifetime.IsCancellationRequested)
                    name.Text = persona ?? "无法获取 Steam 名称，将使用 SteamID64";
            }
            catch (OperationCanceledException) when (lookupLifetime.IsCancellationRequested) { }
        }
        steam.PropertyChanged += (_, e) =>
        {
            if (e.Property == Input.TextProperty) _ = UpdateNameAsync();
        };
        _ = UpdateNameAsync();
        var saving = false;
        dialog.Closing += (_, e) => { if (saving) e.Cancel = true; };
        cancel.Click += (_, _) => dialog.Close();
        save.Click += async (_, _) =>
        {
            if (saving) return;
            steam.ErrorMessage = null;
            groupsField.ErrorMessage = null;
            validation.ErrorMessage = null;
            if (groups.Length == 0 && (entry is null || entry.Flags.Length == 0))
            { groupsField.ErrorMessage = "没有可用的组，请先配置权限组。"; return; }
            var id = steam.Text?.Trim() ?? "";
            if (id.Length != 17 || id.Any(c => c is < '0' or > '9'))
            { steam.ErrorMessage = "请输入 17 位 SteamID64。"; steam.Focus(); return; }
            try { id = AdminRules.SteamId(id); }
            catch (InstanceException) { steam.ErrorMessage = "请输入以 7656 开头的有效 SteamID64。"; steam.Focus(); return; }
            if (entry is null)
            {
                try
                {
                    var matches = await model.AdminsAsync(instance, preset, limit: 200, query: id);
                    if (matches.Snapshot.Entries.Any(admin => admin.SteamId64 == id))
                    { steam.ErrorMessage = "该管理员已存在，请在列表中编辑。"; steam.Focus(); return; }
                }
                catch (Exception error) when (error is IOException or InstanceException)
                { validation.ErrorMessage = "无法确认管理员是否已存在，请刷新列表后重试。"; return; }
            }
            var selected = entry is null
                ? single.SelectedItem is SelectOption option ? [(string)option.Value!] : Array.Empty<string>()
                : multiple.SelectedItems?.OfType<SelectOption>().Select(option => (string)option.Value!).ToArray() ?? [];
            if (selected.Length == 0 && (entry is null || entry.Flags.Length == 0))
            { groupsField.ErrorMessage = "请选择至少一个权限组。"; (entry is null ? (Control)single : multiple).Focus(); return; }
            saving = true;
            save.IsEnabled = cancel.IsEnabled = form.IsEnabled = false;
            dialog.ShowCloseButton = false;
            try
            {
                var displayName = entry is null && supportsDisplayName
                    ? await model.ResolveSteamNameAsync(id, lookupLifetime.Token) ?? id : null;
                // SetGroups preserves the source's display-name key, flags, immunity and other supported fields.
                var mutation = entry is null
                    ? new AdminMutation(AdminMutationKind.Upsert, id, displayName, selected)
                    : new AdminMutation(AdminMutationKind.SetGroups, id, Groups: selected);
                var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance, preset, snapshot.Hash, [mutation]));
                saving = false;
                dialog.Close(result);
            }
            catch (Exception error) when (error is IOException or InstanceException or InvalidOperationException)
            {
                validation.ErrorMessage = error.Message.Contains("HCSL-ADMIN-CONFLICT", StringComparison.Ordinal)
                    ? "名单已变化，未覆盖现有内容。请取消并刷新列表后重试。"
                    : "保存未完成，请检查连接和权限后重试。";
            }
            finally
            {
                saving = false;
                save.IsEnabled = cancel.IsEnabled = form.IsEnabled = true;
                dialog.ShowCloseButton = true;
            }
        };
        try { return await dialog.ShowAsync(owner) as AdminResult; }
        finally { lookupLifetime.Cancel(); }
    }
}

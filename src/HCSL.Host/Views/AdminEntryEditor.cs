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
        string? initialSteamId = null, string? initialName = null)
    {
        var steam = new Input
        {
            Name = "AdminSteamId", Label = "SteamID64", Text = entry?.SteamId64 ?? initialSteamId ?? "",
            IsReadOnly = entry is not null, MaxLength = 17, PlaceholderText = "输入 17 位 SteamID64"
        };
        // Keep hand-maintained memberships even when their definitions are missing from the source file.
        var names = snapshot.Groups.Select(group => group.Name).Concat(entry?.Groups ?? [])
            .Distinct(StringComparer.Ordinal).ToArray();
        var options = names.Select(name => new SelectOption(name, name)).ToArray();
        var single = new Select { Name = "AdminGroup", Placeholder = "选择权限组", ItemsSource = options, SelectedIndex = -1 };
        var multiple = new MultiSelect
        {
            Name = "AdminGroups", Placeholder = "选择权限组", ItemsSource = options,
            SearchPlaceholder = "搜索权限组", EmptyText = "没有匹配的权限组"
        };
        if (entry is not null)
            multiple.SelectedItems = options.Where(option => entry.Groups.Contains((string)option.Value!, StringComparer.Ordinal)).ToArray();
        var groups = new Field { Label = "组", Content = entry is null ? single : multiple };
        var form = new StackPanel { Children = { steam, groups } };
        ArcTokens.Bind(form, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        var validation = new Field { Content = form };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        actions.Classes.Add("dialog-actions");
        var cancel = new ArcButton { Content = "取消", Variant = ButtonVariant.Secondary, Size = ControlSize.Medium };
        var save = new ArcButton
        {
            Content = entry is null ? "添加管理员" : "保存更改", Variant = ButtonVariant.Primary, Size = ControlSize.Medium
        };
        save.Classes.Add("dialog-primary");
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        var dialog = new Dialog
        {
            Title = entry is null ? "添加管理员" : "编辑管理员", Content = validation, Actions = actions,
            CloseButtonName = "关闭", CloseOnOutsidePress = false
        };
        var saving = false;
        dialog.Closing += (_, e) => { if (saving) e.Cancel = true; };
        cancel.Click += (_, _) => dialog.Close();
        save.Click += async (_, _) =>
        {
            if (saving) return;
            steam.ErrorMessage = null;
            groups.ErrorMessage = null;
            validation.ErrorMessage = null;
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
            { groups.ErrorMessage = "请选择至少一个权限组。"; (entry is null ? (Control)single : multiple).Focus(); return; }
            saving = true;
            save.IsEnabled = cancel.IsEnabled = form.IsEnabled = false;
            dialog.ShowCloseButton = false;
            try
            {
                // SetGroups preserves the source's display-name key, flags, immunity and other supported fields.
                var mutation = entry is null
                    ? new AdminMutation(AdminMutationKind.Upsert, id, initialName, selected)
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
        return await dialog.ShowAsync(owner) as AdminResult;
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using HCSL.Core;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using ArcButton = TKCode.Arc.Button;

namespace HCSL.Host.Views;

internal static class AdminGroupEditor
{
    private static readonly (string Flag, string Label, string Category)[] Permissions =
    [
        ("@css/generic", "基础管理", "基础管理"), ("@css/kick", "踢出玩家", "基础管理"),
        ("@css/ban", "封禁玩家", "基础管理"), ("@css/unban", "解除封禁", "基础管理"),
        ("@css/slay", "处置玩家", "基础管理"), ("@css/changemap", "更换地图", "服务器管理"),
        ("@css/cvars", "修改服务器变量", "服务器管理"), ("@css/config", "执行配置命令", "服务器管理"),
        ("@css/chat", "聊天管理命令", "服务器管理"), ("@css/vote", "投票管理", "服务器管理"),
        ("@css/password", "修改服务器密码", "服务器管理"), ("@css/rcon", "RCON 控制（高权限）", "高权限"),
        ("@css/cheats", "作弊相关命令（高权限）", "高权限"), ("@css/root", "全部权限（最高权限）", "高权限"),
        ("@css/map", "地图权限", "地图与模式"), ("@custom/prac", "MatchZy 练习模式（.prac）", "地图与模式")
    ];

    private sealed record PermissionRow(string Key, string Label, string? Flag, PermissionRow[] Children);

    internal static string PermissionLabel(string flag) =>
        Permissions.FirstOrDefault(permission => permission.Flag == flag).Label ?? "自定义权限";

    private static PermissionRow[] PermissionTree(IEnumerable<string> existingFlags)
    {
        var permissions = Permissions.Concat(existingFlags.Where(flag => !Permissions.Any(item => item.Flag == flag))
            .Select(flag => (flag, flag, "自定义权限")));
        return permissions.GroupBy(item => item.Item3)
            .Select(group => new PermissionRow("category:" + group.Key, group.Key, null,
                group.Select(item => new PermissionRow(item.Item1, item.Item2 + "（" + item.Item1 + "）", item.Item1, [])).ToArray()))
            .ToArray();
    }

    internal static async Task<AdminGroupMutation?> ShowAsync(Visual owner, AdminGroupInfo? group)
    {
        var name = new Input
        {
            Name = "PermissionGroupName", Label = "权限组名称", Text = group?.Name ?? "",
            PlaceholderText = "例如 #hcsl/admin", IsReadOnly = group is not null,
            MaxLength = AdminRules.MaxNameLength
        };
        var immunity = new Input
        {
            Name = "PermissionGroupImmunity", Label = "免疫等级（可选）",
            Text = group?.Immunity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
            PlaceholderText = "0–1000"
        };
        var selected = new HashSet<string>(group?.Flags ?? [], StringComparer.Ordinal);
        var permissionRows = PermissionTree(group?.Flags ?? []);
        var permissionTable = new TreeTable { Caption = "权限清单", IsSelectable = true, ItemsSource = permissionRows };
        permissionTable.ChildrenSelector = row => (row as PermissionRow)?.Children;
        permissionTable.KeySelector = row => ((PermissionRow)row).Key;
        permissionTable.RowLabelSelector = row => ((PermissionRow)row).Label;
        permissionTable.ExpandedKeys = permissionRows.Select(row => (object)row.Key).ToArray();
        permissionTable.SelectedKeys = selected.Cast<object>().ToArray();
        permissionTable.Columns.Add(TreeTableColumn.Create<PermissionRow>("权限", row => row.Label));
        permissionTable.Columns.Add(TreeTableColumn.Create<PermissionRow>("标识", row => row.Flag ?? "权限组"));
        var permissionScroll = new ScrollViewer
        {
            Height = 300, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = permissionTable
        };
        var permissions = new Field { Label = "权限（选择权限组可全选）", Content = permissionScroll };
        var content = new StackPanel();
        ArcTokens.Bind(content, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        content.Children.Add(name);
        if (group is not null)
            content.Children.Add(new TextBlock { Text = "组名创建后不能修改，因为管理员名单会按组名引用它。" });
        content.Children.Add(immunity);
        content.Children.Add(permissions);
        var validation = new Field { Content = content };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        actions.Classes.Add("dialog-actions");
        var cancel = new ArcButton { Content = "取消", Variant = ButtonVariant.Secondary };
        var save = new ArcButton { Content = group is null ? "创建权限组" : "保存权限组", Variant = ButtonVariant.Primary };
        save.Classes.Add("dialog-primary");
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        var dialog = new Dialog
        {
            Title = group is null ? "创建权限组" : "编辑权限组", Content = validation, Actions = actions,
            CloseButtonName = "关闭", CloseOnOutsidePress = false
        };
        cancel.Click += (_, _) => dialog.Close();
        save.Click += (_, _) =>
        {
            name.ErrorMessage = null;
            immunity.ErrorMessage = null;
            validation.ErrorMessage = null;
            string normalized;
            try { normalized = AdminRules.Group(name.Text); }
            catch (InstanceException error) { name.ErrorMessage = error.Message; name.Focus(); return; }
            int? immunityValue = null;
            if (!string.IsNullOrWhiteSpace(immunity.Text))
            {
                if (!int.TryParse(immunity.Text, out var parsed) || parsed is < 0 or > 1000)
                { immunity.ErrorMessage = "请输入 0 到 1000 之间的整数，或留空。"; immunity.Focus(); return; }
                immunityValue = parsed;
            }
            var flags = (permissionTable.SelectedKeys ?? []).OfType<string>()
                .Where(flag => !flag.StartsWith("category:", StringComparison.Ordinal)).ToArray();
            try { AdminRules.Flags(flags); }
            catch (InstanceException error) { validation.ErrorMessage = error.Message; return; }
            dialog.Close(new AdminGroupMutation(AdminGroupMutationKind.Upsert, normalized, flags, immunityValue, group?.Name));
        };
        var result = await dialog.ShowAsync(owner);
        return result as AdminGroupMutation;
    }
}

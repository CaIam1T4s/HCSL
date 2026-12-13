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
    private static readonly (string Flag, string Label)[] Permissions =
    [
        ("@css/generic", "基础管理"), ("@css/kick", "踢出玩家"), ("@css/ban", "封禁玩家"),
        ("@css/unban", "解除封禁"), ("@css/slay", "处置玩家"), ("@css/changemap", "更换地图"),
        ("@css/cvars", "修改服务器变量"), ("@css/config", "执行配置命令"), ("@css/chat", "聊天管理命令"),
        ("@css/vote", "投票管理"), ("@css/password", "修改服务器密码"), ("@css/rcon", "RCON 控制（高权限）"),
        ("@css/cheats", "作弊相关命令（高权限）"), ("@css/root", "全部权限（最高权限）"),
        ("@css/map", "地图权限"), ("@custom/prac", "MatchZy 练习模式（.prac）")
    ];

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
        var choices = new StackPanel();
        ArcTokens.Bind(choices, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        var checkboxes = new List<(string Flag, Checkbox Control)>();
        foreach (var (flag, label) in Permissions.Concat((group?.Flags ?? []).Where(flag => !Permissions.Any(p => p.Flag == flag)).Select(flag => (flag, "自定义权限"))))
        {
            var checkbox = new Checkbox { Content = label + "（" + flag + "）", IsChecked = selected.Contains(flag) };
            checkboxes.Add((flag, checkbox));
            choices.Children.Add(checkbox);
        }
        var permissions = new Field { Label = "权限", Content = choices };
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
        var cancel = new ArcButton { Content = "取消", Variant = ButtonVariant.Secondary, Size = ControlSize.Medium };
        var save = new ArcButton
        {
            Content = group is null ? "创建权限组" : "保存权限组", Variant = ButtonVariant.Primary, Size = ControlSize.Medium
        };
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
            var flags = checkboxes.Where(item => item.Control.IsChecked == true).Select(item => item.Flag).ToArray();
            try { AdminRules.Flags(flags); }
            catch (InstanceException error) { validation.ErrorMessage = error.Message; return; }
            dialog.Close(new AdminGroupMutation(AdminGroupMutationKind.Upsert, normalized, flags, immunityValue, group?.Name));
        };
        var result = await dialog.ShowAsync(owner);
        return result as AdminGroupMutation;
    }
}

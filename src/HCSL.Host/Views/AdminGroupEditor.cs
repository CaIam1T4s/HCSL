using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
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

    private sealed class PermissionRow(string key, string label, string category, bool isCategory = false)
    {
        public string Key { get; } = key;
        public string Label { get; } = label;
        public string Category { get; } = category;
        public bool IsCategory { get; } = isCategory;
        public bool IsChecked { get; set; }
        public PermissionRow[] Children { get; set; } = [];
    }

    internal static string PermissionLabel(string flag) =>
        Permissions.FirstOrDefault(permission => permission.Flag == flag).Label ?? "自定义权限";


    internal static async Task<AdminGroupMutation?> ShowAsync(Visual owner, AdminGroupInfo? group)
    {
        var name = new Input
        {
            Name = "PermissionGroupName", Label = group is null ? "权限组名称（创建后不可修改）" : "权限组名称",
            Text = group?.Name ?? "", PlaceholderText = "例如 #hcsl/admin", IsReadOnly = group is not null,
            MaxLength = AdminRules.MaxNameLength
        };
        if (group is not null) ArcTokens.Bind(name, Input.ForegroundProperty, ArcDesignTokenKind.TextSecondary);
        var immunity = new Input
        {
            Name = "PermissionGroupImmunity", Label = "免疫等级（可选）",
            Text = group?.Immunity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
            PlaceholderText = "0–1000"
        };
        var selected = new HashSet<string>(group?.Flags ?? [], StringComparer.Ordinal);
        var permissionLeaves = Permissions.Select(item => new PermissionRow(item.Flag, item.Label, item.Category))
            .Concat(selected.Where(flag => !Permissions.Any(item => item.Flag == flag))
                .Select(flag => new PermissionRow(flag, "自定义权限", "自定义权限"))).ToArray();
        foreach (var row in permissionLeaves) row.IsChecked = selected.Contains(row.Key);
        var permissionRows = permissionLeaves.GroupBy(row => row.Category, StringComparer.Ordinal)
            .Select(group => new PermissionRow("category:" + group.Key, group.Key, group.Key, true)
            { Children = group.ToArray() }).ToArray();
        var permissionTable = new TreeTable
        {
            Name = "PermissionChoices", Caption = "权限清单", IsSelectable = false, Height = 300,
            ItemsSource = permissionRows, EmptyMessage = "没有可用的权限",
            ChildrenSelector = item => ((PermissionRow)item).Children,
            KeySelector = item => ((PermissionRow)item).Key,
            RowLabelSelector = item => ((PermissionRow)item).Label,
            ExpandedKeys = permissionRows.Select(row => (object)row.Key).ToArray()
        };
        permissionTable.Columns.Add(new TreeTableColumn
        {
            Header = "权限", Width = new GridLength(1, GridUnitType.Star), IsSortable = false,
            Binding = new Binding(nameof(PermissionRow.Label))
        });
        permissionTable.Columns.Add(new TreeTableColumn
        {
            Header = "标识", Width = new GridLength(1, GridUnitType.Star), IsSortable = false,
            ValueSelector = item => ((PermissionRow)item).IsCategory ? "" : ((PermissionRow)item).Key
        });
        permissionTable.Columns.Add(new TreeTableColumn
        {
            Header = "选择", Width = new GridLength(72), IsSortable = false,
            CellTemplate = new FuncDataTemplate<PermissionRow>((row, _) =>
            {
                var checkbox = new Checkbox { HorizontalAlignment = HorizontalAlignment.Center,
                    IsVisible = !row!.IsCategory };
                AutomationProperties.SetName(checkbox, row.Label);
                checkbox.Bind(Checkbox.IsCheckedProperty, new Binding { Source = row,
                    Path = nameof(PermissionRow.IsChecked), Mode = BindingMode.TwoWay });
                return checkbox;
            })
        });
        var permissions = new Field { Label = "权限", Content = permissionTable };
        var form = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        ArcTokens.Bind(form, Grid.ColumnSpacingProperty, ArcDesignTokenKind.Space4);
        form.Children.Add(name);
        Grid.SetColumn(immunity, 1);
        form.Children.Add(immunity);
        var content = new StackPanel();
        ArcTokens.Bind(content, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        content.Children.Add(form);
        content.Children.Add(permissions);
        var validation = new Field { Content = content };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        actions.Classes.Add("dialog-actions");
        var cancel = new ArcButton { Content = "取消", Variant = ButtonVariant.Secondary };
        var save = new ArcButton { Content = group is null ? "创建" : "保存", Variant = ButtonVariant.Primary };
        save.Classes.Add("dialog-primary");
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        var dialog = new Dialog
        {
            Title = group is null ? "创建权限组" : "编辑权限组", Content = validation, Actions = actions,
            Size = ControlSize.Large, CloseButtonName = "关闭", CloseOnOutsidePress = false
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
            var flags = permissionLeaves.Where(row => row.IsChecked).Select(row => row.Key).ToArray();
            try { AdminRules.Flags(flags); }
            catch (InstanceException error) { validation.ErrorMessage = error.Message; return; }
            dialog.Close(new AdminGroupMutation(AdminGroupMutationKind.Upsert, normalized, flags, immunityValue, group?.Name));
        };
        var result = await dialog.ShowAsync(owner);
        return result as AdminGroupMutation;
    }
}

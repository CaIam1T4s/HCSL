using Avalonia.Controls;
using Avalonia.Layout;
using HCSL.Core;
using HCSL.Frontend;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using ArcButton = TKCode.Arc.Button;

namespace HCSL.Host.Views;

/// <summary>Grant or inspect framework admin sources from the selected preset.</summary>
public partial class MainWindow
{
    public async Task ManageAdminGroupsAsync(HostServerController model, InstanceDefinition instance, PresetDefinition preset)
    {
        var snapshot = (await model.AdminsAsync(instance.Id, preset.Id)).Snapshot;
        var body = new StackPanel();
        ArcTokens.Bind(body, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        var details = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var groupsPanel = new StackPanel();
        ArcTokens.Bind(groupsPanel, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        body.Children.Add(details);
        body.Children.Add(groupsPanel);

        void RenderGroups()
        {
            groupsPanel.Children.Clear();
            foreach (var group in snapshot.Groups)
            {
                var section = new StackPanel();
                ArcTokens.Bind(section, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
                section.Children.Add(new Badge { Content = group.Name, Tone = BadgeTone.Info, Size = BadgeSize.Medium });
                section.Children.Add(new TextBlock { Text = "包含的权限", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                foreach (var flag in group.Flags)
                {
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                    row.Children.Add(new TextBlock { Text = PermissionDescription(flag), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
                    var code = new Badge { Content = flag, Tone = BadgeTone.Neutral, Size = BadgeSize.Small };
                    Grid.SetColumn(code, 1);
                    row.Children.Add(code);
                    section.Children.Add(row);
                }
                if (group.Immunity is { } immunity)
                    section.Children.Add(new TextBlock { Text = "免疫等级：" + immunity });
                groupsPanel.Children.Add(section);
            }
        }

        var supportsDefault = snapshot.SourceId == AdminRules.CounterStrikeSharp;
        var canInitialize = snapshot.Writable && snapshot.Groups.Length == 0 && supportsDefault;
        details.Text = snapshot.Groups.Length == 0
            ? supportsDefault
                ? "基础权限组包含常用管理操作和 MatchZy 练习模式权限，不含 root 或 RCON。创建组不会自动授权给任何玩家；之后可在管理员列表中为账号选择该组。"
                : "当前没有权限组。此框架的组定义需要在框架配置文件中添加；HCSL 不会生成空组并将其报告为已初始化。"
            : "以下权限组来自当前框架配置。把组分配给管理员后，该账号会获得组内列出的权限。";
        RenderGroups();

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        ArcTokens.Bind(actions, StackPanel.SpacingProperty, ArcDesignTokenKind.Space2);
        actions.Classes.Add("dialog-actions");
        if (canInitialize)
        {
            var initialize = new ArcButton { Content = "创建基础权限组", Variant = ButtonVariant.Primary, Size = ControlSize.Medium };
            initialize.Classes.Add("dialog-primary");
            var close = new ArcButton { Content = "关闭", Variant = ButtonVariant.Secondary, Size = ControlSize.Medium };
            actions.Children.Add(close); actions.Children.Add(initialize);
            var dialog = new Dialog { Title = "权限组", Content = body, Actions = actions, CloseButtonName = "关闭" };
            close.Click += (_, _) => dialog.Close();
            initialize.Click += async (_, _) =>
            {
                initialize.IsEnabled = close.IsEnabled = false;
                try
                {
                    var result = await model.ApplyAdminAsync(new(AdminAction.Apply, instance.Id, preset.Id, snapshot.Hash, [], InitGroups: true));
                    snapshot = result.Snapshot;
                    if (snapshot.Groups.Length == 0)
                        details.Text = "未创建权限组。请检查框架配置与警告信息后重试。";
                    else
                    {
                        details.Text = "基础权限组已创建。现在可以在管理员列表中把 #hcsl/admin 分配给账号。创建组本身不会授予任何玩家权限。";
                        RenderGroups();
                        initialize.IsVisible = false;
                    }
                }
                catch (Exception error) { details.Text = error.Message; }
                finally { initialize.IsEnabled = close.IsEnabled = true; }
            };
            await dialog.ShowAsync(this);
            return;
        }
        var dismiss = new ArcButton { Content = "关闭", Variant = ButtonVariant.Secondary, Size = ControlSize.Medium };
        actions.Children.Add(dismiss);
        var readOnlyDialog = new Dialog { Title = "权限组", Content = body, Actions = actions, CloseButtonName = "关闭" };
        dismiss.Click += (_, _) => readOnlyDialog.Close();
        await readOnlyDialog.ShowAsync(this);
    }

    private static string PermissionDescription(string flag) => flag switch
    {
        "@css/generic" => "基础管理权限",
        "@css/kick" => "踢出玩家",
        "@css/ban" => "封禁玩家",
        "@css/slay" => "处置玩家",
        "@css/changemap" => "更换地图",
        "@css/chat" => "聊天管理命令",
        "@css/map" => "地图相关命令",
        "@custom/prac" => "MatchZy 练习模式（.prac）",
        _ => "框架权限"
    };

    public async Task GrantAdminFromPlayerAsync(HostServerController model, InstanceDefinition instance, PresetDefinition preset,
        string? steamId, string? playerName)
    {
        var snapshot = (await model.AdminsAsync(instance.Id, preset.Id)).Snapshot;
        if (!snapshot.Writable)
        {
            ShowInstanceNotification("无法添加管理员", "当前管理员来源为只读。");
            return;
        }
        var result = await AdminEntryEditor.ShowAsync(this, model, instance.Id, preset.Id, snapshot,
            initialSteamId: steamId, initialName: playerName);
        if (result is null) return;
        var deferred = result.Reload?.Contains("not running", StringComparison.OrdinalIgnoreCase) == true;
        ShowInstanceNotification(deferred ? "权限已保存" : "管理员名单已更新",
            deferred ? "服务器未运行，将在下次启动时生效。" : result.Reload ?? "管理员名单已更新。",
            deferred || result.Reload is null ? ToastKind.Info : ToastKind.Success);
    }
}

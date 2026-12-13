using Avalonia.Controls;
using Avalonia.Layout;
using HCSL.Core;
using HCSL.Frontend;
using TKCode.Arc;
using ArcButton = TKCode.Arc.Button;

namespace HCSL.Host.Views;

/// <summary>Grant or inspect framework admin sources from the selected preset.</summary>
public partial class MainWindow
{
    public async Task ManageAdminGroupsAsync(HostServerController model, InstanceDefinition instance, PresetDefinition preset)
    {
        var snapshot = (await model.AdminsAsync(instance.Id, preset.Id)).Snapshot;
        var body = new StackPanel { Spacing = 8 };
        var details = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        body.Children.Add(details);
        foreach (var group in snapshot.Groups)
            body.Children.Add(new TextBlock
            {
                Text = group.Name + (group.Flags.Length == 0 ? "" : " · " + string.Join("、", group.Flags))
                    + (group.Immunity is { } immunity ? " · 免疫 " + immunity : ""),
                TextWrapping = Avalonia.Media.TextWrapping.Wrap
            });

        var supportsDefault = snapshot.SourceId == AdminRules.CounterStrikeSharp;
        var canInitialize = snapshot.Writable && snapshot.Groups.Length == 0 && supportsDefault;
        details.Text = snapshot.Groups.Length == 0
            ? supportsDefault
                ? "当前没有权限组。可创建 HCSL 基础组，包含常用管理与练习模式权限，不含 root 或 RCON 权限。"
                : "当前没有权限组。此框架的组定义需要在框架配置文件中添加；HCSL 不会生成空组并将其报告为已初始化。"
            : "以下权限组由当前框架配置提供。HCSL 可读取并分配组；自定义组定义仍由框架配置管理。";

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        actions.Classes.Add("dialog-actions");
        if (canInitialize)
        {
            var initialize = new ArcButton { Content = "创建基础组", Variant = ButtonVariant.Primary, Size = ControlSize.Medium };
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
                        details.Text = "基础组已创建：" + AdminRules.DefaultGroupName;
                        foreach (var group in snapshot.Groups)
                            body.Children.Add(new TextBlock { Text = group.Name + " · " + string.Join("、", group.Flags), TextWrapping = Avalonia.Media.TextWrapping.Wrap });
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

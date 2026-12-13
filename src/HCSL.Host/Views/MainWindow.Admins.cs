using HCSL.Core;
using HCSL.Frontend;
using TKCode.Arc;

namespace HCSL.Host.Views;

/// <summary>Admin grants and online-player shortcuts.</summary>
public partial class MainWindow
{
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

using Avalonia.Controls;
using Avalonia.Layout;
using HCSL.Core;
using TKCode.Arc;
using TKCode.Arc.DesignTokens;
using HCSL.UI.Shared.Controls;

namespace HCSL.Host.Views;

public partial class MainWindow
{
    public async Task<bool> EditPresetAsync(string title, PresetDefinition? original, bool nameOnly,
        Func<PresetDefinition, Task<string?>> save)
    {
        var compact = original is null || nameOnly;
        var content = new StackPanel();
        ArcTokens.Bind(content, StackPanel.SpacingProperty, ArcDesignTokenKind.Space3);
        if (compact) content.Classes.Add("instance-editor");
        var heading = new TextBlock { Text = title };
        ArcTokens.Bind(heading, TextBlock.FontSizeProperty, ArcDesignTokenKind.TypeLG);
        content.Children.Add(heading);
        var name = new Input
        {
            Text = nameOnly ? (original?.Name ?? "") + " 副本" : original?.Name ?? "",
            Label = "预设名称（1–80 字符）", IsLabelVisible = false,
            PlaceholderText = "预设名称（1–80 字符）", MaxLength = 80,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var map = new Input { Text = original?.Map ?? "de_dust2", PlaceholderText = "地图名或单张工坊 ID", Width = 300 };
        var mapKind = new Select { ItemsSource = new[] { "普通地图", "工坊地图 ID" }, SelectedIndex = (int)(original?.MapKind ?? ServerMapKind.Standard), Width = 140 };
        var type = new Input { Text = (original?.GameType ?? 0).ToString() };
        var mode = new Input { Text = (original?.GameMode ?? 1).ToString() };
        void Field(string label, Control field) { content.Children.Add(new TextBlock { Text = label }); content.Children.Add(field); }
        if (compact) content.Children.Add(new ElevatedSurface(name) { HorizontalAlignment = HorizontalAlignment.Stretch });
        else Field("预设名称", name);
        if (!compact)
        {
            var mapRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            mapRow.Children.Add(mapKind); mapRow.Children.Add(map);
            Field("启动地图：来源 / 名称或 ID", mapRow);
            Field("game_type（0–10）", type); Field("game_mode（0–100）", mode);
        }
        if (!compact)
            content.Children.Add(new TextBlock { Text = "保存后下次启动按需部署；不会立即换图。VAC 偏好保留原值，实际 VAC 仍关闭。工坊仅接受单张地图 ID；可用性与下载结果由 CS2 验证。", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        void ShowError(string detail) => InstanceNotifications.Show(new ToastOptions
        {
            Title = "预设未保存", Description = detail, Kind = ToastKind.Error
        });
        while (await ShowOverlayAsync(content, ["取消", "保存"]) == 1)
        {
            try
            {
                var draft = (original ?? new PresetDefinition(1, Guid.Empty, 1, "")) with { Name = (name.Text ?? "").Trim() };
                if (!compact)
                {
                    if (!int.TryParse(type.Text, out var gameType) || !int.TryParse(mode.Text, out var gameMode))
                        throw new InstanceException("HCSL-PRESET-INVALID", "game_type / game_mode 必须为整数。");
                    draft = draft with { Map = (map.Text ?? "").Trim(), MapKind = (ServerMapKind)mapKind.SelectedIndex, GameType = gameType, GameMode = gameMode };
                }
                InstanceRules.Preset(draft);
                var failure = await save(draft);
                if (failure is null) return true;
                ShowError(failure);
            }
            catch (InstanceException e) { ShowError(e.Code + ": " + e.Message); }
        }
        return false;
    }
}

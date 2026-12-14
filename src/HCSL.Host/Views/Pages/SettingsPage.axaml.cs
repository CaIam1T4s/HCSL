using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace HCSL.Host.Views.Pages;

public partial class SettingsPage : UserControl
{
    private readonly (string Key, Control Heading)[] sections;
    private (string Key, double Offset)? navigationTarget;
    public string ActiveSection { get; private set; } = "appearance";
    public event Action<string>? ActiveSectionChanged;

    public SettingsPage()
    {
        InitializeComponent();
        sections = [("appearance", AppearanceHeading), ("downloads", DownloadsHeading),
            ("maintenance", MaintenanceHeading), ("about", AboutHeading)];
        SettingsScrollViewer.ScrollChanged += (_, _) => RefreshNavigation();
    }

    public void RefreshNavigation()
    {
        if (SettingsScrollViewer.Viewport.Height <= 0) return;
        // A short final section shares the bottom offset with the section above it.
        if (navigationTarget is { } target && Math.Abs(SettingsScrollViewer.Offset.Y - target.Offset) < 0.5)
        {
            SetActiveSection(target.Key);
            return;
        }
        navigationTarget = null;
        var maxOffset = Math.Max(0, SettingsScrollViewer.Extent.Height - SettingsScrollViewer.Viewport.Height);
        var active = SettingsScrollViewer.Offset.Y >= maxOffset - 0.5
            ? sections[^1].Key
            : sections[0].Key;
        if (SettingsScrollViewer.Offset.Y < maxOffset - 0.5)
        {
            foreach (var section in sections)
            {
                if (section.Heading.TranslatePoint(default, SettingsContent) is not { } position ||
                    position.Y > SettingsScrollViewer.Offset.Y + 0.5) continue;
                active = section.Key;
            }
        }
        SetActiveSection(active);
    }

    private void SetActiveSection(string key)
    {
        if (key == ActiveSection) return;
        ActiveSection = key;
        ActiveSectionChanged?.Invoke(key);
    }

    public void ShowSection(string key)
    {
        var section = sections.FirstOrDefault(section => section.Key == key);
        if (section.Heading is not { } heading || heading.TranslatePoint(default, SettingsContent) is not { } position) return;
        var offset = Math.Min(position.Y, Math.Max(0, SettingsScrollViewer.Extent.Height - SettingsScrollViewer.Viewport.Height));
        navigationTarget = (section.Key, offset);
        SettingsScrollViewer.Offset = new Vector(0, offset);
        SetActiveSection(section.Key);
    }

    public void ShowDownloadSettings() => ShowSection("downloads");
    private HCSL.Host.ViewModels.ShellViewModel? Model => DataContext as HCSL.Host.ViewModels.ShellViewModel;
    private async void RecoverDownload(object? sender, RoutedEventArgs e)
    {
        if (Model is { } model && model.SteamCmd.CanStart) await model.SteamCmd.RecoverAsync();
    }
    private async void CheckBaseline(object? sender, RoutedEventArgs e)
    {
        if (Model is { } model && model.Baseline.CanRefresh) await model.Baseline.RefreshStatusAsync();
    }
    private async void RebuildBaseline(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model || !model.Baseline.CanRefresh || TopLevel.GetTopLevel(this) is not MainWindow owner) return;
        if (await owner.ChooseAsync("重建启动基线", "将重新校验当前内容库中的服务端文件并重建部署校验记录。不会启动服务器。", "取消", "校验并重建") != 1) return;
        await model.Baseline.RefreshBaselineAsync();
        await owner.ChooseAsync("启动基线", model.Baseline.StatusText, "返回");
    }

    private async void ChooseBackground(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window) return;
        try
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择窗口背景", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("背景图片")
                { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }]
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            window.SetBackground(stream);
            BackgroundStatus.Text = $"当前背景：{files[0].Name}（本次会话）";
            BackgroundStatus.IsVisible = true;
        }
        catch (Exception)
        {
            BackgroundStatus.Text = "无法读取图片，请选择有效的 PNG 或 JPEG 文件。";
            BackgroundStatus.IsVisible = true;
        }
    }

    private void ResetBackground(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window) window.ResetBackground();
        BackgroundStatus.Text = "";
        BackgroundStatus.IsVisible = false;
    }
}

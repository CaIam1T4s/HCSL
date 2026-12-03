using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace HCSL.Host.Views.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
#if DEBUG
        if (OperatingSystem.IsWindows())
        {
            var button = new TKCode.Arc.Button { Content = "验证 CS2 开服并自动停服（Debug）", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var shared = new TKCode.Arc.Button { Content = "验证共享 VPK 部署（Debug）", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var status = new TextBlock { Text = "选择现有 CS2 安装进行本机测试。共享 VPK 测试会创建并清理同卷临时运行目录，请先暂停 Steam 的 CS2 更新。", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            button.Click += async (_, _) => await RunDebugCs2ProbeAsync(status, sharedVpk: false);
            shared.Click += async (_, _) => await RunDebugCs2ProbeAsync(status, sharedVpk: true);
            DeveloperActions.Children.Add(button);
            DeveloperActions.Children.Add(shared);
            DeveloperActions.Children.Add(status);
            DeveloperActions.IsVisible = true;
        }
#endif
    }

#if DEBUG
    private async Task RunDebugCs2ProbeAsync(TextBlock status, bool sharedVpk)
    {
        if (TopLevel.GetTopLevel(this) is not { } window || Environment.ProcessPath is not { } host) return;
        DeveloperActions.IsEnabled = false;
        try
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 game/bin/win64/cs2.exe", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("CS2 可执行文件") { Patterns = ["cs2.exe"] }]
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } executable) return;
            status.Text = sharedVpk ? "正在部署临时共享 VPK 目录，测试后会自动停服并清理…" : "正在测试 CS2，完成后会自动停服…";
            var start = new System.Diagnostics.ProcessStartInfo(host)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8
            };
            if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(typeof(SettingsPage).Assembly.Location);
            start.ArgumentList.Add(sharedVpk ? "--debug-cs2-shared-vpk-probe" : "--debug-cs2-console-probe");
            start.ArgumentList.Add(executable);
            using var helper = System.Diagnostics.Process.Start(start) ?? throw new IOException("无法启动测试进程。");
            var result = (await helper.StandardOutput.ReadToEndAsync()).Trim();
            await helper.WaitForExitAsync();
            status.Text = result.Length == 0 ? $"测试进程未返回结果（退出码 {helper.ExitCode}）。" : result;
        }
        catch (Exception error) { status.Text = $"测试失败：{error.Message}"; }
        finally { DeveloperActions.IsEnabled = true; }
    }
#endif

    public void ShowDownloadSettings() => DownloadSettingsSection.BringIntoView();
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
                Title = "选择首页背景", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("背景图片")
                { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }]
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            window.SetBackground(stream);
            BackgroundStatus.Text = $"当前背景：{files[0].Name}（本次会话）";
        }
        catch (Exception)
        {
            BackgroundStatus.Text = "无法读取图片，请选择有效的 PNG 或 JPEG 文件。";
        }
    }

    private void ResetBackground(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window) window.ResetBackground();
        BackgroundStatus.Text = "当前使用默认背景";
    }
}

#if DEBUG
using System.Diagnostics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ArcButton = TKCode.Arc.Button;

namespace HCSL.Host.Views.Pages;

internal sealed class SharedVpkDebugPanel : StackPanel
{
    private string? executable;
    internal bool IsBusy => Children.OfType<Slot>().Any(slot => slot.IsBusy);

    public SharedVpkDebugPanel()
    {
        Spacing = 8;
        var heading = new TextBlock { Text = "共享 VPK 测试实例（Debug）" };
        heading.Classes.Add("subheading");
        var source = new TextBlock { Text = "先选择同卷 Steam CS2 安装。测试期间请暂停 Steam 更新。", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var choose = new ArcButton { Content = "选择 CS2 来源", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        var a = new Slot("A", "de_dust2 · 27025", () => executable);
        var b = new Slot("B", "de_mirage · 27026", () => executable);
        choose.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not { } window) return;
            choose.IsEnabled = false;
            try
            {
                var rows = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "选择 Steam 安装中的 game/bin/win64/cs2.exe", AllowMultiple = false,
                    FileTypeFilter = [new FilePickerFileType("CS2 可执行文件") { Patterns = ["cs2.exe"] }]
                });
                if (rows.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
                executable = path;
                source.Text = path;
                a.Refresh(); b.Refresh();
            }
            catch (Exception error) { source.Text = $"无法选择来源：{error.Message}"; }
            finally { choose.IsEnabled = true; }
        };
        Children.Add(heading); Children.Add(choose); Children.Add(source); Children.Add(a); Children.Add(b);
    }

    private sealed class Slot : StackPanel
    {
        private readonly string id;
        private readonly Func<string?> getSource;
        private readonly ArcButton deploy = new() { Content = "部署" };
        private readonly ArcButton start = new() { Content = "启动" };
        private readonly ArcButton status = new() { Content = "status" };
        private readonly ArcButton stop = new() { Content = "停服" };
        private readonly ArcButton delete = new() { Content = "删除测试部署" };
        private readonly TextBlock message = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        private Process? session;
        private bool busy, stopping;
        internal bool IsBusy => busy;

        public Slot(string id, string description, Func<string?> getSource)
        {
            this.id = id;
            this.getSource = getSource;
            Spacing = 6;
            Children.Add(new TextBlock { Text = $"槽位 {id} · {description}" });
            var actions = new WrapPanel();
            foreach (var button in new[] { deploy, start, status, stop, delete }) actions.Children.Add(button);
            Children.Add(actions); Children.Add(message);
            deploy.Click += async (_, _) => await RunAsync("deploy");
            start.Click += async (_, _) => await RunAsync("start");
            delete.Click += async (_, _) => await RunAsync("delete");
            status.Click += async (_, _) => await SendAsync("status");
            stop.Click += async (_, _) => await SendAsync("quit");
            Refresh();
        }

        public void Refresh()
        {
            deploy.IsEnabled = start.IsEnabled = delete.IsEnabled = !busy && getSource() is not null;
            status.IsEnabled = stop.IsEnabled = session is not null && !stopping;
        }

        private async Task SendAsync(string command)
        {
            if (session is not { } process) return;
            try
            {
                if (command == "quit") { stopping = true; Refresh(); message.Text = "正在停服…"; }
                await process.StandardInput.WriteLineAsync(command);
                await process.StandardInput.FlushAsync();
            }
            catch (Exception error) { message.Text = error.Message; }
        }

        private async Task RunAsync(string operation)
        {
            if (busy || getSource() is not { } source || Environment.ProcessPath is not { } host) return;
            busy = true; Refresh();
            try
            {
                message.Text = operation switch { "deploy" => "正在部署…", "delete" => "正在清理测试部署…", _ => "正在启动…" };
                var args = new ProcessStartInfo(host)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                    args.ArgumentList.Add(typeof(SharedVpkDebugPanel).Assembly.Location);
                args.ArgumentList.Add("--debug-cs2-shared-vpk-runtime");
                args.ArgumentList.Add(operation); args.ArgumentList.Add(source); args.ArgumentList.Add(id);
                using var process = Process.Start(args) ?? throw new IOException("无法启动测试进程。");
                var received = false;
                while (await process.StandardOutput.ReadLineAsync() is { } line)
                {
                    received = true;
                    message.Text = line;
                    if (operation == "start" && line.Contains("已就绪 ·", StringComparison.Ordinal))
                    { session = process; Refresh(); }
                }
                await process.WaitForExitAsync();
                if (!received) message.Text = $"测试进程未返回结果（退出码 {process.ExitCode}）。";
            }
            catch (Exception error) { message.Text = $"测试失败：{error.Message}"; }
            finally { session = null; busy = stopping = false; Refresh(); }
        }
    }
}
#endif

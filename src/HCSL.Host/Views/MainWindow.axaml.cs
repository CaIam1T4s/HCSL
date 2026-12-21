using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using HCSL.UI.Shared.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;
using HCSL.Host.ViewModels;
using Avalonia.Layout;
using HCSL.Core;
using HCSL.Infrastructure.Platform;

namespace HCSL.Host.Views;

public partial class MainWindow : ArcWindow
{
    private Bitmap? _background;
    private LShapedFrostedChrome? shellChrome;
    private ShellViewModel? chromeModel;
    private TaskCompletionSource<int>? prompt;
    private readonly SemaphoreSlim promptGate = new(1, 1);
    private bool windowClosed;
    public event Action<bool>? PromptVisibilityChanged;
    private bool allowExit, closingFlow;
    internal Func<Task>? ShutdownIdleDaemon { get; init; }
    public MainWindow()
    {
        InitializeComponent();
        HomeLaunchPage.LaunchAvailabilityChanged += UpdateScopeFooter;
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ShellViewModel shell) shell.RefreshSystemMemoryUsage();
        };
        // Size the client title bar before installing the native frame.
        UpdateTitleBarHeight();
        if (OperatingSystem.IsWindows())
        {
            Classes.Add("windows-caption");
            WindowDecorations = Avalonia.Controls.WindowDecorations.Full;
            // Let one layer own the DWM margins. Avalonia's extended-client-area mode
            // can replace the margins that the custom Win32 frame uses for its shadow.
            ExtendClientAreaToDecorationsHint = false;
            if (TryGetPlatformHandle() is not { Handle: var handle } ||
                !WindowsBorderlessFrame.TryAttach(handle))
            {
                ExtendClientAreaTitleBarHeightHint = 0;
                ExtendClientAreaToDecorationsHint = true;
            }
        }
        Opened += (_, _) => ScalingChanged += (_, _) => UpdateTitleBarHeight();
        InitializeHomeShell();
#if DEBUG
        AddDebugToolsEntry();
#endif
        // This trial keeps the fixed-width legacy shell; do not let Arc's Ctrl+B shortcut collapse only its contents.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.B && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta &&
                e.Source is Avalonia.Visual source && MainSidebar.IsVisualAncestorOf(source))
                e.Handled = true;
        }, RoutingStrategies.Tunnel);
        MainSidebar.SizeChanged += (_, _) => UpdateChrome();
        DataContextChanged += (_, _) => SetChromeModel(DataContext as ShellViewModel);
        SettingsPageView.ActiveSectionChanged += key => SettingsSidebar.SelectedKey = key;
        ScopeTitleTransition.TransitionCompleted += ScopeTitleTransitionCompleted;
        SettingsPageView.RefreshNavigation();
        Closed += (_, _) => { windowClosed = true; ScopeTitleTransition.TransitionCompleted -= ScopeTitleTransitionCompleted; shellChrome = null; SetChromeModel(null); prompt?.TrySetResult(-1); ReleaseBackground(); };
        Closing += OnClosing;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && prompt is not null) { prompt.TrySetResult(-1); e.Handled = true; }
        };
    }

#if DEBUG
    private Window? debugToolsWindow;

    private void AddDebugToolsEntry()
    {
        var entry = new TKCode.Arc.Button { Content = "调试工具", Variant = ButtonVariant.Ghost, Margin = new Thickness(12, 0, 0, 0) };
        entry.Click += (_, _) => OpenDebugTools();
        MainSidebarFooter.Children.Add(entry);
    }

    private void OpenDebugTools()
    {
        if (debugToolsWindow is { } existing) { existing.Activate(); return; }
        var tools = new StackPanel { Spacing = 12, Margin = new Thickness(24) };
        var window = new Window
        {
            Title = "HCSL · 调试工具", Width = 420, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = tools
        };
        var migration = new TKCode.Arc.Button { Variant = ButtonVariant.Secondary };
        var detail = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        detail.Classes.Add("muted");
        tools.Children.Add(detail);
        tools.Children.Add(migration);
        var model = Servers;
        var directoryMigration = new TKCode.Arc.Button { Content = "迁移实例和预设", Variant = ButtonVariant.Secondary };
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            var results = new StackPanel { Spacing = 8 };
            var loading = new SkeletonMorph
            {
                IsLoading = true, IsVisible = false, LoadingLabel = "正在迁移目录",
                Content = new MorphBlock { SkeletonWidth = 240, Lines = 1, LineHeight = 20 }
            };
            var directoryMigrationDetail = new TextBlock
            {
                Text = "Linux 会迁移符合条件的现有运行目录；Windows 会重新部署。迁移不会启动服务器。",
                TextWrapping = Avalonia.Media.TextWrapping.Wrap
            };
            directoryMigrationDetail.Classes.Add("muted");
            tools.Children.Add(directoryMigrationDetail);
            tools.Children.Add(directoryMigration);
            tools.Children.Add(loading);
            tools.Children.Add(new ScrollViewer { MaxHeight = 240, Content = results });
            directoryMigration.Click += async (_, _) =>
            {
                if (model?.CanCreate != true) return;
                results.Children.Clear();
                loading.IsVisible = true;
                try
                {
                    await model.MigrateDirectoryNamesAsync(message => results.Children.Add(new TextBlock
                    { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }));
                }
                finally { loading.IsVisible = false; Refresh(); }
            };
        }
        void Refresh()
        {
            var selected = model?.Selected?.Entry.Definition;
            detail.Text = selected is null ? "未选择实例" : $"当前实例：{selected.Name} · 布局 v{selected.LayoutVersion}";
            migration.Content = "迁移旧布局";
            migration.IsEnabled = model?.CanMigrateLayout == true;
            directoryMigration.IsEnabled = model?.CanCreate == true;
        }
        void ModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
        if (model is not null) model.PropertyChanged += ModelChanged;
        migration.Click += async (_, _) =>
        {
            if (model?.CanMigrateLayout != true || model.Selected?.Entry.Definition is not { } instance) return;
            window.Hide();
            try
            {
                if (await ChooseAsync("迁移实例布局", $"迁移“{instance.Name}”的旧目录布局；旧目录归档，共用安装不变。", "取消", "迁移") != 1 ||
                    model.Selected?.Entry.Definition is not { } current || current.Id != instance.Id || current.Revision != instance.Revision) return;
                if (await model.MigrateLayoutAsync()) ShowInstanceNotification("布局已迁移", null, ToastKind.Success);
                else ShowInstanceNotification("迁移失败", model.Error);
            }
            finally { if (!windowClosed && ReferenceEquals(debugToolsWindow, window)) window.Show(this); }
        };
        window.Closed += (_, _) =>
        {
            if (model is not null) model.PropertyChanged -= ModelChanged;
            debugToolsWindow = null;
        };
        debugToolsWindow = window;
        Refresh();
        window.Show(this);
    }
#endif

    private void UpdateTitleBarHeight()
    {
        if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { Handle: var handle } &&
            WindowsBorderlessFrame.GetTitleBarHeight(handle) is { } height)
            ShellTitleBar.Height = height;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<Border>("PART_Root") is { } root)
            root.BorderThickness = default;
        shellChrome = e.NameScope.Find<LShapedFrostedChrome>("PART_ShellChrome");
        UpdateChrome();
    }

    private void SetChromeModel(ShellViewModel? model)
    {
        if (chromeModel is not null) chromeModel.PropertyChanged -= ChromeModelChanged;
        chromeModel = model;
        if (chromeModel is not null) chromeModel.PropertyChanged += ChromeModelChanged;
        UpdateChrome();
    }

    private void ChromeModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(ShellViewModel.SidebarBlurRadius) or nameof(ShellViewModel.SidebarTintOpacity))
            UpdateChrome();
    }

    private void UpdateChrome()
    {
        if (shellChrome is not { } chrome) return;
        if (MainSidebar is not null) chrome.SidebarWidth = MainSidebar.Bounds.Width;
        if (chromeModel is { } model)
        {
            chrome.BlurRadius = model.SidebarBlurRadius;
            chrome.TintOpacity = model.SidebarTintOpacity;
        }
        else
        {
            chrome.ClearValue(LShapedFrostedChrome.BlurRadiusProperty);
            chrome.ClearValue(LShapedFrostedChrome.TintOpacityProperty);
        }
    }

    private void SidebarItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        if (DataContext is ShellViewModel shell && e.Item.Key is { } route)
            shell.NavigateCommand.Execute(route);
    }

    private void SettingsSidebarItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        if (e.Item.Key is { } key) SettingsPageView.ShowSection(key);
    }

    internal Task OpenFrameworkDownloadsAsync(string frameworkId, Guid instanceId, Guid presetId, string? presetVersion)
    {
        if (DataContext is not ShellViewModel shell || shell.DownloadsBlocked) return Task.CompletedTask;
        shell.OpenPresetFrameworkCatalog();
        return shell.IsPresetFrameworkCatalog
            ? Downloads.OpenFrameworkCatalogAsync(frameworkId, (instanceId, presetId), presetVersion)
            : Task.CompletedTask;
    }

    public void OpenDownloadSettings()
    {
        if (DataContext is not ShellViewModel model || model.DownloadsBlocked) return;
        model.NavigateCommand.Execute("settings");
        Avalonia.Threading.Dispatcher.UIThread.Post(() => SettingsPageView.ShowDownloadSettings(), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    public void SetDownloadsBlocked(bool blocked)
    {
        if (DataContext is ShellViewModel model)
        {
            model.DownloadsBlocked = blocked;
            model.Servers.DownloadsInProgress = blocked;
        }
        MainSidebar.IsEnabled = !blocked;
        ShellTitleBar.IsEnabled = !blocked;
        PromptVisibilityChanged?.Invoke(blocked);
    }

    public Task<int> ChooseAsync(string title, string text, params string[] choices)
    {
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = title, FontSize = 20 });
        content.Children.Add(new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        return ShowOverlayAsync(content, choices);
    }
    public async Task<bool> EditInstanceAsync(InstanceDefinition? original, Func<HCSL.Frontend.HostInstanceDraft, Task<string?>> save, bool nameOnly = false)
    {
        var content = new StackPanel();
        content.Classes.Add("instance-editor");
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var heading = new StackPanel { Spacing = 4 };
        heading.Children.Add(new TextBlock { Text = original is null ? "创建实例" : nameOnly ? "重命名实例" : "编辑实例", FontSize = 20 });
        var subtitle = new TextBlock { Text = nameOnly ? "设置新的实例名称。" : "设置实例名称和游戏端口。", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        subtitle.Classes.Add("muted");
        heading.Children.Add(subtitle);
        header.Children.Add(heading);
        var close = new TKCode.Arc.Button { Content = "×", Variant = ButtonVariant.Ghost, Width = 32, Height = 32,
            MinWidth = 0, MinHeight = 0, Padding = default, FontSize = 20 };
        Avalonia.Automation.AutomationProperties.SetName(close, "关闭对话框");
        close.Click += (_, _) =>
        {
            if (ReferenceEquals(DialogContent.Content, content)) prompt?.TrySetResult(0);
        };
        var closeSurface = new ElevatedSurface(close) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 0, 0, 0) };
        Grid.SetColumn(closeSurface, 1);
        header.Children.Add(closeSurface);
        content.Children.Add(header);
        var divider = new Border { Margin = new Thickness(-24, 0, -24, 0) };
        divider.Classes.Add("instance-editor-divider");
        content.Children.Add(divider);
        var name = new Input { Text = original?.Name ?? "", Label = "实例名称（1–80 字符）", IsLabelVisible = false, MaxLength = 80, PlaceholderText = "实例名称（1–80 字符）" };
        var port = new Input { Text = (original?.GamePort ?? 27015).ToString(), Label = "端口", IsLabelVisible = false, PlaceholderText = "端口" };
        void ShowEditorError(string detail) => InstanceNotifications.Show(new ToastOptions
        {
            Title = original is null ? "无法创建实例" : "无法保存实例", Description = detail, Kind = ToastKind.Error
        });
        void Field(string label, Control field) { content.Children.Add(new TextBlock { Text = label }); content.Children.Add(field); }
        content.Children.Add(new ElevatedSurface(name));
        if (!nameOnly) content.Children.Add(new ElevatedSurface(port));
        if (original is not null && !nameOnly)
        {
            var address = new Input { Text = (DataContext as ShellViewModel)?.Servers.ConnectionAddressText is { Length: > 0 } addresses ? addresses : "未知，请刷新实例列表", IsReadOnly = true };
            Field("本机连接地址（自动识别，只读）", address);
            content.Children.Add(new TextBlock { Text = "本机网卡地址仅供连接参考，不保证可达或限制访问。127.0.0.1 仅供本机客户端使用；访问控制请配置防火墙。", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        }
        TKCode.Arc.Checkbox? useClient = null;
        string? clientExecutable = null;
        if (original is null && OperatingSystem.IsWindows())
        {
            var clientLabel = new TextBlock { Text = "使用现有 CS2 客户端" };
            clientLabel.Classes.Add("client-mode-label");
            useClient = new TKCode.Arc.Checkbox { Content = clientLabel, IsEnabled = true };
            var source = new Grid { MaxWidth = 272, ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, IsVisible = false };
            var pathButton = new TKCode.Arc.Button
            {
                Content = "-", LabelSwapMode = TKCode.Arc.Primitives.ContentSwapMode.BlurSwap,
                Variant = ButtonVariant.Ghost, IsEnabled = false,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 0), MinWidth = 0, ClipToBounds = true
            };
            Avalonia.Automation.AutomationProperties.SetName(pathButton, "复制完整客户端路径");
            pathButton.Click += async (_, _) =>
            {
                if (clientExecutable is not { } path) return;
                try
                {
                    var clipboard = Clipboard ?? throw new InvalidOperationException("剪贴板不可用。");
                    await clipboard.SetTextAsync(path);
                    InstanceNotifications.Show(new ToastOptions { Title = "已复制客户端路径", Kind = ToastKind.Success });
                }
                catch (Exception)
                {
                    InstanceNotifications.Show(new ToastOptions { Title = "无法复制客户端路径", Kind = ToastKind.Error });
                }
            };
            string? pathLabel = null;
            void RevealPathLabel() => HCSL.UI.Shared.Services.ContentSwapLifecycle.Reveal(pathButton, () => pathLabel);
            void ShowClientPath(string path)
            {
                clientExecutable = path;
                var root = System.IO.Path.GetPathRoot(path) ?? "";
                var file = System.IO.Path.GetFileName(path);
                var prefixLength = Math.Min(path.Length - file.Length, 18);
                pathLabel = path.Length <= 28 ? path : $"{path[..Math.Max(root.Length, prefixLength)]}…\\{file}";
                RevealPathLabel();
                pathButton.IsEnabled = true;
                var dataRoot = InstanceLibraryConnection?.Workspace?.DataRoot ??
                    (DataContext as HCSL.Host.ViewModels.ShellViewModel)?.SteamCmd.DataRoot ?? "";
                var sameVolume = WindowsCs2ClientLocator.IsSameVolume(dataRoot, path);
                useClient.IsEnabled = sameVolume;
                if (!sameVolume) useClient.IsChecked = false;
                Avalonia.Automation.AutomationProperties.SetHelpText(useClient, sameVolume ? null :
                    "当前实例库与 CS2 客户端不在同一盘符中，请在 Steam 库中右键 CS2->管理->浏览本地文件查看 CS2 安装盘符");
                if (!sameVolume)
                    InstanceNotifications.Show(new ToastOptions
                    {
                        Title = "客户端模式不可用",
                        Description = "实例库与 CS2 客户端必须位于同一盘符。请在 Steam 库中右键 CS2，选择“管理”>“浏览本地文件”查看安装位置。",
                        Kind = ToastKind.Warning
                    });
            }
            var choose = new TKCode.Arc.Button
            {
                Content = new LucideIcon { Kind = LucideIconKind.FolderOpen, Size = 16 },
                Variant = ButtonVariant.Secondary, Width = 34, Height = 34, MinWidth = 0, Padding = default
            };
            Avalonia.Automation.AutomationProperties.SetName(choose, "选择 CS2 可执行文件");
            Grid.SetColumn(choose, 1);
            source.Children.Add(pathButton);
            source.Children.Add(choose);
            content.Children.Add(useClient);
            content.Children.Add(source);
            useClient.IsCheckedChanged += (_, _) =>
            {
                source.IsVisible = useClient.IsChecked == true;
                if (source.IsVisible) RevealPathLabel();
                else pathButton.Content = "-";
            };
            _ = Task.Run(WindowsCs2ClientLocator.Find).ContinueWith(task =>
            {
                if (task.Status == TaskStatus.RanToCompletion && clientExecutable is null && task.Result is { } detected)
                    ShowClientPath(detected);
            }, TaskScheduler.FromCurrentSynchronizationContext());
            choose.Click += async (_, _) =>
            {
                try
                {
                    var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = "选择 Steam 安装中的 game/bin/win64/cs2.exe", AllowMultiple = false,
                        FileTypeFilter = [new FilePickerFileType("CS2 可执行文件") { Patterns = ["cs2.exe"] }]
                    });
                    if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
                    ShowClientPath(path);
                }
                catch (Exception e) { ShowEditorError($"无法选择客户端：{e.Message}"); }
            };
        }
        while (await ShowOverlayAsync(content, ["取消", "保存"]) == 1)
        {
            try
            {
                if (!int.TryParse(port.Text, out var number)) throw new InstanceException("HCSL-INSTANCE-PORT", "端口必须为 1–65535 的整数。");
                var draft = new HCSL.Frontend.HostInstanceDraft(name.Text ?? "", number, nameOnly ? original?.Network : null);
                if (useClient?.IsChecked == true)
                    draft = draft with { ClientExecutable = clientExecutable ?? throw new InstanceException(
                        "HCSL-INSTANCE-CLIENT-SOURCE", "请先选择客户端 cs2.exe。") };
                HCSL.Frontend.HostServerController.ValidateDraft(draft);
                var failure = await save(draft);
                if (failure is null) return true;
                ShowEditorError(failure);
            }
            catch (InstanceException e) { ShowEditorError(e.Code + ": " + e.Message); }
        }
        return false;
    }
    public async Task<string?> PasswordAsync(string name, bool hasPassword)
    {
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = "实例入服密码 · " + name, FontSize = 20 });
        content.Children.Add(new TextBlock { Text = $"当前：{(hasPassword ? "已设置" : "无密码")}。旧值不回显；先停服，下次启动生效。空输入不会清除。", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var input = new PasswordField { PlaceholderText = "输入新密码" };
        content.Children.Add(input);
        var result = await ShowOverlayAsync(content, ["取消", "设置 / 替换", "清除密码"]);
        var value = input.Text ?? ""; input.Text = "";
        if (result == 2)
            return await ChooseAsync("清除入服密码", "下次启动后不再要求密码。确定清除？", "取消", "清除") == 1 ? "" : null;
        if (result != 1) return null;
        if (value.Length == 0) { await ChooseAsync("未保存", "请输入新密码，或使用清除按钮。", "返回"); return null; }
        try { InstanceRules.Password(value); return value; }
        catch (InstanceException e) { await ChooseAsync("密码无效", e.Message, "返回"); return null; }
    }
    private async Task<int> ShowOverlayAsync(StackPanel content, string[] choices, bool hideConsole = true)
    {
        // Async server failures must not be silently discarded while another prompt is open.
        await promptGate.WaitAsync();
        try { return windowClosed ? -1 : await ShowOverlayCoreAsync(content, choices, hideConsole); }
        finally { promptGate.Release(); }
    }
    private async Task<int> ShowOverlayCoreAsync(StackPanel content, string[] choices, bool hideConsole)
    {
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        prompt = completion;
        var isInstanceEditor = content.Classes.Contains("instance-editor");
        var isCollectionPreview = content.Classes.Contains("workshop-collection-preview");
        var isClientNotice = content.Classes.Contains("client-start-notice");
        var elevatedFooter = isInstanceEditor || isClientNotice;
        DialogSurface.Width = isCollectionPreview ? 560 : isInstanceEditor ? 320 : double.NaN;
        DialogSurface.MaxWidth = isCollectionPreview ? 560 : isInstanceEditor ? 320 : 640;
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal,
            HorizontalAlignment = elevatedFooter ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        TKCode.Arc.Button? firstButton = null;
        TKCode.Arc.Button? delayedConfirm = null;
        for (var i = 0; i < choices.Length; i++)
        {
            var index = i;
            var isSave = elevatedFooter && i == choices.Length - 1;
            var button = new TKCode.Arc.Button { Content = choices[i], Variant = isSave ? ButtonVariant.Primary : ButtonVariant.Secondary,
                IsDefault = isSave, Margin = elevatedFooter ? default : new Thickness(0, 0, 8, 8) };
            if (isSave) button.Classes.Add("instance-save");
            if (isClientNotice && isSave) { button.IsEnabled = false; delayedConfirm = button; }
            firstButton ??= button;
            button.Click += (_, _) => completion.TrySetResult(index);
            if (elevatedFooter) buttons.Children.Add(new ElevatedSurface(button) { Height = 32, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(i == 0 ? 0 : 8, 8, 0, 0) });
            else buttons.Children.Add(button);
        }
        Control footer = buttons;
        if (isClientNotice)
        {
            var remember = content.Children.OfType<TKCode.Arc.Checkbox>().Single();
            content.Children.Remove(remember);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
            remember.VerticalAlignment = VerticalAlignment.Center;
            buttons.Margin = new Thickness(0, -8, 0, 0);
            Grid.SetColumn(buttons, 1);
            row.Children.Add(remember);
            row.Children.Add(buttons);
            footer = row;
        }
        content.Children.Add(footer);
        DialogContent.Content = content; DialogOverlay.IsVisible = true; ShellContent.IsEnabled = false;
        DialogPresence.IsPresent = true;
        var delay = delayedConfirm is null ? null : new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        var noticeScroll = isClientNotice ? content.Children.OfType<ScrollViewer>().Single() : null;
        var delayElapsed = false;
        var readToEnd = false;
        void UpdateNoticeGate()
        {
            if (noticeScroll is { } scroll && scroll.Viewport.Height > 0 &&
                scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1)
            {
                if (!readToEnd) delay?.Start();
                readToEnd = true;
            }
            if (delayedConfirm is not null) delayedConfirm.IsEnabled = delayElapsed && readToEnd;
        }
        void NoticeScrolled(object? sender, ScrollChangedEventArgs e) => UpdateNoticeGate();
        if (delay is not null)
        {
            noticeScroll!.ScrollChanged += NoticeScrolled;
            delay.Tick += (_, _) => { delay.Stop(); delayElapsed = true; UpdateNoticeGate(); };
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(prompt, completion)) UpdateNoticeGate();
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        }
        // Owned tool windows stay above their owner on many window managers. Hide
        // them while an in-window confirmation is active so it cannot be obscured.
        if (hideConsole) PromptVisibilityChanged?.Invoke(true);
        Activate();
        var initialFocus = isInstanceEditor ? content.GetVisualDescendants().OfType<Input>().FirstOrDefault() as Control : firstButton;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(prompt, completion)) initialFocus?.Focus();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
        try { return await completion.Task; }
        finally
        {
            delay?.Stop();
            if (noticeScroll is not null) noticeScroll.ScrollChanged -= NoticeScrolled;
            if (!windowClosed) await HCSL.UI.Shared.Services.PresenceLifecycle.HideAsync(DialogPresence);
            else DialogPresence.IsPresent = false;
            content.Children.Remove(footer);
            DialogContent.Content = null; DialogOverlay.IsVisible = false; ShellContent.IsEnabled = true; prompt = null;
            if (hideConsole) PromptVisibilityChanged?.Invoke(false);
        }
    }
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (allowExit)
        {
            // Auxiliary GUI windows have no server ownership. Close them only
            // after exit/cleanup has been confirmed, not on a cancelled attempt.
            foreach (var child in OwnedWindows.ToArray()) child.Close();
            return;
        }
        e.Cancel = true;
        if (closingFlow || prompt is not null || DataContext is not ShellViewModel model || model.DownloadsBlocked) return;
        closingFlow = true;
        try
        {
            var server = model.Servers.Server;
            if (server.Snapshot?.State == ServerState.RecoveryRequired)
            {
                var exit = await ChooseAsync("退出服务端管理",
                    "上次启动未能确认清理完成，需要恢复检查。这不表示服务器仍在运行。退出界面不会尝试停服或清除恢复状态。",
                    "退出界面", "取消");
                if (exit == 0) { allowExit = true; Close(); }
                return;
            }
            var wasActive = server.Active;
            if (!wasActive)
            {
                if (ShutdownIdleDaemon is { } shutdown) await shutdown();
                allowExit = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(Close);
                return;
            }
            var confirmedRun = server.RunId;
            var savedExitAction = model.ExitPromptAction;
            var choice = savedExitAction is "direct" or "stop"
                ? savedExitAction
                : await ShowExitDialogAsync();
            if (choice == "direct") { allowExit = true; Close(); }
            else if (choice == "stop" && wasActive)
            {
                if (server.RunId != confirmedRun) { await ChooseAsync("会话已变化", "请核对新的运行会话后重新选择退出方式。", "返回"); return; }
                if (await model.Servers.StopAndWaitAsync(TimeSpan.FromSeconds(30))) { allowExit = true; Close(); }
                else await ChooseAsync("停服未确认，界面保持打开", server.DetailText, "返回");
            }
        }
        catch (Exception) { await ChooseAsync("退出操作失败", "界面保持打开，请检查宿主状态后重试。", "返回"); }
        finally { closingFlow = false; }
    }

    private async Task<string?> ShowExitDialogAsync()
    {
        ExitDontAskAgain.IsChecked = false;
        PromptVisibilityChanged?.Invoke(true);
        try
        {
            var shown = ExitDialog.ShowAsync(this);
            ExitDialog.Surface?.Classes.Add("exit-dialog");
            var result = await shown as string;
            if (result is "direct" or "stop" && ExitDontAskAgain.IsChecked == true && DataContext is ShellViewModel model)
                model.ExitPromptAction = result;
            return result;
        }
        finally { PromptVisibilityChanged?.Invoke(false); }
    }

    public void SetBackground(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        using var validation = new MemoryStream(bytes);
        var image = new Bitmap(validation);
        try
        {
            if (UserSettings is { } settings)
            {
                using var copy = new MemoryStream(bytes);
                var extension = bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 ? ".jpg" : ".png";
                settings.SaveBackground(copy, extension);
            }
        }
        catch { image.Dispose(); throw; }
        ApplyBackground(image);
    }

    private void ApplyBackground(Bitmap image)
    {
        WindowBackdrop.SetImageSource(this, image);
        Classes.Set("has-wallpaper", true);
        _background?.Dispose();
        _background = image;
        SettingsPageView.UpdateBackgroundReset(true);
    }
    private void ReleaseBackground()
    {
        WindowBackdrop.SetImageSource(this, null);
        Classes.Set("has-wallpaper", false);
        _background?.Dispose();
        _background = null;
    }

    public void ResetBackground()
    {
        UserSettings?.ClearBackground();
        ReleaseBackground();
        SettingsPageView.UpdateBackgroundReset(false);
    }
}

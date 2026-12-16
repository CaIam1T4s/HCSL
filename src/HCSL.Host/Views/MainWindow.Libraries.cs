using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Avalonia.Controls.Documents;
using HCSL.Infrastructure.Storage;
using TKCode.Arc;

namespace HCSL.Host.Views;

public partial class MainWindow
{
    private readonly List<string> inspectedLibraries = [];
    private readonly Dictionary<string, string> libraryNames = [];
    private string? selectedLibrary;
    private bool libraryButtonsReady;
    private int libraryScan;
    internal HCSL.Infrastructure.Storage.UserSettingsSession? UserSettings { get; private set; }
    internal HCSL.Frontend.InstanceLibraryDaemonClient? InstanceLibraryConnection { get; init; }

    internal void AttachUserSettings(HCSL.Infrastructure.Storage.UserSettingsSession session)
    {
        UserSettings = session;
        SettingsPageView.AttachSettings(session);
        if (session.Current.BackgroundAsset.Length > 0)
        {
            try
            {
                using var stream = File.OpenRead(session.Current.BackgroundAsset);
                ApplyBackground(new Avalonia.Media.Imaging.Bitmap(stream));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            { ShowInstanceNotification("无法恢复背景图片", error.Message); }
        }
        selectedLibrary = session.Current.SelectedExternalLibrary;
        foreach (var item in session.Current.ExternalLibraries)
        {
            inspectedLibraries.Add(item.Path);
            libraryNames[item.Path] = item.Name;
        }
    }

    internal async Task RestoreInstanceLibraryAsync()
    {
        if (UserSettings is not { } settings || InstanceLibraryConnection is not { } connection) return;
        if (settings.Current.SelectedExternalLibrary is not { } selected || !inspectedLibraries.Contains(selected)) return;
        try
        {
            if (!Directory.Exists(selected)) throw new DirectoryNotFoundException("实例库目录不存在：" + selected);
            await Task.Run(() => LocalInstanceStore.InspectLibrary(selected));
            connection.Workspace = LibraryWorkspace(selected);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or HCSL.Core.InstanceException)
        {
            selectedLibrary = null;
            ShowInstanceNotification("无法恢复实例库", error.Message);
        }
    }

    private void UpdateLibraryScope(bool visible, bool instanceScope)
    {
        LibrarySidebar.IsVisible = visible;
        MainSidebar.IsVisible = !visible && !instanceScope && DataContext is not HCSL.Host.ViewModels.ShellViewModel { IsSettings: true };
        DefaultInstancesPage.IsVisible = visible;
        if (visible && !libraryButtonsReady) RebuildLibraryButtons();
    }

    private void RebuildLibraryButtons()
    {
        if (!libraryButtonsReady) LibrarySidebar.LayoutUpdated += (_, _) => StyleLibraryPaths();
        libraryButtonsReady = true;
        LibrarySidebar.Resources[TKCode.Arc.DesignTokens.SidebarTokens.Key(TKCode.Arc.DesignTokens.SidebarTokenKind.RowHeight)] = 48d;
        var items = LibrarySidebar.Sections[0].Items;
        if (items.Count == 0)
        {
            string? defaultPath = null;
            try { defaultPath = Path.Combine(UserSettings?.Current.DataRoot ?? LocalPaths.Defaults().DataRoot, "instances"); }
            catch (HCSL.Application.Abstractions.WorkspaceException) { }
            items.Add(new SidebarItem { Key = "default", Label = Format("默认实例库", defaultPath), Icon = ArcIcons.Folder });
            items.Add(new SidebarItem { Key = "add", Label = "添加实例库", Icon = TKCode.Arc.Icons.Lucide.Lucide.Geometry(TKCode.Arc.Icons.Lucide.LucideIconKind.CirclePlus), IsAction = true });
        }
        foreach (var library in inspectedLibraries)
        {
            if (items.Any(item => item.Key == library)) continue;
            var name = Path.GetFileName(library);
            items.Insert(items.Count - 1, new SidebarItem { Key = library, Label = Format(libraryNames.GetValueOrDefault(library, name.Length == 0 ? library : name), library), Icon = ArcIcons.Folder });
        }
        var selection = items.FirstOrDefault(item => item.Key == (selectedLibrary ?? "default")) ?? items.Single(item => item.Key == "default");
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (selection.Key == (selectedLibrary ?? "default") && items.Contains(selection))
                LibrarySidebar.SelectedItem = selection;
        }, Avalonia.Threading.DispatcherPriority.Loaded);

        static string Format(string name, string? path) => path is null ? name : name + "\n" + path;
    }

    private void StyleLibraryPaths()
    {
        foreach (var label in LibrarySidebar.GetVisualDescendants().OfType<TextBlock>())
        {
            if (label.Text is not { } text || text.IndexOf('\n') is not (> 0 and var split)) continue;
            if (!LibrarySidebar.Sections[0].Items.Any(item => item.Label == text)) continue;
            label.Text = null;
            var path = new Run(text[(split + 1)..]) { FontSize = Math.Max(9, label.FontSize - 2) };
            label.Inlines = new InlineCollection { new Run(text[..split]), new LineBreak(), path };
        }
    }

    private async void LibraryItemInvoked(object? sender, SidebarItemInvokedEventArgs e)
    {
        try
        {
            if (e.Item.Key != "add")
            {
                await SelectLibraryAsync(e.Item.Key == "default" ? null : e.Item.Key);
                return;
            }
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择实例库目录", AllowMultiple = false });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var existing = inspectedLibraries.FirstOrDefault(x => string.Equals(x, path, comparison));
            if (existing is not null) { await SelectLibraryAsync(existing); return; }
            var folderName = Path.GetFileName(path);
            var name = await TextAsync("添加实例库", "实例库名称", folderName.Length == 0 ? path : folderName, confirmLabel: "添加");
            if (name is not null) await SelectLibraryAsync(path, name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LibrarySidebar.SelectedKey = selectedLibrary ?? "default";
            ShowInstanceNotification("无法读取实例库", error.Message);
        }
    }

    private async Task SelectLibraryAsync(string? path, string? name = null)
    {
        var request = ++libraryScan;
        var snapshot = path is null ? null : await Task.Run(() => LocalInstanceStore.InspectLibrary(path));
        if (request != libraryScan || windowClosed || DataContext is not HCSL.Host.ViewModels.ShellViewModel { IsInstances: true }) return;
        if (InstanceLibraryConnection is { } connection && Servers is { } servers)
        {
            var previous = connection.Workspace;
            if (servers.Busy || servers.Server.Busy || servers.Server.State == HCSL.Core.ServerState.RecoveryRequired || servers.DownloadsInProgress)
            {
                LibrarySidebar.SelectedKey = selectedLibrary ?? "default";
                ShowInstanceNotification("暂时不能切换实例库", "请完成服务器恢复检查并等待当前下载结束。", ToastKind.Warning);
                return;
            }
            if (servers.Server.LiveInstanceId is not null && connection.RunWorkspace is null)
            {
                var defaults = UserSettings?.Current.Workspace ?? LocalPaths.Defaults();
                connection.RunWorkspace = connection.Workspace ?? new(defaults.SettingsRoot, defaults.DataRoot, defaults.LibraryRoot);
            }
            else if (servers.Server.LiveInstanceId is null) connection.RunWorkspace = null;
            connection.Workspace = path is null ? null : LibraryWorkspace(path);
            await servers.RefreshInstancesAsync();
            if (servers.Error.Length != 0)
            {
                var error = servers.Error;
                connection.Workspace = previous;
                await servers.RefreshInstancesAsync();
                LibrarySidebar.SelectedKey = selectedLibrary ?? "default";
                ShowInstanceNotification("无法切换实例库", error);
                return;
            }
        }
        if (selectedLibrary != path) HomeLaunchPage.InvalidateLaunchPool();
        selectedLibrary = path;
        if (path is not null && !inspectedLibraries.Contains(path))
        {
            inspectedLibraries.Add(path);
            if (name is not null) libraryNames[path] = name;
        }
        try
        {
            UserSettings?.Update(current => current with
            {
                ExternalLibraries = inspectedLibraries.Select(path => new ExternalLibrarySetting(libraryNames.GetValueOrDefault(path, Path.GetFileName(path)), path)).ToArray(),
                SelectedExternalLibrary = selectedLibrary
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { ShowInstanceNotification("实例库选择未保存", error.Message); }
        DefaultInstancesPage.SetLibraryEntries(InstanceLibraryConnection is null ? snapshot?.Instances : null);
        RebuildLibraryButtons();
        UpdateShellStatus();
    }

    private HCSL.Contracts.WorkspacePaths LibraryWorkspace(string path)
    {
        var defaults = UserSettings?.Current.Workspace ?? LocalPaths.Defaults();
        var identity = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity)));
        return new(defaults.SettingsRoot + "-instance-libraries" + Path.DirectorySeparatorChar + key,
            path, defaults.LibraryRoot);
    }
}

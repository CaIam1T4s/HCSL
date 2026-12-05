using Avalonia.Controls;
using Avalonia.Platform.Storage;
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

    private void UpdateLibraryScope(bool visible, bool instanceScope)
    {
        LibrarySidebar.IsVisible = visible;
        MainSidebar.IsVisible = !visible && !instanceScope;
        DefaultInstancesPage.IsVisible = visible && selectedLibrary is null;
        ExternalLibraryPage.IsVisible = visible && selectedLibrary is not null;
        if (visible && !libraryButtonsReady) RebuildLibraryButtons();
    }

    private void RebuildLibraryButtons()
    {
        libraryButtonsReady = true;
        LibrarySidebar.Resources[TKCode.Arc.DesignTokens.SidebarTokens.Key(TKCode.Arc.DesignTokens.SidebarTokenKind.RowHeight)] = 48d;
        var items = LibrarySidebar.Sections[0].Items;
        if (items.Count == 0)
        {
            string? defaultPath = null;
            try { defaultPath = Path.Combine(LocalPaths.Defaults().DataRoot, "instances"); }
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
        var selection = items.Single(item => item.Key == (selectedLibrary ?? "default"));
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (selection.Key == (selectedLibrary ?? "default") && items.Contains(selection))
                LibrarySidebar.SelectedItem = selection;
        }, Avalonia.Threading.DispatcherPriority.Loaded);

        static string Format(string name, string? path) => path is null ? name : name + "\n" + path;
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
        if (request != libraryScan || windowClosed) return;
        selectedLibrary = path;
        if (path is not null && !inspectedLibraries.Contains(path))
        {
            inspectedLibraries.Add(path);
            if (name is not null) libraryNames[path] = name;
        }
        ExternalLibraryEntries.Children.Clear();
        if (snapshot is not null)
        {
            ExternalLibraryEntries.Children.Add(new TextBlock { Text = "实例库预览（只读）", FontSize = 20 });
            ExternalLibraryEntries.Children.Add(new TextBlock { Text = path, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            if (snapshot.Instances.Length == 0)
                ExternalLibraryEntries.Children.Add(new TextBlock { Text = "没有找到 HCSL 实例" });
            foreach (var entry in snapshot.Instances)
                ExternalLibraryEntries.Children.Add(new TextBlock
                {
                    Text = entry.Definition is { } definition ? $"{definition.Name} · {definition.GamePort}" : $"无法读取实例 · {entry.Error}",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                });
        }
        RebuildLibraryButtons();
        UpdateShellStatus();
    }
}

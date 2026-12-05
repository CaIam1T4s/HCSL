using Avalonia.Controls;
using Avalonia.Platform.Storage;
using HCSL.Infrastructure.Storage;
using TKCode.Arc;

namespace HCSL.Host.Views;

public partial class MainWindow
{
    private readonly List<string> inspectedLibraries = [];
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
        items.Clear();
        string? defaultPath = null;
        try { defaultPath = Path.Combine(LocalPaths.Defaults().DataRoot, "instances"); }
        catch (HCSL.Application.Abstractions.WorkspaceException) { }
        items.Add(new SidebarItem { Key = "default", Label = Format("默认实例库", defaultPath), Icon = ArcIcons.Folder });
        foreach (var library in inspectedLibraries)
        {
            var name = Path.GetFileName(library);
            items.Add(new SidebarItem { Key = library, Label = Format(name.Length == 0 ? library : name, library), Icon = ArcIcons.Folder });
        }
        items.Add(new SidebarItem { Key = "add", Label = "添加实例库", IsAction = true });
        LibrarySidebar.SelectedKey = selectedLibrary ?? "default";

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
            await SelectLibraryAsync(inspectedLibraries.FirstOrDefault(x => string.Equals(x, path, comparison)) ?? path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LibrarySidebar.SelectedKey = selectedLibrary ?? "default";
            ShowInstanceNotification("无法读取实例库", error.Message);
        }
    }

    private async Task SelectLibraryAsync(string? path)
    {
        var request = ++libraryScan;
        var snapshot = path is null ? null : await Task.Run(() => LocalInstanceStore.InspectLibrary(path));
        if (request != libraryScan || windowClosed) return;
        selectedLibrary = path;
        if (path is not null && !inspectedLibraries.Contains(path)) inspectedLibraries.Add(path);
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

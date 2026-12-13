using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HCSL.Application.Abstractions;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Host.Views;
using TKCode.Arc;
using TKCode.Arc.Motion;

namespace HCSL.HostTests;

internal sealed class TestSteamPersonas : ISteamPersonaLookup
{
    public Task<string?> ResolveAsync(string steamId64, CancellationToken cancellationToken = default) =>
        Task.FromResult(steamId64 switch
        {
            "76561198000000000" => "Steam persona",
            "76561198000000001" => "Another Steam persona",
            _ => (string?)null
        });
}

internal static class AdminEditorTests
{
    internal static void Run(Window owner, HostServerController model, Guid instance, Guid preset,
        Func<AdminCommand?> lastWrite)
    {
        ArcMotion.SetLevel(owner, ArcMotionLevel.Off);
        CheckMatchzyPermissions(owner);
        var group = new AdminGroupInfo("#hcsl/admin", ["@css/kick", "@custom/unknown"], 50);
        var editor = AdminGroupEditor.ShowAsync(owner, group);
        var choices = Find<TreeTable>(owner, "PermissionChoices");
        Check(choices.IsSelectable && choices.Columns.Count == 2,
            "Permissions must use the native TreeTable checkbox column, not custom cell checkboxes.");
        Check(choices.SelectedKeys?.Contains("@css/kick") == true
            && choices.SelectedKeys.Contains("@custom/unknown"), "Existing and custom flags must be selected.");
        var name = Find<Input>(owner, "PermissionGroupName");
        Check(!name.IsEnabled && name.Text == group.Name, "Existing group names must stay disabled.");
        Check(choices.GetVisualDescendants().OfType<Checkbox>().Any(), "Native TreeTable checkboxes are missing.");
        var selectedRows = choices.GetVisualDescendants().OfType<Panel>()
            .Where(panel => panel.GetType().Name == "TreeTableRow" && panel.Classes.Contains(":selected")).ToArray();
        Check(selectedRows.Length > 0 && selectedRows.All(panel =>
                panel.Background is Avalonia.Media.ISolidColorBrush { Color.A: 0 }),
            "Selected permission rows must stay neutral while native checkboxes retain selection.");
        choices.SelectedKeys = ["@css/ban"];
        Click(owner, "保存");
        Wait(() => editor.IsCompleted);
        Check(editor.GetAwaiter().GetResult() is { Flags: ["@css/ban"] },
            "Saving must read leaf flags from the native selection, not stale row state.");

        var create = AdminGroupEditor.ShowAsync(owner, null);
        Find<Input>(owner, "PermissionGroupName").Text = "#hcsl/new";
        Find<TreeTable>(owner, "PermissionChoices").SelectedKeys = ["@css/kick"];
        Click(owner, "创建");
        Wait(() => create.IsCompleted);
        Check(create.GetAwaiter().GetResult() is { Name: "#hcsl/new", Flags: ["@css/kick"] },
            "Creating a group must save native checkbox selection.");

        var entry = new AdminEntry("76561198000000000", "Stored key", [group.Name], ["@css/chat"], 20, []);
        var snapshot = new AdminListSnapshot(AdminRules.CounterStrikeSharp, "CounterStrikeSharp", true, [],
            [group, new("#hcsl/other", [], null)], [entry], "admin-1", [], AdminRules.CounterStrikeSharpCapabilities);
        var edit = AdminEntryEditor.ShowAsync(owner, model, instance, preset, snapshot, entry);
        var selected = Find<MultiSelect>(owner, "AdminGroups");
        Check(selected.SelectedItems is { IsFixedSize: false, Count: 1 },
            "Editing must use a writable, non-fixed-size MultiSelect selection.");
        var other = ((System.Collections.IEnumerable)selected.ItemsSource!).Cast<SelectOption>()
            .Single(option => Equals(option.Value, "#hcsl/other"));
        selected.SelectedItems!.Add(other);
        selected.SelectedItems.Remove(other);
        selected.SelectedItems.Add(other);
        Check(!owner.GetVisualDescendants().OfType<Input>().Any(input => input.Name == "AdminDisplayName"),
            "Steam names must not appear as a manual input.");
        Click(owner, "保存更改");
        Wait(() => edit.IsCompleted);
        Check(edit.GetAwaiter().GetResult() is not null, "The edited admin must save without a selection exception.");
        Check(lastWrite()?.Mutations is [{ Kind: AdminMutationKind.SetGroups, DisplayName: null, Flags: null, Immunity: null,
                Groups: ["#hcsl/admin", "#hcsl/other"] }],
            "Editing groups must preserve the existing file key, extra flags and immunity.");
        var add = AdminEntryEditor.ShowAsync(owner, model, instance, preset, snapshot);
        Find<Input>(owner, "AdminSteamId").Text = "76561198000000001";
        var addGroups = Find<MultiSelect>(owner, "AdminGroups");
        Click(owner, "确认");
        Check(addGroups.GetVisualAncestors().OfType<Field>().Any(field => field.ErrorMessage == "请选择至少一个权限组。")
            && !add.IsCompleted, "Creating an admin must reject an empty group selection.");
        addGroups.SelectedItems = new List<object>(((System.Collections.IEnumerable)addGroups.ItemsSource!).Cast<object>());
        Click(owner, "确认");
        Wait(() => add.IsCompleted);
        Check(add.GetAwaiter().GetResult() is not null
            && lastWrite()?.Mutations is [{ Kind: AdminMutationKind.Upsert, DisplayName: "Another Steam persona",
                Groups: ["#hcsl/admin", "#hcsl/other"] }],
            "Creating an admin must resolve their name from SteamID64 when saving.");
        owner.ClearValue(ArcMotion.LevelProperty);
        Console.WriteLine("PASS gui.admins.native-group-checkboxes-and-edit-selection");
    }

    private static void CheckMatchzyPermissions(Window owner)
    {
        static object[] Leaves(TreeTable table) => ((System.Collections.IEnumerable)table.ItemsSource!).Cast<object>()
            .SelectMany(category => ((System.Collections.IEnumerable)category.GetType().GetProperty("Children")!
                .GetValue(category)!).Cast<object>()).ToArray();
        static string Key(object row) => (string)row.GetType().GetProperty("Key")!.GetValue(row)!;
        static string Label(object row) => (string)row.GetType().GetProperty("Label")!.GetValue(row)!;

        Check(!HCSL.Host.Views.Pages.InstanceAdminsPage.IsMatchzyEnabled(
                [new PluginSelectionInfo("matchzy", "MatchZy", "1.0", false, true),
                 new PluginSelectionInfo("other-plugin", "Other", "1.0", true, true)]),
            "A disabled MatchZy package must not expose the named permission.");
        Check(HCSL.Host.Views.Pages.InstanceAdminsPage.IsMatchzyEnabled(
                [new PluginSelectionInfo("matchzy", "MatchZy", "1.0", true, true)])
            && HCSL.Host.Views.Pages.InstanceAdminsPage.IsMatchzyEnabled(
                [new PluginSelectionInfo("MATCHZY", "MatchZy", "1.0", true, true)]),
            "An enabled MatchZy selection, regardless of ID casing, must expose the named permission.");

        var enabled = AdminGroupEditor.ShowAsync(owner, new AdminGroupInfo("#hcsl/enabled", [], null), matchzyEnabled: true);
        var enabledRows = Leaves(Find<TreeTable>(owner, "PermissionChoices"));
        Check(enabledRows.Any(row => Key(row) == "@custom/prac" && Label(row).StartsWith("MatchZy", StringComparison.Ordinal)),
            "An enabled MatchZy plugin must expose its named practice permission.");
        Click(owner, "取消");
        Wait(() => enabled.IsCompleted);
        Check(enabled.GetAwaiter().GetResult() is null, "The visibility check must not save the enabled group.");

        var existingFlag = new AdminGroupInfo("#hcsl/legacy", ["@custom/prac"], null);
        var disabled = AdminGroupEditor.ShowAsync(owner, existingFlag, matchzyEnabled: false);
        var disabledTable = Find<TreeTable>(owner, "PermissionChoices");
        var disabledRows = Leaves(disabledTable);
        Check(disabledRows.Any(row => Key(row) == "@custom/prac" && Label(row) == "自定义权限")
            && disabledTable.SelectedKeys?.Contains("@custom/prac") == true,
            "When MatchZy is disabled, an existing MatchZy flag must remain selected and editable as a custom permission.");
        Click(owner, "保存");
        Wait(() => disabled.IsCompleted);
        Check(disabled.GetAwaiter().GetResult() is { Flags: ["@custom/prac"] },
            "Saving a group with MatchZy disabled must preserve its existing @custom/prac flag.");
    }

    internal static void CheckGroupFilter(Window owner, HCSL.Host.Views.Pages.InstanceAdminsPage page)
    {
        ArcMotion.SetLevel(owner, ArcMotionLevel.Off);
        var filters = page.FindControl<FilterToolbar>("Filters")!;
        var menu = filters.GetVisualDescendants().OfType<FilterMenu>().Single(control => control.Name == "PART_AddFilter");
        Check(menu.IsEffectivelyVisible && menu.IsEffectivelyEnabled
                && !filters.GetVisualDescendants().OfType<DropdownMenu>().Any(),
            "Group filtering must use the native trigger, not a replacement DropdownMenu.");
        menu.Open(keyboard: true);
        Wait(() => menu.IsOpen);
        Check(menu.Fields?.Single().Id == "group", "The native menu must receive the group field.");
        menu.Close(restoreFocus: true, keyboard: true);
        Check(!menu.IsOpen, "The native menu must close and restore trigger focus.");
        filters.AddFilter(new FilterChip("group", "组", "#hcsl/admin"));
        Check(filters.ActiveFilters is [{ Id: "group", Value: "#hcsl/admin" }],
            "Native group filtering must create its filter chip.");
        filters.ClearFilters();
        Check(filters.ActiveFilters?.Count == 0, "Clearing native filters must remove the group chip.");
    }

    internal static void CheckConfirmations(Window owner, HCSL.Host.Views.Pages.InstanceAdminsPage page,
        HostServerController model, Guid instance, Guid preset)
    {
        ArcMotion.SetLevel(owner, ArcMotionLevel.Off);
        var group = new AdminGroupInfo("#hcsl/admin", [], null);
        var removeGroup = (Task<bool?>)typeof(HCSL.Host.Views.Pages.InstanceAdminsPage)
            .GetMethod("ConfirmRemoveGroupAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(page, [group, instance, preset, model])!;
        Wait(() => owner.GetVisualDescendants().OfType<Checkbox>()
            .Any(check => Equals(check.Content, "同时删除使用该组的管理员")));
        var checkbox = owner.GetVisualDescendants().OfType<Checkbox>()
            .Single(check => Equals(check.Content, "同时删除使用该组的管理员"));
        var confirm = owner.GetVisualDescendants().OfType<TKCode.Arc.Button>()
            .Single(button => Equals(button.Content, "确认"));
        Check(checkbox.IsEffectivelyVisible && !confirm.IsEnabled,
            "Removing a referenced group must require explicit checkbox consent.");
        var checkboxCenter = checkbox.TranslatePoint(new Avalonia.Point(0, checkbox.Bounds.Height / 2), owner)!.Value.Y;
        var buttonCenter = confirm.TranslatePoint(new Avalonia.Point(0, confirm.Bounds.Height / 2), owner)!.Value.Y;
        Check(Math.Abs(checkboxCenter - buttonCenter) < 1,
            $"The group removal checkbox and footer buttons must share a vertical center ({checkboxCenter} vs {buttonCenter}).");
        var surface = owner.GetVisualDescendants().OfType<DialogSurface>().Single();
        Check(surface.Size == ControlSize.Medium, "Group removal must retain the default dialog width.");
        var checkRight = checkbox.TranslatePoint(new Point(checkbox.Bounds.Width, 0), owner)!.Value.X;
        var actionsLeft = ((Visual)confirm.Parent!).TranslatePoint(new Point(), owner)!.Value.X;
        Check(checkRight <= actionsLeft, "The compact footer must keep checkbox text separate from its buttons.");
        checkbox.IsChecked = true;
        Check(confirm.IsEnabled, "Checkbox consent must enable confirmation.");
        Click(owner, "取消");
        Wait(() => removeGroup.IsCompleted);
        Check(removeGroup.GetAwaiter().GetResult() is null, "Cancel must leave the group unchanged.");

        var table = page.FindControl<TKCode.Arc.Table>("Admins")!;
        var row = ((System.Collections.IEnumerable)table.ItemsSource!).Cast<HCSL.Host.Views.Pages.InstanceAdminsPage.AdminRow>().Single();
        var removeAdmin = (Task<bool?>)typeof(HCSL.Host.Views.Pages.InstanceAdminsPage)
            .GetMethod("ConfirmRemoveAdminAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(page, [row])!;
        Wait(() => owner.GetVisualDescendants().OfType<TextBlock>().Any(text =>
            text.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Any(run =>
                run.Text == row.DisplayName && run.FontWeight == Avalonia.Media.FontWeight.SemiBold) == true));
        Check(owner.GetVisualDescendants().OfType<TKCode.Arc.Button>().Any(button => Equals(button.Content, "移除")
                && button.Variant == ButtonVariant.Danger), "Admin removal must use the short danger action label.");
        Click(owner, "取消");
        Wait(() => removeAdmin.IsCompleted);
        Check(removeAdmin.GetAwaiter().GetResult() is null, "Cancel must leave the admin unchanged.");
    }

    private static T Find<T>(Window owner, string name) where T : Control
    {
        Wait(() => owner.GetVisualDescendants().OfType<T>().Any(control => control.Name == name));
        return owner.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    private static void Click(Window owner, string label)
    {
        Wait(() => owner.GetVisualDescendants().OfType<TKCode.Arc.Button>()
            .Any(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled && Equals(button.Content, label)));
        owner.GetVisualDescendants().OfType<TKCode.Arc.Button>()
            .Single(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled && Equals(button.Content, label))
            .RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
    }

    private static void Wait(Func<bool> condition)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (started.Elapsed > TimeSpan.FromSeconds(5)) throw new Exception("Admin editor operation timed out.");
            Dispatcher.UIThread.RunJobs();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(5);
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

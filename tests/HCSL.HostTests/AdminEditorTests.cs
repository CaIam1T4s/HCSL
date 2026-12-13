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
        Check(Find<Input>(owner, "AdminDisplayName").IsReadOnly,
            "Steam names must be resolved automatically, never entered by hand.");
        Wait(() => Find<Input>(owner, "AdminDisplayName").Text == "Steam persona");
        Click(owner, "保存更改");
        Wait(() => edit.IsCompleted);
        Check(edit.GetAwaiter().GetResult() is not null, "The edited admin must save without a selection exception.");
        Check(lastWrite()?.Mutations is [{ Kind: AdminMutationKind.SetGroups, DisplayName: null, Flags: null, Immunity: null }],
            "Editing groups must preserve the existing file key, extra flags and immunity.");
        var add = AdminEntryEditor.ShowAsync(owner, model, instance, preset, snapshot);
        Find<Input>(owner, "AdminSteamId").Text = "76561198000000001";
        Find<Select>(owner, "AdminGroup").SelectedIndex = 0;
        Wait(() => Find<Input>(owner, "AdminDisplayName").Text == "Another Steam persona");
        Click(owner, "添加管理员");
        Wait(() => add.IsCompleted);
        Check(add.GetAwaiter().GetResult() is not null
            && lastWrite()?.Mutations is [{ Kind: AdminMutationKind.Upsert, DisplayName: "Another Steam persona" }],
            "Creating an admin must obtain the name from their SteamID64 instead of a hand-entered name.");
        owner.ClearValue(ArcMotion.LevelProperty);
        Console.WriteLine("PASS gui.admins.native-group-checkboxes-and-edit-selection");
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

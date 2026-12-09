using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HCSL.UI.Shared.Services;
using TKCode.Arc.Motion;
using TKCode.Arc.Primitives;

internal static class ClientPathMotionTests
{
    public static void Run()
    {
        var button = new TKCode.Arc.Button
        {
            Content = "-", LabelSwapMode = ContentSwapMode.BlurSwap,
            Variant = TKCode.Arc.ButtonVariant.Ghost
        };
        ArcMotion.SetLevel(button, ArcMotionLevel.Full);
        var source = new Grid { IsVisible = false, Children = { button } };
        var window = new Window { Width = 320, Height = 160, Content = source };
        window.Show();
        try
        {
            Layout();
            string? label = @"G:\SteamLibrary\…\cs2.exe";
            ContentSwapLifecycle.Reveal(button, () => label);
            Layout();
            Check(Equals(button.Content, "-"), "Pre-discovery must not consume the content swap while hidden.");

            source.IsVisible = true;
            ContentSwapLifecycle.Reveal(button, () => label);
            Check(Equals(button.Content, "-"), "The placeholder must survive until the visible button is laid out.");
            // Run layout/template work, but stop before the queued content replacement.
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Loaded);
            var swap = button.GetVisualDescendants().OfType<ArcContentSwap>().Single();
            Check(swap.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "-"),
                "Arc must have an initial placeholder before the path replaces it.");
            Dispatcher.UIThread.RunJobs();
            var layers = swap.GetVisualDescendants().OfType<ContentPresenter>()
                .Where(p => p.Content is string).ToArray();
            Check(Equals(button.Content, label) && layers.Length >= 2 &&
                  layers.Any(p => p.GetVisualAncestors().TakeWhile(v => v != swap).Prepend(p)
                      .Any(v => v.Opacity < 1 || v.Effect is not null)),
                "A visible path replacement must create Arc's animated incoming/outgoing layers: " +
                string.Join(", ", layers.Select(p => $"{p.Content} opacity={p.Opacity} effect={p.Effect}")));

            source.IsVisible = false;
            button.Content = "-";
            source.IsVisible = true;
            ContentSwapLifecycle.Reveal(button, () => label);
            source.IsVisible = false;
            Layout();
            Check(Equals(button.Content, "-"), "Unchecking before the queued update must keep the placeholder.");

            label = @"G:\OtherLibrary\cs2.exe";
            source.IsVisible = true;
            ContentSwapLifecycle.Reveal(button, () => label);
            label = @"G:\NewestLibrary\cs2.exe";
            Layout();
            Check(Equals(button.Content, label), "The queued update must use the latest selected path.");

            ArcMotion.SetLevel(button, ArcMotionLevel.Off);
            label = @"G:\NoMotion\cs2.exe";
            ContentSwapLifecycle.Reveal(button, () => label);
            Layout();
            Check(Equals(button.Content, label), "Motion Off must keep the final path visible.");

            button.Content = "-";
            ContentSwapLifecycle.Reveal(button, () => label);
            source.Children.Clear();
            Layout();
            Check(Equals(button.Content, "-"), "Closing/detaching the form must discard pending content updates.");
            Console.WriteLine("PASS gui.client-path.hidden-discovery-visible-arc-swap-cancel-latest-off-detach");
        }
        finally { window.Close(); }
    }

    private static void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

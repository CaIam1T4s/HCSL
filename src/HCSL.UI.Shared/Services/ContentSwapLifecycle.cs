using Avalonia.Threading;
using Avalonia.Controls;

namespace HCSL.UI.Shared.Services;

/// <summary>Lets a newly visible button lay out its initial label before Arc animates its replacement.</summary>
public static class ContentSwapLifecycle
{
    public static void Reveal(TKCode.Arc.Button button, Func<string?> currentLabel)
    {
        if (!button.IsEffectivelyVisible) return;
        // Render/layout runs before Background priority. Updating an untemplated or hidden button
        // instead makes the replacement its initial content, which Arc deliberately does not animate.
        Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(button) is not null && button.IsEffectivelyVisible && currentLabel() is { } label)
                button.Content = label;
        }, DispatcherPriority.Background);
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using TKCode.Arc;

namespace HCSL.UI.Shared.Controls;

public sealed class CaptionGlyph : AvaloniaObject
{
    public static readonly AttachedProperty<double> SizeProperty =
        AvaloniaProperty.RegisterAttached<CaptionGlyph, ContentControl, double>("Size");

    public static readonly AttachedProperty<bool> SuppressToolTipProperty =
        AvaloniaProperty.RegisterAttached<CaptionGlyph, ContentControl, bool>("SuppressToolTip");

    static CaptionGlyph()
    {
        SuppressToolTipProperty.Changed.AddClassHandler<ContentControl>((button, _) => RemoveToolTip(button));
        Tooltip.TipProperty.Changed.AddClassHandler<ContentControl>((button, _) => RemoveToolTip(button));
        SizeProperty.Changed.AddClassHandler<ContentControl>((button, _) => ApplySize(button));
        ContentControl.ContentProperty.Changed.AddClassHandler<ContentControl>((button, _) => ApplySize(button));
    }

    public static double GetSize(ContentControl button) => button.GetValue(SizeProperty);
    public static void SetSize(ContentControl button, double value) => button.SetValue(SizeProperty, value);

    public static bool GetSuppressToolTip(ContentControl button) => button.GetValue(SuppressToolTipProperty);
    public static void SetSuppressToolTip(ContentControl button, bool value) => button.SetValue(SuppressToolTipProperty, value);

    private static void RemoveToolTip(ContentControl button)
    {
        // Arc assigns its caption hint locally, so a style setter on Tip cannot override it.
        if (!GetSuppressToolTip(button)) return;
        // Apply after the current theme/template binding transaction has completed.
        Dispatcher.UIThread.Post(() =>
        {
            if (!GetSuppressToolTip(button) || button.GetValue(Tooltip.TipProperty) is null) return;
            button.SetValue(Tooltip.IsOpenProperty, false);
            button.SetValue(Tooltip.TipProperty, null);
        });
    }

    private static void ApplySize(ContentControl button)
    {
        if (GetSize(button) is > 0 and var size && button.Content is ArcGlyph glyph)
            glyph.Size = size;
    }
}

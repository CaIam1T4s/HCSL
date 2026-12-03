using Avalonia;
using Avalonia.Controls;
using TKCode.Arc;

namespace HCSL.UI.Shared.Controls;

public sealed class CaptionGlyph : AvaloniaObject
{
    public static readonly AttachedProperty<double> SizeProperty =
        AvaloniaProperty.RegisterAttached<CaptionGlyph, ContentControl, double>("Size");

    static CaptionGlyph()
    {
        SizeProperty.Changed.AddClassHandler<ContentControl>((button, _) => ApplySize(button));
        ContentControl.ContentProperty.Changed.AddClassHandler<ContentControl>((button, _) => ApplySize(button));
    }

    public static double GetSize(ContentControl button) => button.GetValue(SizeProperty);
    public static void SetSize(ContentControl button, double value) => button.SetValue(SizeProperty, value);

    private static void ApplySize(ContentControl button)
    {
        if (GetSize(button) is > 0 and var size && button.Content is ArcGlyph glyph)
            glyph.Size = size;
    }
}

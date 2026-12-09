using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HCSL.UI.Shared.Controls;

/// <summary>Extends a surface's edge pixels before blurring without changing its layout.</summary>
public sealed class EdgeExtendedBlur : Decorator
{
    public static readonly StyledProperty<double> RadiusProperty =
        AvaloniaProperty.Register<EdgeExtendedBlur, double>(nameof(Radius));

    public double Radius { get => GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    private double inset;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RadiusProperty) return;
        var radius = double.IsFinite(Radius) ? Math.Max(0, Radius) : 0;
        inset = Math.Ceiling(2 * radius);
        Margin = new Thickness(-inset);
        Effect = radius > 0 ? new BlurEffect { Radius = radius } : null;
        // The modal plane (including animated toasts) is rendered outside this static window subtree.
        // Cache the blurred result while the modal is open so each toast frame does not repeat a full-window blur.
        CacheMode = radius > 0 ? new BitmapCache() : null;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var interior = Interior(availableSize);
        Child?.Measure(interior);
        var desired = Child?.DesiredSize ?? default;
        return new Size(desired.Width + 2 * inset, desired.Height + 2 * inset);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(new Point(inset, inset), Interior(finalSize)));
        return finalSize;
    }

    private Size Interior(Size size) => new(Math.Max(0, size.Width - 2 * inset), Math.Max(0, size.Height - 2 * inset));

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (inset <= 0 || Child is not { Bounds.Width: > 0, Bounds.Height: > 0 } child) return;
        var width = child.Bounds.Width;
        var height = child.Bounds.Height;
        // Stretch a one-DIP strip outwards, not the whole surface: the center and the
        // content layout must stay pixel-aligned with the unblurred window.
        var x = Math.Min(1, 1 / width);
        var y = Math.Min(1, 1 / height);
        Paint(new Rect(0, 0, x, 1), new Rect(0, inset, inset, height));
        Paint(new Rect(1 - x, 0, x, 1), new Rect(inset + width, inset, inset, height));
        Paint(new Rect(0, 0, 1, y), new Rect(inset, 0, width, inset));
        Paint(new Rect(0, 1 - y, 1, y), new Rect(inset, inset + height, width, inset));
        Paint(new Rect(0, 0, x, y), new Rect(0, 0, inset, inset));
        Paint(new Rect(1 - x, 0, x, y), new Rect(inset + width, 0, inset, inset));
        Paint(new Rect(0, 1 - y, x, y), new Rect(0, inset + height, inset, inset));
        Paint(new Rect(1 - x, 1 - y, x, y), new Rect(inset + width, inset + height, inset, inset));

        void Paint(Rect sample, Rect band) => context.FillRectangle(new VisualBrush
        {
            Visual = child,
            SourceRect = new RelativeRect(sample, RelativeUnit.Relative),
            Stretch = Stretch.Fill
        }, band);
    }
}

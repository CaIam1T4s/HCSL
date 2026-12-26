using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HCSL.Host.Views;

/// <summary>Compact rendering of the server product icon for the Host title bar.</summary>
public sealed class ServerProductIcon : Control
{
    private static readonly IBrush Navy = new SolidColorBrush(Color.Parse("#172235"));
    private static readonly IBrush Blue = new SolidColorBrush(Color.Parse("#3159B8"));
    private static readonly IBrush Orange = new SolidColorBrush(Color.Parse("#F2A445"));
    private static readonly IBrush Light = new SolidColorBrush(Color.Parse("#EAF2F7"));
    private static readonly IBrush Teal = new SolidColorBrush(Color.Parse("#57D7D0"));
    private static readonly IBrush Badge = new SolidColorBrush(Color.Parse("#FFB454"));

    protected override Size MeasureOverride(Size availableSize) => new(20, 20);

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0) return;

        var origin = new Point((Bounds.Width - size) / 2, (Bounds.Height - size) / 2);
        var rect = new Rect(origin, new Size(size, size));
        var radius = size * .22;
        context.DrawRectangle(Navy, null, rect, radius, radius);

        var inset = size * .75 / 18;
        var inner = rect.Deflate(inset);
        var split = inner.X + inner.Width / 2;
        using (context.PushClip(new RoundedRect(inner, radius)))
        {
            context.DrawRectangle(Blue, null, new Rect(inner.X, inner.Y, split - inner.X, inner.Height));
            context.DrawRectangle(Orange, null, new Rect(split, inner.Y, inner.Right - split, inner.Height));
        }

        var unit = size / 18;
        var hBrush = Light;
        context.DrawRectangle(hBrush, null, new Rect(origin.X + 3 * unit, origin.Y + 4 * unit, 2 * unit, 10 * unit));
        context.DrawRectangle(hBrush, null, new Rect(origin.X + 8 * unit, origin.Y + 4 * unit, 2 * unit, 10 * unit));
        context.DrawRectangle(hBrush, null, new Rect(origin.X + 5 * unit, origin.Y + 8 * unit, 5 * unit, 2 * unit));
        context.DrawRectangle(Teal, null, new Rect(origin.X + 10 * unit, origin.Y + 4 * unit, 2 * unit, 10 * unit));
        context.DrawRectangle(Teal, null, new Rect(origin.X + 12 * unit, origin.Y + 12 * unit, 3 * unit, 2 * unit));

        var badgeCenter = new Point(rect.Right - size * .10, rect.Bottom - size * .10);
        var badgeRadius = size * .29;
        context.DrawEllipse(Badge, new Pen(Navy, Math.Max(1.25, size * .055)), badgeCenter, badgeRadius, badgeRadius);
        var stroke = new Pen(Navy, Math.Max(1.25, size * .065)) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        context.DrawLine(stroke, new Point(badgeCenter.X - badgeRadius * .42, badgeCenter.Y - badgeRadius * .18), new Point(badgeCenter.X - badgeRadius * .08, badgeCenter.Y));
        context.DrawLine(stroke, new Point(badgeCenter.X - badgeRadius * .08, badgeCenter.Y), new Point(badgeCenter.X - badgeRadius * .42, badgeCenter.Y + badgeRadius * .18));
        context.DrawLine(stroke, new Point(badgeCenter.X + badgeRadius * .12, badgeCenter.Y + badgeRadius * .36), new Point(badgeCenter.X + badgeRadius * .42, badgeCenter.Y + badgeRadius * .36));
    }
}

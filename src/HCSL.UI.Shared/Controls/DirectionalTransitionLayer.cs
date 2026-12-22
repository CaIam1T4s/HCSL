using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TKCode.Arc.Motion;

namespace HCSL.UI.Shared.Controls;

public enum DirectionalTransitionStyle
{
    Fade,
    FadeRise,
    SlideFromLeft,
    SlideFromRight,
    TitleForward,
    TitleBackward
}

/// <summary>
/// Keeps the outgoing child mounted while the incoming child enters. A theme cannot express this
/// because the two controls need coordinated, opposite translations during one route change.
/// </summary>
public sealed class DirectionalTransitionLayer : Panel, IDisposable
{
    public static readonly StyledProperty<double> OffsetProperty =
        AvaloniaProperty.Register<DirectionalTransitionLayer, double>(nameof(Offset), 24);

    private readonly MotionValue<double> progress;
    private readonly TranslateTransform outgoingTranslation = new();
    private readonly TranslateTransform incomingTranslation = new();
    private Control? active;
    private Control? outgoing;
    private Control? incoming;
    private DirectionalTransitionStyle style;
    private bool disposed;

    public DirectionalTransitionLayer()
    {
        ClipToBounds = true;
        progress = new MotionValue<double>(this, 1, MotionVectors.Double);
        progress.Changed += ApplyProgress;
    }

    public Control? ActiveControl => active;
    public bool IsAttached => VisualRoot is not null;
    public double Offset { get => GetValue(OffsetProperty); set => SetValue(OffsetProperty, value); }
    public event Action? TransitionCompleted;

    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = new Size();
        foreach (var child in TransitionChildren())
        {
            child.Measure(availableSize);
            desired = new Size(Math.Max(desired.Width, child.DesiredSize.Width), Math.Max(desired.Height, child.DesiredSize.Height));
        }
        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in TransitionChildren())
            child.Arrange(new Rect(finalSize));
        return finalSize;
    }

    public void Show(Control next, DirectionalTransitionStyle nextStyle, bool animate = true)
    {
        if (next.DataContext is null && DataContext is { } dataContext) next.DataContext = dataContext;
        if (!Children.Contains(next)) Children.Add(next);
        if (active == next)
        {
            next.IsVisible = true;
            next.IsHitTestVisible = true;
            return;
        }

        if (active is null)
        {
            foreach (var child in Children)
                if (!ReferenceEquals(child, next)) Hide(child);
            active = next;
            ShowAtRest(next);
            return;
        }

        if (outgoing is not null || incoming is not null)
        {
            progress.Jump(1);
            FinishTransition();
        }

        outgoing = active;
        incoming = next;
        style = nextStyle;
        outgoing.IsVisible = true;
        outgoing.IsHitTestVisible = false;
        incoming.IsVisible = true;
        incoming.IsHitTestVisible = false;
        progress.Jump(0);

        if (!animate || VisualRoot is null)
        {
            progress.Jump(1);
            FinishTransition();
            return;
        }

        // Responsive is Arc's stiffer spring for short, direct UI changes; Quick leaves a longer glide on full-page swaps.
        _ = progress.AnimateTo(1, MotionSpec.Spring(ArcSpring.Responsive));
    }

    private void ApplyProgress(double value)
    {
        if (outgoing is null || incoming is null) return;
        var progressValue = Math.Clamp(value, 0, 1);
        var distance = Math.Max(0, Offset);
        var direction = style switch
        {
            DirectionalTransitionStyle.SlideFromLeft or DirectionalTransitionStyle.TitleForward => -1,
            DirectionalTransitionStyle.SlideFromRight or DirectionalTransitionStyle.TitleBackward => 1,
            _ => 0
        };

        outgoing.Opacity = 1 - progressValue;
        incoming.Opacity = progressValue;
        switch (style)
        {
            case DirectionalTransitionStyle.SlideFromLeft:
            case DirectionalTransitionStyle.SlideFromRight:
            case DirectionalTransitionStyle.TitleForward:
            case DirectionalTransitionStyle.TitleBackward:
                outgoingTranslation.X = direction * distance * progressValue;
                incomingTranslation.X = direction * distance * (1 - progressValue);
                outgoing.RenderTransform = outgoingTranslation;
                incoming.RenderTransform = incomingTranslation;
                break;
            case DirectionalTransitionStyle.FadeRise:
                outgoing.RenderTransform = null;
                incomingTranslation.X = 0;
                incomingTranslation.Y = distance * (1 - progressValue);
                incoming.RenderTransform = incomingTranslation;
                break;
            default:
                outgoing.RenderTransform = null;
                incoming.RenderTransform = null;
                break;
        }

        if (progressValue >= 0.999) FinishTransition();
    }

    private void FinishTransition()
    {
        if (incoming is null) return;
        var next = incoming;
        if (outgoing is { } previous && !ReferenceEquals(previous, next))
            Hide(previous);
        ShowAtRest(next);
        active = next;
        outgoing = null;
        incoming = null;
        TransitionCompleted?.Invoke();
    }

    private static void Hide(Control child)
    {
        child.IsHitTestVisible = false;
        child.IsVisible = false;
        child.Opacity = 1;
        child.RenderTransform = null;
    }

    private static void ShowAtRest(Control child)
    {
        child.IsVisible = true;
        child.IsHitTestVisible = true;
        child.Opacity = 1;
        child.RenderTransform = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        progress.Stop();
    }

    private IEnumerable<Control> TransitionChildren()
    {
        if (active is not null) yield return active;
        if (outgoing is not null && !ReferenceEquals(outgoing, active)) yield return outgoing;
        if (incoming is not null && !ReferenceEquals(incoming, active) && !ReferenceEquals(incoming, outgoing)) yield return incoming;
        if (active is null && outgoing is null && incoming is null && Children.Count > 0) yield return Children[0];
    }
}

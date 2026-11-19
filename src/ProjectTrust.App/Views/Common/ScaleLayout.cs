using Microsoft.Maui.Layouts;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Makes every screen size look like the one we design for.
///
/// The whole UI is designed on a logical portrait sheet (the most common Android width) about <see cref="DesignWidth"/> wide. This layout
/// measures and arranges its single child at that logical size and then scales it uniformly (fonts, paddings,
/// fixed sizes, everything) to fit the real window:
///   • small phones (320 wide) shrink to ~0.78, big phones grow up to <see cref="MaxScale"/>;
///   • short screens also shrink a little so the logical height stays usable;
///   • tablets / wide windows stop growing and show a centered sheet at most <see cref="MaxLogicalWidth"/> wide.
/// Portrait only (Android activity is locked to portrait).
/// Hit-testing follows the scale transform on Android and Windows, so taps land where they look.
/// </summary>
public sealed class ScaleLayout : Layout
{
    public const double DesignWidth = 412;
    public const double DesignHeight = 700;
    public const double MinScale = 0.75;
    public const double MaxScale = 1.12;
    public const double MaxLogicalWidth = 520;

    /// <summary>Latest scale in use (handy for platform code / diagnostics).</summary>
    public static double Current { get; private set; } = 1;

    public ScaleLayout(View child)
    {
        IsClippedToBounds = true;
        Children.Add(child);
    }

    public View Child => (View)Children[0];

    public static double ScaleFor(double width, double height)
    {
        if (width <= 0 || height <= 0) return 1;
        var s = Math.Min(width / DesignWidth, height / DesignHeight);
        return Math.Clamp(s, MinScale, MaxScale);
    }

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    sealed class Manager(ScaleLayout layout) : ILayoutManager
    {
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var w = double.IsInfinity(widthConstraint) ? DesignWidth : widthConstraint;
            var h = double.IsInfinity(heightConstraint) ? DesignHeight : heightConstraint;
            var s = ScaleFor(w, h);
            var lw = Math.Min(w / s, MaxLogicalWidth);
            ((IView)layout.Child).Measure(lw, h / s);
            return new Size(w, h);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var pad = layout.Padding;
            var w = bounds.Width - pad.HorizontalThickness;
            var h = bounds.Height - pad.VerticalThickness;
            var s = ScaleFor(w, h);
            Current = s;
            var lw = Math.Min(w / s, MaxLogicalWidth);
            var lh = h / s;
            var x = pad.Left + (w - lw * s) / 2;
            var child = layout.Child;
            ((IView)child).Arrange(new Rect(x, pad.Top, lw, lh));
            if (child.AnchorX != 0) child.AnchorX = 0;
            if (child.AnchorY != 0) child.AnchorY = 0;
            if (Math.Abs(child.Scale - s) > 0.0001) child.Scale = s;
            return bounds.Size;
        }
    }
}

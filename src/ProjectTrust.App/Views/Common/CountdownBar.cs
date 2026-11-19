using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Thin rounded progress bar that drains smoothly until a server deadline.
/// Turns warm in the last 5 seconds. Call <see cref="Tick"/> periodically.
/// </summary>
public sealed class CountdownBar : Grid
{
    readonly BoxView _fill;
    readonly Color _color;
    DateTimeOffset? _endsAt;
    double _total;
    bool _warm;

    public CountdownBar(Color? color = null, double height = 4)
    {
        _color = color ?? Theme.Ink;
        HeightRequest = height;
        IsVisible = false;
        // Hairline track (a ruled line on the page) with a heavier ink stroke that drains.
        var track = new BoxView { Color = Theme.Stroke, HeightRequest = 1, VerticalOptions = LayoutOptions.Center };
        _fill = new BoxView { Color = _color, AnchorX = 0, ScaleX = 0 };
        Add(track);
        Add(_fill);
    }

    /// <summary>Remaining seconds (0 if no deadline).</summary>
    public double Remaining { get; private set; }

    public void SetDeadline(DateTimeOffset? endsAt, DateTimeOffset now, double? totalSeconds = null)
    {
        if (endsAt == _endsAt) return;
        _endsAt = endsAt;
        _fill.AbortAnimation("drain");
        if (endsAt == null)
        {
            IsVisible = false;
            Remaining = 0;
            return;
        }
        IsVisible = true;
        var remaining = Math.Max(0, (endsAt.Value - now).TotalSeconds);
        _total = totalSeconds is > 0 && totalSeconds.Value + 1 >= remaining ? totalSeconds.Value : remaining;
        var start = _total <= 0 ? 0 : Math.Clamp(remaining / _total, 0, 1);
        _fill.ScaleX = start;
        Remaining = remaining;
        SetWarm(remaining <= 5.0 && remaining > 0);
        if (remaining > 0)
            new Animation(v => _fill.ScaleX = v, start, 0, Easing.Linear)
                .Commit(_fill, "drain", 16, (uint)(remaining * 1000), Easing.Linear);
    }

    public void Tick(DateTimeOffset now)
    {
        if (_endsAt == null) return;
        Remaining = Math.Max(0, (_endsAt.Value - now).TotalSeconds);
        SetWarm(Remaining <= 5.0 && Remaining > 0);
    }

    void SetWarm(bool warm)
    {
        if (warm == _warm) return;
        _warm = warm;
        _fill.Color = warm ? Theme.Warm : _color;
        if (warm) _ = Anim.Pulse(this, 1.03);
    }
}

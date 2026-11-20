using System.Diagnostics;

namespace ProjectTrust.App.Effects;

/// <summary>
/// All reusable motion lives here so every screen shares the same timing and easing.
/// Rule of thumb: short (120-350ms), soft easing, one effect at a time.
/// </summary>
public static class Anim
{
    // ---------- Shared timing ----------
    public const uint Fast = 140;
    public const uint Normal = 260;
    public const uint Slow = 600;
    public const uint Stagger = 70;

    // ---------- Shared easing ----------
    public static readonly Easing Out = Easing.CubicOut;
    public static readonly Easing InOut = Easing.CubicInOut;
    /// <summary>Gentle overshoot (back-out), used for pops.</summary>
    public static readonly Easing Overshoot = new(t =>
    {
        const double s = 1.70158;
        t -= 1;
        return t * t * ((s + 1) * t + s) + 1;
    });

    // ---------- Basic building blocks ----------

    /// <summary>Tap feedback for buttons: quick press-in and springy release.</summary>
    public static void AttachPressFeedback(Button b)
    {
        b.Pressed += (_, _) => { b.AbortAnimation("ScaleTo"); _ = b.ScaleToAsync(0.95, 70, Easing.CubicOut); };
        b.Released += (_, _) => { _ = b.ScaleToAsync(1, 180, Overshoot); };
    }

    public static async Task Pop(VisualElement v, double from = 0.6, uint length = 380)
    {
        v.Scale = from;
        v.Opacity = Math.Max(v.Opacity, 0.01);
        await Task.WhenAll(v.ScaleToAsync(1, length, Overshoot), v.FadeToAsync(1, length / 2));
    }

    /// <summary>Small attention pulse (e.g. a number changed).</summary>
    public static async Task Pulse(VisualElement v, double to = 1.15)
    {
        v.AbortAnimation("ScaleTo");
        await v.ScaleToAsync(to, 90, Easing.CubicOut);
        await v.ScaleToAsync(1, 220, Overshoot);
    }

    /// <summary>Small upward bounce (package received etc.).</summary>
    public static async Task Bounce(VisualElement v)
    {
        await v.TranslateToAsync(v.TranslationX, -14, 120, Easing.CubicOut);
        await v.TranslateToAsync(v.TranslationX, 0, 380, Easing.BounceOut);
    }

    /// <summary>Quick horizontal whoosh: slide out a bit and back in from the other side.</summary>
    public static async Task Whoosh(VisualElement v, bool toRight = true)
    {
        var dir = toRight ? 1 : -1;
        await Task.WhenAll(v.TranslateToAsync(60 * dir, 0, 130, Easing.CubicIn), v.FadeToAsync(0.2, 130));
        v.TranslationX = -40 * dir;
        await Task.WhenAll(v.TranslateToAsync(0, 0, 220, Easing.CubicOut), v.FadeToAsync(1, 220));
    }

    /// <summary>Fade + rise in. Used for staggered list entrances.</summary>
    public static async Task Enter(VisualElement v, int index = 0, double dy = 16)
    {
        v.Opacity = 0;
        v.TranslationY = dy;
        if (index > 0) await Task.Delay((int)(index * Stagger));
        await Task.WhenAll(v.FadeToAsync(1, Normal, Out), v.TranslateToAsync(v.TranslationX, 0, Normal, Out));
    }

    /// <summary>Card flip reveal (RotationY 90 -> 0), staggered by index.</summary>
    public static async Task FlipIn(VisualElement v, int index = 0)
    {
        v.RotationY = 90;
        v.Opacity = 0;
        if (index > 0) await Task.Delay((int)(index * 110));
        v.Opacity = 1;
        await v.RotateYToAsync(0, 320, Easing.CubicOut);
    }

    /// <summary>Crossfade content of a host view.</summary>
    public static async Task Crossfade(ContentView host, View next)
    {
        if (host.Content is View old)
            await old.FadeToAsync(0, 110, Easing.CubicIn);
        next.Opacity = 0;
        host.Content = next;
        await next.FadeToAsync(1, 180, Easing.CubicOut);
    }

    /// <summary>Short horizontal shake (e.g. revolver bang).</summary>
    public static async Task ShakeOnce(VisualElement v, double amp = 14, int cycles = 6)
    {
        for (int i = 0; i < cycles; i++)
        {
            var a = amp * (1 - (double)i / cycles);
            await v.TranslateToAsync(i % 2 == 0 ? a : -a, v.TranslationY, 35, Easing.Linear);
        }
        await v.TranslateToAsync(0, v.TranslationY, 40);
    }

    /// <summary>Full-screen flash overlay: quickly to <paramref name="peak"/> opacity, then out.</summary>
    public static async Task Flash(VisualElement overlay, double peak = 0.9, uint outMs = 450)
    {
        overlay.AbortAnimation("FadeTo");
        overlay.IsVisible = true;
        overlay.InputTransparent = true;
        overlay.Opacity = 0;
        await overlay.FadeToAsync(peak, 50, Easing.CubicOut);
        await overlay.FadeToAsync(0, outMs, Easing.CubicIn);
        overlay.IsVisible = false;
    }

    /// <summary>Animate a number label from one integer to another.</summary>
    public static void CountTo(Label label, int from, int to, uint length = 700, Func<int, string>? format = null)
    {
        format ??= v => v.ToString();
        if (from == to) { label.Text = format(to); return; }
        label.AbortAnimation("count");
        new Animation(v => label.Text = format((int)Math.Round(v)), from, to, Easing.CubicOut)
            .Commit(label, "count", 16, length);
    }

    /// <summary>Animates a property-like setter between two values.</summary>
    public static void Tween(VisualElement owner, string name, double from, double to, uint length, Action<double> set, Easing? easing = null)
    {
        owner.AbortAnimation(name);
        new Animation(set, from, to, easing ?? Out).Commit(owner, name, 16, length);
    }

    /// <summary>
    /// Bomb shake: starts VERY hard, decays exponentially to a gentle steady idle wobble.
    /// Runs until <see cref="StopShake"/> (or the element is gone).
    /// </summary>
    public static void StartBombShake(VisualElement v, bool hardStart = true)
    {
        v.AbortAnimation("bomb");
        var sw = Stopwatch.StartNew();
        double hard = hardStart ? 1 : 0;
        const double maxShift = 26;   // px
        const double maxRot = 16;     // degrees
        const double tau = 0.85;      // seconds, decay constant
        var anim = new Animation(_ =>
        {
            var t = sw.Elapsed.TotalSeconds;
            var amp = hard * Math.Exp(-t / tau);                 // hard shake envelope
            var idleRot = 3.5 * Math.Sin(2 * Math.PI * 0.9 * t); // calm wobble
            var idleY = 2.0 * Math.Sin(2 * Math.PI * 0.45 * t);
            v.TranslationX = amp * maxShift * Math.Sin(2 * Math.PI * 17 * t);
            v.TranslationY = amp * maxShift * 0.35 * Math.Sin(2 * Math.PI * 13 * t + 1.3) + idleY;
            v.Rotation = amp * maxRot * Math.Sin(2 * Math.PI * 11 * t + 0.4) + idleRot;
        });
        anim.Commit(v, "bomb", 16, 1000, Easing.Linear, repeat: () => v.Window != null);
    }

    public static void StopShake(VisualElement v)
    {
        v.AbortAnimation("bomb");
        v.TranslationX = v.TranslationY = 0;
        v.Rotation = 0;
    }

    /// <summary>Endless subtle breathing (scale), for idle attention items.</summary>
    public static void StartBreathing(VisualElement v, double amount = 0.04, uint period = 1600)
    {
        v.AbortAnimation("breath");
        new Animation(t => v.Scale = 1 + amount * Math.Sin(t * 2 * Math.PI), 0, 1, Easing.Linear)
            .Commit(v, "breath", 16, period, Easing.Linear, repeat: () => v.Window != null);
    }

    public static void StopBreathing(VisualElement v)
    {
        v.AbortAnimation("breath");
        v.Scale = 1;
    }

    // ---------- Case-file motion ----------

    /// <summary>Rubber stamp landing on paper: comes in big, slams down slightly past 1.0, settles. ~260ms.</summary>
    public static async Task StampIn(VisualElement v, int index = 0, bool sound = true)
    {
#if ANDROID
        // Android: moving or scaling a tilted stamp left it cut off by its own (untilted) frame, so there the stamp
        // only appears (with the thump and the sound). Always end visible, whatever happens to the fade.
        v.Opacity = 0;
        if (index > 0) await Task.Delay((int)(index * 140));
        if (sound) Sfx.Play(SfxKind.Stamp);
        Tick();
        await v.FadeToAsync(0.92, 120);
        v.Opacity = 0.92;
#else
        v.Opacity = 0;
        v.Scale = 1.6;
        if (index > 0) await Task.Delay((int)(index * 140));
        if (sound) Sfx.Play(SfxKind.Stamp);
        Tick();
        await Task.WhenAll(v.FadeToAsync(0.92, 90), v.ScaleToAsync(0.94, 120, Easing.CubicIn));
        await v.ScaleToAsync(1, 140, Easing.CubicOut);
#endif
    }

    /// <summary>Press thump for stamp buttons.</summary>
    public static async Task Thump(VisualElement v)
    {
        v.AbortAnimation("ScaleTo");
        await v.ScaleToAsync(0.9, 60, Easing.CubicIn);
        await v.ScaleToAsync(1, 160, Easing.CubicOut);
    }

    /// <summary>Paper sliding onto the desk from below with a tiny settle of its tilt.</summary>
    public static async Task SlideIn(VisualElement v, int index = 0, double dy = 60)
    {
        var finalRot = v.Rotation;
        v.Opacity = 0;
        v.TranslationY = dy;
        v.Rotation = finalRot + (index % 2 == 0 ? 3 : -3);
        if (index > 0) await Task.Delay((int)(index * Stagger));
        await Task.WhenAll(v.FadeToAsync(1, 160), v.TranslateToAsync(0, 0, 300, Easing.CubicOut),
            v.RotateToAsync(finalRot, 340, Easing.CubicOut));
    }

    /// <summary>Typewriter: reveals <paramref name="text"/> character by character (~28ms/char), with throttled key sounds.</summary>
    public static void TypeOut(Label label, string text, uint msPerChar = 28)
    {
        label.Text = "";
        label.AbortAnimation("type");
        if (string.IsNullOrEmpty(text)) return;
        var shown = 0;
        var anim = new Animation(t =>
        {
            var n = (int)Math.Round(t * text.Length);
            if (n == shown) return;
            if (n / 3 != shown / 3) Sfx.Play(SfxKind.Type);
            shown = n;
            label.Text = text[..n];
        }, 0, 1, Easing.Linear);
        anim.Commit(label, "type", 16, (uint)(text.Length * msPerChar), Easing.Linear, (_, _) => label.Text = text);
    }

    // ---------- Haptics (sparingly) ----------
    public static void Tick()
    {
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { }
    }

    public static void Buzz(int ms = 120)
    {
        try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(ms)); } catch { }
    }
}

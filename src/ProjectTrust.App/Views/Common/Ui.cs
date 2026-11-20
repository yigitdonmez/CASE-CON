using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>Small factory for the design-system building blocks (code-built views).</summary>
public static partial class Ui
{
    /// <summary>
    /// Dev aid: TRUST_FONT_SCALE=1.3 imitates a phone's "large text" setting for body/typewriter text so it can be
    /// checked in screenshots on Windows. Poster type (Anton), stamps and readouts never follow the system setting.
    /// </summary>
    static readonly double DevFontScale =
#if DEBUG
        double.TryParse(Environment.GetEnvironmentVariable("TRUST_FONT_SCALE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fs) ? fs : 1;
#else
        1;
#endif

    /// <summary>Stops a view from following the system font size (big poster type would overflow the sheet).</summary>
    public static T Fixed<T>(T v, double size) where T : Label
    {
        v.FontSize = size;
        v.FontAutoScalingEnabled = false;
        return v;
    }

    public static Label Text(string text, double size = Theme.FontBody, Color? color = null, bool bold = false,
        TextAlignment align = TextAlignment.Start) => new()
    {
        Text = text,
        FontSize = size * DevFontScale,
        TextColor = color ?? Theme.Text,
        FontFamily = bold ? Theme.FontBold : Theme.FontRegular,
        HorizontalTextAlignment = align,
        LineBreakMode = LineBreakMode.WordWrap,
    };

    public static Label Center(string text, double size = Theme.FontBody, Color? color = null, bool bold = false) =>
        Text(text, size, color, bold, TextAlignment.Center);

    /// <summary>Display numbers/titles. Now the condensed poster face (Anton); kept for old call sites — prefer <see cref="Head"/>.</summary>
    public static Label Matrix(string text, double size, Color? color = null, TextAlignment align = TextAlignment.Center) =>
        Head(text, size, color, align);

    public static Label Muted(string text, double size = Theme.FontCaption, TextAlignment align = TextAlignment.Center) =>
        Text(text, size, Theme.TextMuted, false, align);

    public static Label Emoji(string emoji, double size) => new()
    {
        Text = emoji,
        FontSize = size,
        HorizontalTextAlignment = TextAlignment.Center,
        VerticalTextAlignment = TextAlignment.Center,
        HorizontalOptions = LayoutOptions.Center,
    };

    public static VerticalStackLayout Stack(double spacing, params View[] children)
    {
        var s = new VerticalStackLayout { Spacing = spacing };
        foreach (var c in children) s.Add(c);
        return s;
    }

    public static HorizontalStackLayout Row(double spacing, params View[] children)
    {
        var s = new HorizontalStackLayout { Spacing = spacing };
        foreach (var c in children) s.Add(c);
        return s;
    }

    public static ScrollView Scroll(View content) => new() { Content = content };

    /// <summary>Standard page body padding wrapper.</summary>
    public static VerticalStackLayout Body(params View[] children)
    {
        var s = Stack(Theme.Gap + 4, children);
        s.Padding = new Thickness(Theme.Pad, 8, Theme.Pad, 28);
        return s;
    }

    /// <summary>A sheet of paper: off-white, hairline edge, sharp corners, a faint drop shadow.</summary>
    /// <summary>
    /// The soft drop shadow under a sheet of paper. None on Android: there the shadow is drawn by a wrapper that
    /// does not follow the view's Rotation / Translation, so tilted or sliding paper left a grey box behind.
    /// </summary>
    public static Shadow PaperShadow(float opacity, double radius, double x, double y) =>
#if ANDROID
        null!; // Shadow is declared non-null, but null is how MAUI means "no shadow"
#else
        new() { Brush = Brush.Black, Opacity = opacity, Radius = (float)radius, Offset = new Point(x, y) };
#endif

    public static Border Card(View content, Color? bg = null, Color? stroke = null, double padding = Theme.Pad,
        double radius = Theme.Radius) => new()
    {
        Content = content,
        Padding = padding,
        BackgroundColor = bg ?? Theme.Paper,
        Stroke = stroke ?? Theme.Stroke,
        StrokeThickness = stroke == null ? 1 : 2,
        StrokeShape = new RoundRectangle { CornerRadius = radius },
        Shadow = Ui.PaperShadow(0.10f, 6, 0, 3),
    };

    /// <summary>Private info: a manila folder with a "GİZLİ" tab (see <see cref="Folder"/>).</summary>
    public static View SecretCard(View content, string caption = "Sadece sen görüyorsun") =>
        Folder(content, "GİZLİ", caption);

    /// <summary>Typed tag / label strip (typewriter, sharp corners).</summary>
    public static Border Pill(string text, Color bg, Color? fg = null, double size = Theme.FontCaption)
    {
        var l = Type(text, Math.Min(size, Theme.FontCaption), fg ?? Theme.Text, true, TextAlignment.Center);
        return new Border
        {
            Content = l,
            Padding = new Thickness(10, 4),
            BackgroundColor = bg,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };
    }

    public static BoxView Dot(Color c, double size = 14) => new()
    {
        Color = c,
        WidthRequest = size,
        HeightRequest = size,
        CornerRadius = size / 2,
        VerticalOptions = LayoutOptions.Center,
    };

    /// <summary>Colored dot + name.</summary>
    public static HorizontalStackLayout PlayerName(PlayerDto? p, double size = Theme.FontBody, bool bold = true, string? suffix = null)
    {
        var name = (p?.Name ?? "?") + (suffix ?? "");
        return Row(8, Dot(Theme.PlayerColor(p?.ColorIndex ?? 0), size * 0.75), Text(name, size, Theme.Text, bold));
    }

    public static Border PlayerChip(PlayerDto? p, Color? bg = null, string? trailing = null)
    {
        var row = PlayerName(p, Theme.FontBody, true);
        if (trailing != null) row.Add(Text(trailing, Theme.FontBody, Theme.TextMuted));
        return new Border
        {
            Content = row,
            Padding = new Thickness(12, 7),
            BackgroundColor = bg ?? Theme.Paper,
            Stroke = Theme.Stroke,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
        };
    }

    public static Button Button(string text, Action onTap, Color? bg = null, Color? fg = null, double height = Theme.ButtonHeight,
        double fontSize = Theme.FontButton)
    {
        var b = new Button
        {
            Text = Upper(text),
            BackgroundColor = bg ?? Theme.Accent,
            TextColor = fg ?? Theme.OnAccent,
            HeightRequest = height,
            FontSize = fontSize,
            FontFamily = Theme.FontHead,
            FontAutoScalingEnabled = false,
            CharacterSpacing = 1.5,
            CornerRadius = (int)Theme.Radius,
            BorderColor = (bg ?? Theme.Accent) == Colors.Transparent ? Colors.Transparent : Theme.Ink,
            BorderWidth = (bg ?? Theme.Accent) == Theme.Accent ? 0 : 1.5,
        };
        b.Clicked += (_, _) => { if (b.IsEnabled) { Sfx.Play(SfxKind.Tap); onTap(); } };
        Anim.AttachPressFeedback(b);
        return b;
    }

    public static Button Secondary(string text, Action onTap, double height = Theme.ButtonHeight) =>
        Button(text, onTap, Theme.Paper, Theme.Text, height);

    public static Button Ghost(string text, Action onTap, double height = 48, double fontSize = Theme.FontBody)
    {
        var b = Button(text, onTap, Colors.Transparent, Theme.TextMuted, height, fontSize);
        b.Text = text;
        b.FontFamily = Theme.FontTypeBold;
        b.CharacterSpacing = 0;
        return b;
    }

    public static void SetEnabled(VisualElement b, bool enabled)
    {
        b.IsEnabled = enabled;
        b.Opacity = enabled ? 1 : 0.38;
    }

    /// <summary>Makes any view tappable with consistent press feedback.</summary>
    public static T Tappable<T>(T v, Action onTap, bool tapSound = true) where T : View
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            if (!v.IsEnabled) return;
            if (tapSound) Sfx.Play(SfxKind.Tap);
            onTap();
            await v.ScaleToAsync(0.96, 60, Easing.CubicOut);
            await v.ScaleToAsync(1, 160, Anim.Overshoot);
        };
        v.GestureRecognizers.Add(tap);
        return v;
    }

    public static string Signed(int v) => v > 0 ? "+" + v : v < 0 ? "−" + Math.Abs(v) : "0";
    public static Color DeltaColor(int v) => v > 0 ? Theme.Success : v < 0 ? Theme.Danger : Theme.TextMuted;
}

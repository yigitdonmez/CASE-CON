using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// "Sorgu Odası" building blocks: poster headings, typewriter labels, rubber stamps, manila folders,
/// redaction bars, mugshot polaroids. Every screen is a page from the case file — see DESIGN.md.
/// </summary>
public static partial class Ui
{
    /// <summary>
    /// Turkish-correct uppercase (i → İ, ı → I). Done by hand: Android release builds run without the Turkish
    /// culture data, so ToUpper(tr-TR) there gives "GIR" instead of "GİR".
    /// </summary>
    public static string Upper(string s) => s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();

    /// <summary>
    /// Shrinks a one-line label's font until the text fits the width it is given (never above
    /// <paramref name="maxSize"/>). Letter spacing differs between platforms, so a fixed size that fits on one
    /// screen can overflow on another (the cover logo on Android).
    /// </summary>
    public static T FitWidth<T>(T label, double maxSize, double minSize = 20) where T : Label
    {
        label.FontSize = maxSize;
        double lastWidth = -1;
        label.SizeChanged += (_, _) =>
        {
            var w = label.Width;
            if (w <= 0 || Math.Abs(w - lastWidth) < 0.5) return;
            lastWidth = w;
            label.FontSize = maxSize;
            var need = label.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
            if (need > w) label.FontSize = Math.Max(minSize, Math.Floor(maxSize * w / need * 0.97));
        };
        return label;
    }

    // ---------- Type ----------

    /// <summary>Condensed poster heading (Anton), always uppercase. Use for titles, big numbers, verdicts.</summary>
    public static Label Head(string text, double size, Color? color = null, TextAlignment align = TextAlignment.Center)
    {
        var l = Fixed(Text(Upper(text), size, color, false, align), size);
        l.FontFamily = Theme.FontHead;
        l.CharacterSpacing = size >= 40 ? 0.5 : 1;
        l.LineHeight = 0.95;
        return l;
    }

    /// <summary>Typewriter text (Courier Prime). Narrator lines, file numbers, evidence notes.</summary>
    public static Label Type(string text, double size = Theme.FontCaption, Color? color = null, bool bold = false,
        TextAlignment align = TextAlignment.Start)
    {
        var l = Text(text, size, color, bold, align);
        l.FontFamily = bold ? Theme.FontTypeBold : Theme.FontType;
        return l;
    }

    /// <summary>Small tracked uppercase case-file label, e.g. "DOSYA NO · 0427".</summary>
    public static Label CaseLabel(string text, Color? color = null, TextAlignment align = TextAlignment.Start)
    {
        var l = Type(Upper(text), Theme.FontLabel, color ?? Theme.TextMuted, true, align);
        l.CharacterSpacing = 2;
        return l;
    }

    /// <summary>Dot-matrix readout — ONLY for machines inside the story (polygraph, vault display).</summary>
    public static Label Readout(string text, double size, Color? color = null, TextAlignment align = TextAlignment.Center)
    {
        var l = Fixed(Text(text, size, color, false, align), size);
        l.FontFamily = Theme.FontDot;
        l.CharacterSpacing = 1;
        return l;
    }

    /// <summary>Full-bleed paper texture behind a page (add first, spanning all rows).</summary>
    public static Image PaperBackground() => new()
    {
        Source = "paper_bg.jpg",
        Aspect = Aspect.AspectFill,
        InputTransparent = true,
    };

    // ---------- Lines ----------

    /// <summary>Hairline rule across a sheet.</summary>
    public static BoxView Rule(Color? color = null, double thickness = 1) => new()
    {
        Color = color ?? Theme.Stroke,
        HeightRequest = thickness,
        HorizontalOptions = LayoutOptions.Fill,
    };

    /// <summary>A black redaction bar (censored text). Width in device units.</summary>
    public static BoxView Redaction(double width, double height = 16) => new()
    {
        Color = Theme.Redact,
        WidthRequest = width,
        HeightRequest = height,
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Center,
    };

    // ---------- Stamps ----------

    /// <summary>
    /// Rubber-stamp action button: ink outline box, poster type, slightly rotated. Use for decisive one-shot
    /// actions (vote, lock in, accuse). Red only when the action is an accusation/betrayal.
    /// </summary>
    public static Button StampButton(string text, Action onTap, Color? ink = null, double height = 72, double rotation = -2)
    {
        var c = ink ?? Theme.Ink;
        var b = new Button
        {
            Text = Upper(text),
            FontFamily = Theme.FontHead,
            FontSize = 28,
            FontAutoScalingEnabled = false,
            CharacterSpacing = 2,
            TextColor = c,
            BackgroundColor = Colors.Transparent,
            BorderColor = c,
            BorderWidth = 3,
            CornerRadius = 4,
            HeightRequest = height,
            Rotation = rotation,
            Padding = new Thickness(18, 0),
        };
        b.Clicked += (_, _) =>
        {
            if (!b.IsEnabled) return;
            Sfx.Play(SfxKind.Stamp);
            Anim.Tick();
            _ = Anim.Thump(b);
            onTap();
        };
        return b;
    }

    /// <summary>A stamped word on the page ("SUÇLU", "GİZLİ", "ONAYLANDI"). Call <see cref="Anim.StampIn"/> to slam it.</summary>
    public static Border StampMark(string text, Color? ink = null, double size = 34, double rotation = -6)
    {
        var c = ink ?? Theme.Signal;
        var l = new Label
        {
            Text = Upper(text),
            FontFamily = Theme.FontStamp,
            FontSize = size,
            FontAutoScalingEnabled = false,
            TextColor = c,
            CharacterSpacing = size >= 28 ? 3 : 1.5,
            // A stamp is one word: never break it ("PAYLAŞT / I").
            MaxLines = 1,
            LineBreakMode = LineBreakMode.NoWrap,
            HorizontalTextAlignment = TextAlignment.Center,
        };
        return new Border
        {
            Content = l,
            Stroke = c,
            StrokeThickness = 3,
            StrokeShape = new RoundRectangle { CornerRadius = 4 },
            Padding = new Thickness(14, 2, 14, 4),
            BackgroundColor = Colors.Transparent,
            Rotation = rotation,
            Opacity = 0.9,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            // Android wraps input-transparent views in an untilted box that cut the tilted frame's corners off;
            // stamps never lie on anything tappable, so there they simply take the touch.
            InputTransparent = !OperatingSystem.IsAndroid(),
        };
    }

    // ---------- Folders & secrets ----------

    /// <summary>
    /// Manila folder for private information. Same look for every player and every role (never encode a
    /// role in the folder's color — phones lie on a shared table).
    /// </summary>
    public static View Folder(View content, string tab = "GİZLİ", string? caption = "Sadece sen görüyorsun")
    {
        var tabLabel = Type(Upper(tab), Theme.FontLabel, Theme.Ink, true);
        tabLabel.CharacterSpacing = 2;
        var tabBorder = new Border
        {
            Content = tabLabel,
            BackgroundColor = Theme.Manila,
            StrokeThickness = 0,
            Padding = new Thickness(14, 5, 14, 3),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(4, 4, 0, 0) },
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(10, 0, 0, 0),
        };
        var inner = Stack(10);
        if (caption != null) inner.Add(CaseLabel(caption, Theme.TextMuted, TextAlignment.Center));
        inner.Add(content);
        var body = new Border
        {
            Content = inner,
            BackgroundColor = Theme.Manila,
            Stroke = Theme.ManilaDark,
            StrokeThickness = 1,
            Padding = new Thickness(Theme.Pad, 14, Theme.Pad, Theme.Pad),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(0, 4, 4, 4) },
            Shadow = Ui.PaperShadow(0.14f, 8, 0, 4),
        };
        return new VerticalStackLayout { Spacing = 0, Children = { tabBorder, body } };
    }

    /// <summary>
    /// Secret that stays redacted until the player presses and holds; releasing hides it again.
    /// Use for identity/role info a glance across the table could leak.
    /// </summary>
    public static View HoldReveal(View secret, string prompt = "Basılı tut · oku", string tab = "GİZLİ")
    {
        var bars = Stack(10);
        foreach (var w in new[] { 0.92, 0.7, 0.84, 0.55 })
        {
            var bar = new BoxView { Color = Theme.Redact, HeightRequest = 18, HorizontalOptions = LayoutOptions.Fill };
            bars.Add(new Grid
            {
                ColumnDefinitions = [new(new GridLength(w, GridUnitType.Star)), new(new GridLength(1 - w, GridUnitType.Star))],
                Children = { bar },
            });
        }
        var hint = CaseLabel("☞ " + prompt, Theme.Ink, TextAlignment.Center);
        var cover = Stack(14, bars, hint);
        cover.VerticalOptions = LayoutOptions.Center;

        secret.Opacity = 0;
        var area = new Grid { MinimumHeightRequest = 120 };
        area.Add(secret);
        area.Add(cover);

        var hit = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CornerRadius = 0 };
        // No fades on the secret: a quick tap must never leave it visible (a fade still running after
        // Released used to finish at full opacity). The cover snaps back too.
        hit.Pressed += (_, _) =>
        {
            Anim.Tick();
            Sfx.Play(SfxKind.Paper);
            cover.CancelAnimations();
            secret.CancelAnimations();
            cover.Opacity = 0;
            secret.Opacity = 1;
        };
        void Hide()
        {
            cover.CancelAnimations();
            secret.CancelAnimations();
            secret.Opacity = 0;
            cover.Opacity = 1;
        }
        hit.Released += (_, _) => Hide();
        hit.Unfocused += (_, _) => Hide();
        area.Add(hit);
        return Folder(area, tab, null);
    }

    // ---------- Action tray ----------

    /// <summary>
    /// The bottom tray that holds a screen's main action (pinned under the scrolling page so it is always
    /// reachable on short phones). Ink hairline on top, translucent paper behind. Hides itself whenever its
    /// first child is hidden, so a phase-dependent button can simply toggle IsVisible.
    /// </summary>
    public static View ActionBar(params View[] children)
    {
        var inner = Stack(4, children);
        inner.Padding = new Thickness(Theme.Pad, 10, Theme.Pad, 12);
        var bar = new VerticalStackLayout
        {
            Spacing = 0,
            BackgroundColor = Theme.Bg.WithAlpha(0.94f),
            Children = { Rule(Theme.Ink, 1), inner },
        };
        if (children.Length > 0)
        {
            var lead = children[0];
            bar.IsVisible = lead.IsVisible;
            lead.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(VisualElement.IsVisible)) bar.IsVisible = lead.IsVisible;
            };
        }
        return bar;
    }

    // ---------- Suspects ----------

    /// <summary>
    /// Mugshot polaroid for a player: their ink color as the photo, the initial in poster type, the name typed
    /// underneath. <paramref name="tilt"/> in degrees (use small values, e.g. index-based −2..2).
    /// </summary>
    public static Border Polaroid(PlayerDto? p, double width = 92, double tilt = 0, string? caption = null, bool dim = false)
    {
        var color = Theme.PlayerColor(p?.ColorIndex ?? 0);
        var name = p?.Name ?? "?";
        var initial = Head(name.Length > 0 ? name[..1] : "?", width * 0.5, Theme.OnInk);
        initial.VerticalTextAlignment = TextAlignment.Center;
        var photo = new Grid { BackgroundColor = color, HeightRequest = width * 0.9 };
        // Height chart lines behind the "head".
        for (var i = 1; i <= 3; i++)
            photo.Add(new BoxView
            {
                Color = Color.FromRgba(255, 255, 255, 0.18),
                HeightRequest = 1,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(0, width * 0.9 * i / 4, 0, 0),
            });
        photo.Add(initial);

        // The print has a fixed width: shrink long names to fit, keep one line, ignore the system text size.
        var fit = width / 7.4; // characters of Courier at FontCaption that fit the print
        var nameSize = name.Length <= fit ? Theme.FontCaption : Math.Max(11, Theme.FontCaption * fit / name.Length);
        var nameLabel = Fixed(Type(name, nameSize, Theme.Ink, true, TextAlignment.Center), nameSize);
        nameLabel.LineBreakMode = LineBreakMode.TailTruncation;
        nameLabel.MaxLines = 1;
        var stack = Stack(4, photo, nameLabel);
        if (caption != null)
        {
            var cap = Fixed(CaseLabel(caption, Theme.TextMuted, TextAlignment.Center), Theme.FontLabel - 1);
            cap.CharacterSpacing = 1;
            cap.MaxLines = 2;
            cap.LineBreakMode = LineBreakMode.WordWrap;
            stack.Add(cap);
        }

        return new Border
        {
            Content = stack,
            WidthRequest = width + 12,
            Padding = new Thickness(6, 6, 6, 8),
            BackgroundColor = Theme.Paper,
            Stroke = Theme.Stroke,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Rotation = tilt,
            Opacity = dim ? 0.45 : 1,
            Shadow = Ui.PaperShadow(0.16f, 6, 1, 3),
        };
    }

    /// <summary>Deterministic small tilt for the i-th item so layouts look hand-placed, not random every frame.</summary>
    public static double Tilt(int i) => (i % 4) switch { 0 => -2.2, 1 => 1.4, 2 => -0.8, _ => 2.0 };

    // ---------- Narrator ----------

    /// <summary>
    /// The interrogator's typed line ("MÜFETTİŞ:"). Story voice only — never put rules here.
    /// Pass <paramref name="typeOut"/> to animate it like a typewriter.
    /// </summary>
    /// <summary>
    /// A dark-red ink stain (stain_a/b/c.png, see tools/make_stains.py) for paper edges on the home and lobby
    /// screens. Place it on a corner with a negative margin: the card (Border) or the screen clips the overflow,
    /// so it reads as ink soaked into the edge of the paper. Decoration only, never inside a game.
    /// </summary>
    public static Image Stain(string file, double width, LayoutOptions h, LayoutOptions v, Thickness margin,
        double rotation = 0, double opacity = 0.92) => new()
    {
        Source = file,
        WidthRequest = width,
        Aspect = Aspect.AspectFit,
        HorizontalOptions = h,
        VerticalOptions = v,
        Margin = margin,
        Rotation = rotation,
        Opacity = opacity,
        // Android boxes input-transparent views in an untilted frame that cuts tilted ink down to a rectangle;
        // the stain lies behind everything and takes no taps there anyway.
        InputTransparent = !OperatingSystem.IsAndroid(),
    };

    public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

    /// <summary>
    /// Soaks an ink stain into one corner of a paper sheet: the stain sits behind the sheet's content, about
    /// half of it past the edge (the Border clips that part). It never changes the sheet's size.
    /// Decoration only: keep it on calm paper (ledgers, records), one per screen, never on a secret folder.
    /// </summary>
    public static T Stained<T>(T sheet, Corner corner, string file = "stain_c.png", double size = 80,
        double rotation = 0, double opacity = 0.8) where T : Border
    {
        var right = corner is Corner.TopRight or Corner.BottomRight;
        var bottom = corner is Corner.BottomLeft or Corner.BottomRight;
        // Android clips a Border's content at its padding, not at its edge, so a stain could never reach the
        // edge there (it showed as a square-cut blot inside the card). The padding moves inward, onto the content;
        // the stain then shares the card's full area and only the Border's edge cuts it.
        var pad = sheet.Padding;
        sheet.Padding = 0;
        var outX = -size * 0.3;
        var outY = -size * 0.3;
        var stain = new Image
        {
            Source = file,
            WidthRequest = size,
            HeightRequest = size,
            Aspect = Aspect.AspectFit,
            Rotation = rotation,
            Opacity = opacity,
            InputTransparent = !OperatingSystem.IsAndroid(), // see Stain
            HorizontalOptions = right ? LayoutOptions.End : LayoutOptions.Start,
            VerticalOptions = bottom ? LayoutOptions.End : LayoutOptions.Start,
            // the far-side margins cancel the stain's own size, so it never makes the sheet taller or wider
            Margin = new Thickness(right ? -size : outX, bottom ? -size : outY, right ? outX : -size, bottom ? outY : -size),
        };
        var paper = new Grid();
        paper.Add(stain);
        if (sheet.Content is { } content) paper.Add(new ContentView { Content = content, Padding = pad });
        sheet.Content = paper;
        return sheet;
    }

    public static View Narrator(string line, bool typeOut = true)
    {
        var who = CaseLabel("Müfettiş", Theme.TextMuted);
        var text = Type(typeOut ? "" : line, Theme.FontBody - 2, Theme.Ink);
        if (typeOut) Anim.TypeOut(text, line);
        var bar = new BoxView { Color = Theme.Ink, WidthRequest = 3 };
        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 12 };
        g.Add(bar, 0);
        g.Add(Stack(2, who, text), 1);
        return g;
    }
}

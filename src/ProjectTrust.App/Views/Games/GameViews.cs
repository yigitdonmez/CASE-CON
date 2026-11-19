using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Maps a polymorphic GameViewDto to its screen. No catch-all arm: a missing GameKind is a compile error.</summary>
public static class GameViews
{
    public static IStateView Create(GameViewDto view, GameClient c) => view.Kind switch
    {
        GameKind.TakmaAd => new TakmaAdGame(c),
        GameKind.AcikArtirma => new AcikArtirmaGame(c),
        GameKind.FarkliEmoji => new FarkliEmojiGame(c),
        GameKind.SicakPaket => new SicakPaketGame(c),
        GameKind.Ortaklik => new OrtaklikGame(c),
        GameKind.ElBombasi => new ElBombasiGame(c),
        GameKind.Kaptan => new KaptanGame(c),
        GameKind.SahteDedektor => new SahteDedektorGame(c),
        GameKind.Azinlik => new AzinlikGame(c),
        GameKind.Soygun => new SoygunGame(c),
        GameKind.ParmakIzi => new ParmakIziGame(c),
        GameKind.LiderAvi => new LiderAviGame(c),
        GameKind.SonKasa => new SonKasaGame(c),
        GameKind.SonTetik => new SonTetikGame(c),
    };
}

/// <summary>An option for <see cref="DeskStampChoice"/>.</summary>
public sealed record DeskOption(string Key, string Label, Color Ink, string? Sub = null);

/// <summary>
/// Secret choice as rubber stamps on the table (İNANDIM / SAÇMALIYOR, KATIL / SABOTE ET, A·B·C pulları…).
/// The picked stamp is inked (filled), the others fade. Tapping another stamp changes the choice,
/// exactly like ChoiceRow did.
/// </summary>
public sealed class DeskStampChoice : Grid
{
    readonly Dictionary<string, (Border Cell, Label Label, Label? Sub, DeskOption Opt)> _cells = new();
    readonly Action<string> _onPick;
    bool _enabled = true;
    string? _selected;

    /// <param name="token">Round jury tokens (Azınlık) instead of rectangular stamps.</param>
    public DeskStampChoice(IReadOnlyList<DeskOption> options, Action<string> onPick, double height = 96, double fontSize = 30,
        bool token = false)
    {
        _onPick = onPick;
        ColumnSpacing = token ? 10 : 16;
        for (int i = 0; i < options.Count; i++)
        {
            ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var o = options[i];
            var label = Ui.Head(o.Label, fontSize, o.Ink);
            label.VerticalTextAlignment = TextAlignment.Center;
            Label? sub = null;
            var stack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            stack.Add(label);
            if (o.Sub != null)
            {
                sub = Ui.CaseLabel(o.Sub, o.Ink, TextAlignment.Center);
                stack.Add(sub);
            }
            var cell = new Border
            {
                Content = stack,
                HeightRequest = height,
                Padding = new Thickness(6, 4),
                Stroke = o.Ink,
                StrokeThickness = 3,
                BackgroundColor = Colors.Transparent,
                StrokeShape = new RoundRectangle { CornerRadius = token ? height / 2 : 4 },
                Rotation = token ? 0 : (i % 2 == 0 ? -2.5 : 1.8),
            };
            if (token)
            {
                cell.WidthRequest = height;
                cell.HorizontalOptions = LayoutOptions.Center;
            }
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) =>
            {
                if (!_enabled || !cell.IsEnabled) return;
                Sfx.Play(SfxKind.Stamp);
                Anim.Tick();
                _ = Anim.Thump(cell);
                Select(o.Key);
                _onPick(o.Key);
            };
            cell.GestureRecognizers.Add(tap);
            _cells[o.Key] = (cell, label, sub, o);
            this.Add(cell, i, 0);
        }
    }

    public void Select(string? key)
    {
        _selected = key;
        foreach (var (k, (cell, label, sub, o)) in _cells)
        {
            var sel = k == key;
            cell.BackgroundColor = sel ? o.Ink : Colors.Transparent;
            label.TextColor = sel ? Theme.OnInk : o.Ink;
            if (sub != null) sub.TextColor = sel ? Theme.OnInk : o.Ink;
            cell.Opacity = !_enabled && !sel ? 0.3 : (key != null && !sel ? 0.4 : 1);
        }
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Select(_selected);
    }
}

/// <summary>Small layout helpers shared by the "table prop" game screens.</summary>
public static class Desk
{
    /// <summary>A typed note sheet: "▸ line" items under a case label.</summary>
    public static View Notes(string title, params string[] lines)
    {
        var s = Ui.Stack(6, Ui.CaseLabel(title));
        foreach (var l in lines) s.Add(Ui.Type("▸ " + l, Theme.FontCaption, Theme.Ink));
        return Ui.Card(s, padding: 14);
    }

    /// <summary>Typed progress counter ("3/5 OY VERDİ").</summary>
    public static Label Counter() => Ui.CaseLabel("", Theme.Ink, TextAlignment.Center);

    /// <summary>One ruled line of a ledger: color dot · name (+ caption) · optional middle · right value.</summary>
    public static Grid LedgerRow(PlayerDto? p, string? caption, View? middle, View? right, bool dim = false)
    {
        var g = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 10,
            Padding = new Thickness(0, 8),
            Opacity = dim ? 0.55 : 1,
        };
        g.Add(Ui.Dot(Theme.PlayerColor(p?.ColorIndex ?? 0), 12), 0);
        var name = Ui.Text(p?.Name ?? "?", Theme.FontBody + 1, Theme.Ink, true);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var who = Ui.Stack(0, name);
        if (caption != null) who.Add(Ui.CaseLabel(caption));
        who.VerticalOptions = LayoutOptions.Center;
        g.Add(who, 1);
        if (middle != null) { middle.VerticalOptions = LayoutOptions.Center; g.Add(middle, 2); }
        if (right != null) { right.VerticalOptions = LayoutOptions.Center; g.Add(right, 3); }
        return g;
    }

    /// <summary>A paper sheet holding ruled ledger rows (one sheet, not a card per row).</summary>
    public static Border Ledger(string title, IEnumerable<View> rows, int enterOffset = 2)
    {
        var head = Ui.CaseLabel(title);
        head.Margin = new Thickness(0, 0, 0, 6);
        var s = Ui.Stack(0, head);
        var i = 0;
        foreach (var r in rows)
        {
            if (i > 0) s.Add(Ui.Rule());
            s.Add(r);
            _ = Anim.Enter(r, i++ + enterOffset);
        }
        return Ui.Card(s, padding: 16);
    }

    /// <summary>Big signed point delta in poster type.</summary>
    public static Label Delta(int d, double size = 30)
    {
        var l = Ui.Head(Ui.Signed(d), size, Ui.DeltaColor(d), TextAlignment.End);
        l.MinimumWidthRequest = 44;
        return l;
    }

    /// <summary>Small inked word for ledger rows (not animated).</summary>
    public static Border Tag(string text, Color ink, bool filled = false)
    {
        var l = Ui.Type(Ui.Upper(text), Theme.FontLabel, filled ? Theme.OnInk : ink, true, TextAlignment.Center);
        l.CharacterSpacing = 1.5;
        return new Border
        {
            Content = l,
            Stroke = ink,
            StrokeThickness = 1.5,
            BackgroundColor = filled ? ink : Colors.Transparent,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Padding = new Thickness(8, 3),
            Rotation = -1.5,
        };
    }

    /// <summary>A stamp that lands on the page now (with sound).</summary>
    public static Border Stamp(string text, Color ink, double size = 38, double rotation = -6, int delayIndex = 0)
    {
        var s = Ui.StampMark(text, ink, size, rotation);
        _ = Anim.StampIn(s, delayIndex);
        return s;
    }

    /// <summary>A suspect line: small polaroid + label + big name (narrator / leader).</summary>
    public static View Suspect(PlayerDto? p, string label, string? sub = null, double photo = 74, double tilt = -3)
    {
        var pol = Ui.Polaroid(p, photo, tilt);
        pol.VerticalOptions = LayoutOptions.Center;
        var name = Ui.Head(p?.Name ?? "?", 40, Theme.Ink, TextAlignment.Start);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var right = Ui.Stack(4, Ui.CaseLabel(label), name);
        if (sub != null) right.Add(Ui.Type(sub, Theme.FontCaption, Theme.TextMuted));
        right.VerticalOptions = LayoutOptions.Center;
        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 18 };
        g.Add(pol, 0);
        g.Add(right, 1);
        return g;
    }
}

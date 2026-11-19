using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Sıcak Paket — prop: three suspicious parcels on the table: cardboard box crossed with colored tape and
/// a shipping label ("ALICI") that shows who holds it.
/// </summary>
public sealed class SicakPaketGame(GameClient client) : GameViewBase<SicakPaketView>(client)
{
    sealed class Tile
    {
        public required string Color;
        public required Border Card;
        public required BoxView HolderDot;
        public required Label Holder, HoldText;
        public required Border Known, MustSend;
        public required BoxView HoldFill;
        public required Button Send, Steal;
        public PackageDto? Dto;
    }

    static readonly Color Cardboard = Color.FromArgb("#C9A878");
    static readonly Color CardboardDark = Color.FromArgb("#A88A5E");

    readonly Dictionary<string, Tile> _tiles = new();
    Border _sendPanel = null!;
    Label _sendTitle = null!;
    PlayerPicker _sendPicker = null!;
    string? _sendingColor;

    static string ColorName(string c) => c switch
    {
        PackageColors.Mavi => "Mavi",
        PackageColors.Kirmizi => "Kırmızı",
        PackageColors.Sari => "Sarı",
        _ => c,
    };

    protected override string PhaseLabel(SicakPaketView v) => "Paketleri gezdir";

    protected override View BuildBody(SicakPaketView v)
    {
        _tiles.Clear();
        var narrator = Ui.Narrator("Üç paket geldi. Biri ödül, ikisi bela. İçini sadece ilk açan bilir.");
        var info = Ui.Type("Süre bitince elinde kalan paketin puanını alırsın. Gelen paket 5 sn sonra gönderilebilir, 30 sn'den uzun tutulan paket çalınabilir.",
            Theme.FontLabel, Theme.TextMuted);
        var tiles = Ui.Stack(18);
        int i = 0;
        foreach (var color in PackageColors.All)
        {
            var t = BuildTile(color, i++);
            _tiles[color] = t;
            tiles.Add(t.Card);
        }

        _sendTitle = Ui.Head("", 30, Theme.Ink, TextAlignment.Start);
        _sendPicker = new PlayerPicker(p =>
        {
            if (_sendingColor == null) return;
            Sfx.Play(SfxKind.Package);
            _ = Client.Act(Actions.Send, target: p.Id, choice: _sendingColor);
            CloseSend();
        });
        var cancel = Ui.Ghost("Vazgeç", CloseSend, 44);
        _sendPanel = Ui.Card(Ui.Stack(12, Ui.CaseLabel("Kargo formu · alıcı seç", Theme.Ink), _sendTitle, Ui.Rule(Theme.Ink), _sendPicker, cancel));
        _sendPanel.IsVisible = false;

        return Page(narrator, tiles, _sendPanel, info);
    }

    /// <summary>A cardboard box with a tape cross in the package color.</summary>
    static View Box(Color tape)
    {
        var box = new Grid { WidthRequest = 78, HeightRequest = 78, BackgroundColor = Cardboard };
        box.Add(new BoxView { Color = tape, WidthRequest = 16, HorizontalOptions = LayoutOptions.Center });
        box.Add(new BoxView { Color = tape, HeightRequest = 14, VerticalOptions = LayoutOptions.Center });
        // flap seam + corner fold
        box.Add(new BoxView { Color = CardboardDark, HeightRequest = 1, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, 18, 0, 0), Opacity = 0.7 });
        var fragile = Ui.Type("KIRILIR", 8, Color.FromRgba(28, 27, 25, 0.55), true, TextAlignment.Start);
        fragile.CharacterSpacing = 1;
        fragile.VerticalOptions = LayoutOptions.End;
        fragile.Margin = new Thickness(4, 0, 0, 3);
        box.Add(fragile);
        return new Border
        {
            Content = box,
            Stroke = CardboardDark,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            VerticalOptions = LayoutOptions.Start,
            Rotation = -3,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.2f, Radius = 5, Offset = new Point(1, 3) },
        };
    }

    Tile BuildTile(string color, int index)
    {
        var c = Theme.PackageColor(color);
        var label = Ui.CaseLabel($"Kargo · {ColorName(color)} paket", Theme.Ink);
        var tapeChip = new BoxView { Color = c, WidthRequest = 22, HeightRequest = 8, VerticalOptions = LayoutOptions.Center };
        // Grid, not a horizontal stack: the label must wrap instead of running off the card (large text).
        var labelRow = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 8 };
        labelRow.Add(tapeChip, 0);
        labelRow.Add(label, 1);

        var dot = Ui.Dot(Theme.TextFaint, 10);
        var holder = Ui.Head("", 26, Theme.Ink, TextAlignment.Start);
        holder.LineBreakMode = LineBreakMode.TailTruncation;
        holder.MaxLines = 1;
        var aliciRow = Ui.Row(6, Ui.Type("ALICI:", Theme.FontLabel, Theme.TextMuted, true), dot);
        var known = Ui.Pill("", Theme.Manila, Theme.Ink, Theme.FontCaption);
        known.HorizontalOptions = LayoutOptions.Start;
        known.Stroke = Theme.ManilaDark;
        known.StrokeThickness = 1;
        var must = Ui.Pill("MUTLAKA GÖNDER", Theme.Signal, Theme.OnInk, 12);
        must.HorizontalOptions = LayoutOptions.Start;
        Anim.StartBreathing(must, 0.06, 900);

        var holdTrack = new BoxView { Color = Theme.Surface2, HeightRequest = 4 };
        var holdFill = new BoxView { Color = Theme.TextMuted, HeightRequest = 4, AnchorX = 0, ScaleX = 0 };
        var holdBar = new Grid { HeightRequest = 4 };
        holdBar.Add(holdTrack);
        holdBar.Add(holdFill);
        var holdText = Ui.Type("", Theme.FontLabel - 1, Theme.TextMuted);

        var send = Ui.Button("Gönder", () => OpenSend(color), Theme.Accent, Theme.OnAccent, 52, 18);
        var steal = Ui.Button("Çal!", () =>
        {
            Anim.Tick();
            _ = Client.Act(Actions.Steal, choice: color);
        }, Theme.Signal, Theme.OnInk, 52, 18);
        send.MinimumWidthRequest = steal.MinimumWidthRequest = 96;

        var mid = Ui.Stack(4, labelRow, Ui.Rule(), aliciRow, holder, known, must, holdBar, holdText);
        var grid = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 14,
        };
        var actions = Ui.Stack(0, send, steal);
        actions.VerticalOptions = LayoutOptions.Center;
        grid.Add(Box(c), 0);
        grid.Add(mid, 1);
        grid.Add(actions, 2);
        var card = new Border
        {
            Content = grid,
            Padding = new Thickness(14, 14, 14, 12),
            BackgroundColor = Theme.Paper,
            StrokeThickness = 1,
            Stroke = Theme.Stroke,
            StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
            Rotation = Ui.Tilt(index) * 0.35,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.10f, Radius = 6, Offset = new Point(0, 3) },
        };
        return new Tile
        {
            Color = color, Card = card, HolderDot = dot, Holder = holder, Known = known, MustSend = must,
            HoldFill = holdFill, HoldText = holdText, Send = send, Steal = steal,
        };
    }

    void OpenSend(string color)
    {
        // Cooldown: the button stays tappable so a press gives clear feedback instead of feeling broken.
        if (_tiles.TryGetValue(color, out var tile) && tile.Dto is { } d && SendWait(d, Now) > 0)
        {
            _ = Anim.ShakeOnce(tile.Send, 8, 3);
            Anim.Buzz(40);
            _ = Anim.Pulse(tile.HoldText, 1.12);
            return;
        }
        Anim.Tick();
        _sendingColor = color;
        _sendTitle.Text = Ui.Upper($"{ColorName(color)} paketi kime?");
        _sendPicker.SetPlayers(Others, null);
        _sendPanel.IsVisible = true;
        _ = Anim.SlideIn(_sendPanel);
    }

    void CloseSend()
    {
        _sendingColor = null;
        _sendPanel.IsVisible = false;
    }

    protected override void Refresh(SicakPaketView v)
    {
        foreach (var dto in v.Packages)
        {
            if (!_tiles.TryGetValue(dto.Color, out var t)) continue;
            var prevHolder = t.Dto?.HolderId;
            t.Dto = dto;
            var mine = dto.HolderId == Me;
            var holder = P(dto.HolderId);
            t.HolderDot.Color = holder == null ? Theme.TextFaint : Theme.PlayerColor(holder.ColorIndex);
            t.Holder.Text = mine ? "SENDE" : Ui.Upper(holder?.Name ?? "—");
            t.Holder.TextColor = mine ? Theme.Signal : Theme.Ink;
            t.Card.Stroke = mine ? Theme.Ink : Theme.Stroke;
            t.Card.StrokeThickness = mine ? 2 : 1;
            t.Known.IsVisible = dto.YourKnownValue != null;
            if (dto.YourKnownValue is int kv) ((Label)t.Known.Content!).Text = $"İÇİNDE: {Ui.Signed(kv)}";
            t.MustSend.IsVisible = mine && dto.MustBeSent;
            t.Send.IsVisible = mine;
            if (prevHolder != null && prevHolder != dto.HolderId && mine) { _ = Anim.Bounce(t.Card); Anim.Buzz(60); Sfx.Play(SfxKind.Package); }
            if (_sendingColor == dto.Color && !mine) CloseSend();
        }
        OnTick(Now);
    }

    protected override void OnTick(DateTimeOffset now)
    {
        foreach (var t in _tiles.Values)
        {
            if (t.Dto is not { } d) continue;
            var span = (d.StealableAt - d.HeldSince).TotalSeconds;
            var held = (now - d.HeldSince).TotalSeconds;
            var frac = span <= 0 ? 1 : Math.Clamp(held / span, 0, 1);
            t.HoldFill.ScaleX = frac;
            var stealable = now >= d.StealableAt;
            t.HoldFill.Color = stealable ? Theme.Signal : Theme.TextMuted;
            t.HoldText.Text = stealable ? "ÇALINABİLİR!" : $"Çalınabilir: {Math.Ceiling((d.StealableAt - now).TotalSeconds)} sn";
            t.HoldText.TextColor = stealable ? Theme.Signal : Theme.TextMuted;
            t.Steal.IsVisible = stealable && d.HolderId != Me;
            if (d.HolderId == Me)
            {
                var wait = SendWait(d, now);
                var cooling = wait > 0;
                t.Send.Text = cooling ? $"⏳ {Math.Ceiling(wait)}" : "GÖNDER";
                t.Send.BackgroundColor = cooling ? Theme.Surface2 : Theme.Accent;
                t.Send.TextColor = cooling ? Theme.TextMuted : Theme.OnAccent;
                t.Send.BorderColor = cooling ? Theme.Stroke : Theme.Ink;
                if (cooling)
                {
                    t.HoldText.Text = $"Yeni geldi: {Math.Ceiling(wait)} sn sonra gönderebilirsin";
                    t.HoldText.TextColor = Theme.Ink;
                }
            }
        }
    }

    static double SendWait(PackageDto d, DateTimeOffset now) =>
        (d.HeldSince.AddSeconds(SicakPaketRules.SendCooldownSeconds) - now).TotalSeconds;

    public override void OnGameEvent(GameEventDto e)
    {
        if (e.Kind is not (EventKinds.PackageReceived or EventKinds.PackageStolen)) return;
        if (!e.Data.TryGetValue("color", out var color) || !_tiles.TryGetValue(color, out var t)) return;
        e.Data.TryGetValue("toId", out var to);
        e.Data.TryGetValue("fromId", out var from);
        if (to == Me) return; // handled by Refresh (bounce)
        if (from == Me && e.Kind == EventKinds.PackageStolen) { _ = Anim.ShakeOnce(t.Card, 10, 4); Anim.Buzz(80); Sfx.Play(SfxKind.Bad); return; }
        _ = Anim.Whoosh(t.Card);
    }
}

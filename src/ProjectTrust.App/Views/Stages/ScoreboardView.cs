using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Stages;

/// <summary>
/// "Delil panosu": the round's findings typed as evidence notes, then the suspects' board.
/// Rows start in RankBefore order, round deltas are stamped on, points count up (with a throttled
/// counter blip), then rows slide to their RankAfter positions with a faint green/red flash.
/// </summary>
public sealed class ScoreboardView : ContentView, IStateView
{
    const double RowH = 70;

    readonly GameClient _client;
    readonly Label _file, _title, _readyCount;
    readonly VerticalStackLayout _summary = new() { Spacing = 6 };
    readonly View _summarySheet;
    readonly Grid _board = new();
    readonly CountdownBar _bar = new(Theme.Ink, 6);
    readonly Button _ready;
    readonly List<RowView> _rows = new();
    readonly List<(Label Label, string Text)> _notes = new();
    bool _started;

    sealed class RowView
    {
        public required ScoreRowDto Dto;
        public required Border Card;
        public required Label Rank, Score;
        public required Border Delta;
        public int SlotBefore, SlotAfter;
    }

    public ScoreboardView(GameClient client)
    {
        _client = client;
        _file = Ui.CaseLabel("Delil panosu");
        _title = Ui.Head("", 52, Theme.Ink, TextAlignment.Start);
        _title.Margin = new Thickness(0, 8, 0, 0);
        _readyCount = Ui.CaseLabel("", Theme.Ink);
        _ready = Ui.Button("Hazırım", () => { Anim.Tick(); _ = _client.SetReady(); }, Theme.Accent, Theme.OnAccent, 64, 22);

        _summarySheet = Ui.Card(Ui.Stack(8, Ui.CaseLabel("Tutanak", Theme.Ink), _summary), padding: 14);
        _summarySheet.Rotation = -0.7;

        var boardHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        boardHead.Add(Ui.CaseLabel("Şüpheli", Theme.Ink), 0);
        boardHead.Add(Ui.CaseLabel("Puan", Theme.Ink, TextAlignment.End), 1);
        var boardSheet = Ui.Card(Ui.Stack(4, boardHead, Ui.Rule(Theme.Ink, 1.5), _board), padding: 14);

        var body = Ui.Body(Ui.Stack(4, _file, _title), _summarySheet, boardSheet);
        body.Padding = new Thickness(Theme.Pad + 4, 18, Theme.Pad + 4, 28);
        var scroll = Ui.Scroll(body);
        var bottom = Ui.Stack(10, _bar, _readyCount, _ready);
        bottom.Padding = new Thickness(Theme.Pad, 8, Theme.Pad, 14);
        var grid = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(scroll, 0, 0);
        grid.Add(bottom, 0, 1);
        Content = grid;
    }

    public void Update(RoomStateDto s)
    {
        var r = s.Results;
        if (r == null) return;
        if (!_started)
        {
            _started = true;
            _file.Text = s.Series == null
                ? "DELİL PANOSU"
                : Ui.Upper($"Delil panosu  ·  sorgu {s.Series.GameNumber}/{s.Series.TotalGames}");
            Build(r, s.YouId);
            _ = RunAsync();
        }
        _bar.SetDeadline(r.EndsAt, _client.ServerNow);
        var ready = r.ReadyPlayerIds.Contains(s.YouId);
        var total = s.Players.Count(p => p.IsConnected || p.IsBot);
        _readyCount.Text = $"{r.ReadyPlayerIds.Count}/{Math.Max(total, r.ReadyPlayerIds.Count)} ŞÜPHELİ HAZIR";
        _ready.Text = Ui.Upper(ready ? "Hazırsın · bekleniyor" : (r.IsLastGame ? "Hükme geç" : "Hazırım"));
        _ready.BackgroundColor = ready ? Theme.Paper : Theme.Accent;
        _ready.TextColor = ready ? Theme.Blue : Theme.OnAccent;
        _ready.BorderColor = ready ? Theme.Blue : Theme.Ink;
        _ready.BorderWidth = ready ? 1.5 : 0;
        _ready.IsEnabled = !ready;
    }

    void Build(RoundResultsDto r, string youId)
    {
        _title.Text = Ui.Upper(r.Title);
        foreach (var line in r.Summary)
        {
            var l = Ui.Type("", Theme.FontCaption + 1, Theme.Ink);
            var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 6 };
            g.Add(Ui.Type("▸", Theme.FontCaption + 1, Theme.TextMuted), 0);
            g.Add(l, 1);
            _summary.Add(g);
            _notes.Add((l, line));
        }
        _summarySheet.IsVisible = r.Summary.Count > 0;

        var before = r.Rows.OrderBy(x => x.RankBefore).ThenByDescending(x => x.Before).ThenBy(x => x.Name).ToList();
        var after = r.Rows.OrderBy(x => x.RankAfter).ThenByDescending(x => x.After).ThenBy(x => x.Name).ToList();
        _board.HeightRequest = r.Rows.Count * RowH;

        foreach (var dto in before)
        {
            var isMe = dto.PlayerId == youId;
            var rank = Ui.Head(dto.RankBefore.ToString(), 30, Theme.TextMuted, TextAlignment.Start);
            rank.WidthRequest = 30;
            rank.VerticalTextAlignment = TextAlignment.Center;

            var photo = MiniShot(dto, _rows.Count);

            var name = Ui.Text(dto.Name, Theme.FontBody + 2, isMe ? Theme.Blue : Theme.Ink, true);
            name.LineBreakMode = LineBreakMode.TailTruncation;
            name.MaxLines = 1;
            var nameStack = new VerticalStackLayout { Spacing = -2, VerticalOptions = LayoutOptions.Center };
            nameStack.Add(name);
            if (isMe) nameStack.Add(Ui.CaseLabel("sen", Theme.Blue));

            var delta = DeltaStamp(dto.Delta, _rows.Count);
            delta.Opacity = 0;

            var score = Ui.Head(dto.Before.ToString(), 36, Theme.Ink, TextAlignment.End);
            score.VerticalTextAlignment = TextAlignment.Center;
            score.MinimumWidthRequest = 52;

            var g = new Grid
            {
                ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
                ColumnSpacing = 10,
            };
            g.Add(rank, 0);
            g.Add(photo, 1);
            g.Add(nameStack, 2);
            g.Add(delta, 3);
            g.Add(score, 4);
            var line = Ui.Rule();
            line.VerticalOptions = LayoutOptions.End;
            var cell = new Grid();
            cell.Add(g);
            cell.Add(line);
            var card = new Border
            {
                Content = cell,
                Padding = new Thickness(4, 0),
                HeightRequest = RowH,
                VerticalOptions = LayoutOptions.Start,
                BackgroundColor = Theme.Paper,
                StrokeThickness = 0,
                StrokeShape = new Rectangle(),
                Opacity = 0,
            };
            var rv = new RowView { Dto = dto, Card = card, Rank = rank, Score = score, Delta = delta };
            rv.SlotBefore = _rows.Count;
            rv.SlotAfter = after.IndexOf(dto);
            card.TranslationY = rv.SlotBefore * RowH;
            _rows.Add(rv);
            _board.Add(card);
        }
    }

    /// <summary>A tiny pinned mugshot: the suspect's ink with their initial.</summary>
    static View MiniShot(ScoreRowDto dto, int index)
    {
        var initial = Ui.Head(dto.Name.Length > 0 ? dto.Name[..1] : "?", 20, Theme.OnInk);
        initial.VerticalTextAlignment = TextAlignment.Center;
        return new Border
        {
            Content = initial,
            BackgroundColor = Theme.PlayerColor(dto.ColorIndex),
            Stroke = Theme.Paper,
            StrokeThickness = 3,
            StrokeShape = new Rectangle(),
            WidthRequest = 38,
            HeightRequest = 44,
            VerticalOptions = LayoutOptions.Center,
            Rotation = Ui.Tilt(index) * 1.2,
            Shadow = Ui.PaperShadow(0.18f, 3, 1, 2),
        };
    }

    /// <summary>The round's delta as a small rubber-stamped mark.</summary>
    static Border DeltaStamp(int delta, int index)
    {
        var ink = Ui.DeltaColor(delta);
        var text = delta == 0 ? "±0" : Ui.Signed(delta);
        var l = new Label
        {
            Text = text,
            FontFamily = Theme.FontStamp,
            FontSize = 20,
            TextColor = ink,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };
        return new Border
        {
            Content = l,
            Stroke = ink,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 3 },
            Padding = new Thickness(7, 0, 7, 1),
            Rotation = index % 2 == 0 ? -5 : 4,
            VerticalOptions = LayoutOptions.Center,
            MinimumWidthRequest = 44,
            // Android: an input-transparent tilted tag is cut by its untilted frame (corners of the border missing)
            InputTransparent = !OperatingSystem.IsAndroid(),
        };
    }

    async Task RunAsync()
    {
        // 1) evidence notes are typed, rows slide onto the board
        _ = TypeNotesAsync();
        for (int k = 0; k < _rows.Count; k++)
            _ = EnterRow(_rows[k].Card, k, _rows[k].SlotBefore * RowH);
        await Task.Delay(500 + _rows.Count * 60);

        // 2) deltas stamped on, points count up
        for (int k = 0; k < _rows.Count; k++)
        {
            var rv = _rows[k];
            _ = Anim.StampIn(rv.Delta, 0, sound: k == 0);
            CountUp(rv.Score, rv.Dto.Before, rv.Dto.After, 900);
            await Task.Delay(90);
        }
        await Task.Delay(1000);

        // 3) slide to new ranks
        var moved = _rows.Any(r => r.SlotAfter != r.SlotBefore);
        if (moved) { Anim.Tick(); Sfx.Play(SfxKind.Paper); }
        foreach (var rv in _rows)
        {
            rv.Rank.Text = rv.Dto.RankAfter.ToString();
            rv.Rank.TextColor = rv.Dto.RankAfter == 1 ? Theme.Ink : Theme.TextMuted;
            _ = rv.Card.TranslateToAsync(0, rv.SlotAfter * RowH, 650, Anim.InOut);
            if (rv.Dto.RankAfter < rv.Dto.RankBefore) FlashBg(rv.Card, Theme.SuccessSoft);
            else if (rv.Dto.RankAfter > rv.Dto.RankBefore) FlashBg(rv.Card, Theme.DangerSoft);
        }
    }

    async Task TypeNotesAsync()
    {
        await Task.Delay(250);
        foreach (var (label, text) in _notes)
        {
            Anim.TypeOut(label, text, 18);
            await Task.Delay(Math.Min(text.Length * 18, 1400) + 150);
        }
    }

    static DateTime _lastBlip;

    /// <summary>Signature moment: count the points up, blipping (throttled across all rows).</summary>
    static void CountUp(Label label, int from, int to, uint length)
    {
        label.Text = from.ToString();
        if (from == to) return;
        label.AbortAnimation("count");
        var shown = from;
        new Animation(v =>
        {
            var n = (int)Math.Round(v);
            if (n == shown) return;
            shown = n;
            label.Text = n.ToString();
            var now = DateTime.UtcNow;
            if ((now - _lastBlip).TotalMilliseconds >= 70)
            {
                _lastBlip = now;
                Sfx.Play(SfxKind.Count);
            }
        }, from, to, Easing.CubicOut).Commit(label, "count", 16, length, finished: (_, _) =>
        {
            label.Text = to.ToString();
            _ = Anim.Pulse(label, 1.12);
        });
    }

    static async Task EnterRow(Border card, int index, double y)
    {
        card.TranslationY = y + 18;
        await Task.Delay(index * 60);
        await Task.WhenAll(card.FadeToAsync(1, Anim.Normal, Anim.Out), card.TranslateToAsync(0, y, Anim.Normal, Anim.Out));
    }

    static void FlashBg(Border card, Color flash)
    {
        var baseColor = Theme.Paper;
        new Animation(t =>
        {
            // 0..0.3 rise, 0.3..1 fall back
            var k = 0.8 * (t < 0.3 ? t / 0.3 : 1 - (t - 0.3) / 0.7);
            card.BackgroundColor = Lerp(baseColor, flash, k);
        }, 0, 1).Commit(card, "flash", 16, 1400, Easing.Linear);
    }

    internal static Color Lerp(Color a, Color b, double t) => new(
        (float)(a.Red + (b.Red - a.Red) * t),
        (float)(a.Green + (b.Green - a.Green) * t),
        (float)(a.Blue + (b.Blue - a.Blue) * t),
        (float)(a.Alpha + (b.Alpha - a.Alpha) * t));

    public void OnGameEvent(GameEventDto e) { }
    public void Tick(DateTimeOffset now) => _bar.Tick(now);
}

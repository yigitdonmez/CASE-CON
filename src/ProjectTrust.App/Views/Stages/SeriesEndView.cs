using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Pages;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Stages;

/// <summary>
/// "Hüküm": the verdict sheet that closes the case. The winner's mugshot gets "SERBEST" slammed on it
/// (gavel), the rest of the suspects are listed with their final puan.
/// </summary>
public sealed class SeriesEndView : ContentView, IStateView
{
    readonly GameClient _client;
    readonly Label _case;
    readonly ContentView _winner = new();
    readonly VerticalStackLayout _list = new() { Spacing = 0 };
    readonly Button _lobby;
    readonly Label _waiting;
    bool _built;

    public SeriesEndView(GameClient client)
    {
        _client = client;
        _case = Ui.CaseLabel("Dava kapandı");
        _lobby = Ui.Button("Yeni dava aç", () => _ = _client.ReturnToLobby(), Theme.Accent, Theme.OnAccent, 64, 22);
        _waiting = Ui.Type("Kurucu yeni davayı açınca herkes sorgu odasına döner.", Theme.FontCaption, Theme.TextMuted, false, TextAlignment.Center);
        var leave = Ui.Ghost("Odadan çık", () => _ = LeaveAsync(), 42, Theme.FontCaption);

        var listHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        listHead.Add(Ui.CaseLabel("Son sıralama", Theme.Ink), 0);
        listHead.Add(Ui.CaseLabel("Puan", Theme.Ink, TextAlignment.End), 1);
        var sheet = Ui.Card(Ui.Stack(4, listHead, Ui.Rule(Theme.Ink, 1.5), _list), padding: 14);
        sheet.Rotation = 0.6;

        var body = Ui.Body(
            _case,
            Verdict(),
            Ui.Rule(Theme.Ink, 1.5),
            _winner,
            sheet);
        body.Padding = new Thickness(Theme.Pad + 4, 18, Theme.Pad + 4, 28);
        var scroll = Ui.Scroll(body);
        var bottom = Ui.Stack(4, _lobby, _waiting, leave);
        bottom.Padding = new Thickness(Theme.Pad, 8, Theme.Pad, 10);
        var grid = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(scroll, 0, 0);
        grid.Add(bottom, 0, 1);
        Content = grid;
    }

    public void Update(RoomStateDto s)
    {
        var isHost = s.HostId == s.YouId;
        _lobby.IsVisible = isHost;
        _waiting.IsVisible = !isHost;
        if (_built || s.Results == null) return;
        _built = true;
        if (s.Code is { Length: > 0 } && CaseNo.Seed == "TRUST") CaseNo.Seed = s.Code;
        _case.Text = Ui.Upper($"Dava {CaseNo.Case}  ·  kapandı");

        var rows = s.Results.Rows.OrderBy(r => r.RankAfter).ThenByDescending(r => r.After).ToList();
        if (rows.Count == 0) return;
        var winners = rows.Where(r => r.RankAfter == rows[0].RankAfter).ToList();
        _winner.Content = WinnerBlock(winners, s.YouId);

        var lastRank = rows[^1].RankAfter;
        int i = 0;
        foreach (var r in rows)
        {
            var row = RankRow(r, r.PlayerId == s.YouId, i, r.RankAfter == rows[0].RankAfter,
                rows.Count > 2 && r.RankAfter == lastRank && lastRank != rows[0].RankAfter);
            _list.Add(row);
            _ = Anim.SlideIn(row, 14 + i++, 24);
        }
    }

    static Label Verdict()
    {
        var l = Ui.Head("Hüküm", 92, Theme.Ink, TextAlignment.Start);
        l.Margin = new Thickness(0, 18, 0, 0);
        return l;
    }

    View WinnerBlock(List<ScoreRowDto> winners, string youId)
    {
        var top = winners[0];
        var photo = Ui.Polaroid(new PlayerDto(top.PlayerId, top.Name, top.After, top.ColorIndex, false, false, true), 132, -3);
        var stamp = Ui.StampMark("Serbest", Theme.Blue, 24, -14);
        if (stamp.Content is Label sl) sl.LineBreakMode = LineBreakMode.NoWrap;
        stamp.BackgroundColor = Color.FromRgba(251, 248, 242, 0.55);
        stamp.VerticalOptions = LayoutOptions.Center;
        stamp.HorizontalOptions = LayoutOptions.Center;
        stamp.Margin = new Thickness(-24, 0, -24, 30);
        var photoArea = new Grid { WidthRequest = 160, Padding = new Thickness(4, 6) };
        photoArea.Add(photo);
        photoArea.Add(stamp);

        var names = string.Join(" · ", winners.Select(w => w.Name));
        var name = Ui.Head(names, winners.Count > 1 ? 30 : 44, Theme.Ink, TextAlignment.Start);
        name.Margin = new Thickness(0, 6, 0, 0);
        name.LineBreakMode = LineBreakMode.WordWrap;
        var pts = Ui.Head($"{top.After}", 64, Theme.Ink, TextAlignment.Start);
        pts.Margin = new Thickness(0, 12, 0, 0);
        var ptsUnit = Ui.CaseLabel("puan", Theme.TextMuted);
        var verdict = Ui.Type(winners.Any(w => w.PlayerId == youId)
            ? "Delil yetersiz. Bu odadan elini kolunu sallayarak çıkıyorsun."
            : "Delil yetersiz. Bu şüpheli serbest bırakıldı.", Theme.FontCaption, Theme.Ink);
        var info = Ui.Stack(2, Ui.CaseLabel(winners.Count > 1 ? "Serbest kalanlar" : "Serbest kalan"), name, pts, ptsUnit);
        info.Spacing = 2;
        info.VerticalOptions = LayoutOptions.Center;

        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 14 };
        g.Add(photoArea, 0);
        g.Add(info, 1);
        var block = Ui.Stack(10, g, verdict);

        _ = RevealAsync(photo, stamp, pts, top.After);
        return block;
    }

    static async Task RevealAsync(View photo, View stamp, Label pts, int points)
    {
        stamp.Opacity = 0;
        pts.Text = "0";
        _ = Anim.SlideIn(photo, 0, 70);
        await Task.Delay(500);
        CountPoints(pts, points);
        await Task.Delay(900);
        Sfx.Play(SfxKind.Gavel);
        Anim.Buzz(60);
        await Anim.StampIn(stamp, 0, sound: false);
        _ = Anim.ShakeOnce(photo, 5, 4);
    }

    static void CountPoints(Label label, int to)
    {
        if (to <= 0) { label.Text = to.ToString(); return; }
        var shown = 0;
        var last = DateTime.MinValue;
        new Animation(v =>
        {
            var n = (int)Math.Round(v);
            if (n == shown) return;
            shown = n;
            label.Text = n.ToString();
            if ((DateTime.UtcNow - last).TotalMilliseconds >= 70) { last = DateTime.UtcNow; Sfx.Play(SfxKind.Count); }
        }, 0, to, Easing.CubicOut).Commit(label, "count", 16, 800, finished: (_, _) => label.Text = to.ToString());
    }

    static View RankRow(ScoreRowDto r, bool isMe, int index, bool winner, bool last)
    {
        var rank = Ui.Head(r.RankAfter.ToString(), 30, winner ? Theme.Ink : Theme.TextMuted, TextAlignment.Start);
        rank.WidthRequest = 30;
        rank.VerticalTextAlignment = TextAlignment.Center;
        var initial = Ui.Head(r.Name.Length > 0 ? r.Name[..1] : "?", 18, Theme.OnInk);
        initial.VerticalTextAlignment = TextAlignment.Center;
        var shot = new Border
        {
            Content = initial,
            BackgroundColor = Theme.PlayerColor(r.ColorIndex),
            Stroke = Theme.Paper,
            StrokeThickness = 3,
            StrokeShape = new Rectangle(),
            WidthRequest = 34,
            HeightRequest = 40,
            Rotation = Ui.Tilt(index),
            VerticalOptions = LayoutOptions.Center,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.18f, Radius = 3, Offset = new Point(1, 2) },
        };
        var name = Ui.Text(r.Name, Theme.FontBody + 2, isMe ? Theme.Blue : Theme.Ink, true);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var nameStack = new VerticalStackLayout { Spacing = -2, VerticalOptions = LayoutOptions.Center };
        nameStack.Add(name);
        if (isMe) nameStack.Add(Ui.CaseLabel("sen", Theme.Blue));

        View? mark = null;
        if (winner) mark = SmallStamp("Serbest", Theme.Blue, index);
        else if (last) mark = SmallStamp("Tutuklu", Theme.Signal, index);

        var pts = Ui.Head(r.After.ToString(), 32, Theme.Ink, TextAlignment.End);
        pts.VerticalTextAlignment = TextAlignment.Center;
        pts.MinimumWidthRequest = 48;

        var g = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 10,
            Padding = new Thickness(2, 10),
        };
        g.Add(rank, 0);
        g.Add(shot, 1);
        g.Add(nameStack, 2);
        if (mark != null) g.Add(mark, 3);
        g.Add(pts, 4);
        return new VerticalStackLayout { Spacing = 0, Children = { g, Ui.Rule() } };
    }

    static Border SmallStamp(string text, Color ink, int index)
    {
        var s = Ui.StampMark(text, ink, 14, index % 2 == 0 ? -6 : 5);
        s.StrokeThickness = 2;
        s.Padding = new Thickness(6, 0, 6, 1);
        return s;
    }

    async Task LeaveAsync()
    {
        Element? e = this;
        while (e != null && e is not RoomPage) e = e.Parent;
        if (e is RoomPage page) await page.ConfirmLeaveAsync();
    }

    public void OnGameEvent(GameEventDto e) { }
    public void Tick(DateTimeOffset serverNow) { }
}

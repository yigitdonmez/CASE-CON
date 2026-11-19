using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Stages;

/// <summary>
/// "Brifing": the Müfettiş's typed note for the next interrogation, then the rules (from the server)
/// listed article by article on a ruled sheet.
/// </summary>
public sealed class IntroView : ContentView, IStateView
{
    readonly GameClient _client;
    readonly Label _series, _title, _tagline, _readyCount, _seconds;
    readonly Border _final;
    readonly ContentView _narrator = new();
    readonly VerticalStackLayout _rules = new() { Spacing = 0 };
    readonly View _sheet;
    readonly CountdownBar _bar = new(Theme.Ink, 6);
    readonly Button _ready;
    bool _built;

    public IntroView(GameClient client)
    {
        _client = client;
        _series = Ui.CaseLabel("");
        _final = Ui.StampMark("Final", Theme.Ink, 20, 6);
        _final.HorizontalOptions = LayoutOptions.End;
        _final.VerticalOptions = LayoutOptions.Start;
        _final.IsVisible = false;
        _title = Ui.Head("", 60, Theme.Ink, TextAlignment.Start);
        _title.Margin = new Thickness(0, 6, 0, 0);
        _tagline = Ui.Text("", Theme.FontBody + 2, Theme.TextMuted);
        _readyCount = Ui.CaseLabel("", Theme.Ink);
        _seconds = Ui.CaseLabel("", Theme.TextMuted, TextAlignment.End);
        _ready = Ui.Button("Hazırım", () => { Anim.Tick(); _ = _client.SetReady(); }, Theme.Accent, Theme.OnAccent, 66, 24);

        var top = new Grid();
        top.Add(Ui.Stack(6, _series, Ui.CaseLabel("Brifing", Theme.Ink)));
        top.Add(_final);

        // Ruled sheet: double rule on top, a margin line on the left, articles separated by hairlines.
        var sheetHead = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        sheetHead.Add(Ui.CaseLabel("Kurallar · madde madde", Theme.Ink), 0);
        sheetHead.Add(Ui.CaseLabel("Ek-1", Theme.TextMuted), 1);
        var sheetBody = Ui.Stack(8, sheetHead, Ui.Rule(Theme.Ink, 1.5), _rules);
        var sheet = Ui.Card(sheetBody, padding: 16);
        sheet.Rotation = 0.5;
        _sheet = sheet;

        var body = Ui.Body(top, _title, _tagline, _narrator, _sheet);
        body.Spacing = 14;
        body.Padding = new Thickness(Theme.Pad + 4, 18, Theme.Pad + 4, 28);
        var scroll = Ui.Scroll(body);

        var bottomInfo = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        bottomInfo.Add(_readyCount, 0);
        bottomInfo.Add(_seconds, 1);
        var bottom = Ui.Stack(10, _bar, bottomInfo, _ready);
        bottom.Padding = new Thickness(Theme.Pad, 8, Theme.Pad, 14);

        var grid = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(scroll, 0, 0);
        grid.Add(bottom, 0, 1);
        Content = grid;
    }

    public void Update(RoomStateDto s)
    {
        var intro = s.Intro;
        if (intro == null) return;
        if (!_built)
        {
            _built = true;
            if (s.Code is { Length: > 0 } && CaseNo.Seed == "TRUST") CaseNo.Seed = s.Code;
            _title.Text = Ui.Upper(intro.Title);
            _tagline.Text = intro.Tagline;
            _narrator.Content = Ui.Narrator(GameInfo.Story(intro.Game));
            _rules.Clear();
            for (int i = 0; i < intro.Rules.Count; i++)
            {
                var row = Article(i, intro.Rules[i]);
                _rules.Add(row);
                if (i < intro.Rules.Count - 1) _rules.Add(Ui.Rule());
            }
            Sfx.Play(SfxKind.Bell);
            _ = Anim.SlideIn(_title, 0, 30);
            _ = Anim.SlideIn(_sheet, 3, 80);
            if (s.Series?.IsFinal == true) _ = Anim.StampIn(_final, 4);
        }
        _series.Text = s.Series == null
            ? "SORGU KAYDI"
            : Ui.Upper($"Sorgu {s.Series.GameNumber}/{s.Series.TotalGames}  ·  dosya {CaseNo.Of(s.Series.GameNumber)}");
        _final.IsVisible = s.Series?.IsFinal == true;
        _bar.SetDeadline(intro.EndsAt, _client.ServerNow, intro.ReadSeconds);

        var ready = intro.ReadyPlayerIds.Contains(s.YouId);
        var total = s.Players.Count(p => p.IsConnected || p.IsBot);
        _readyCount.Text = $"{intro.ReadyPlayerIds.Count}/{Math.Max(total, intro.ReadyPlayerIds.Count)} ŞÜPHELİ HAZIR";
        _ready.Text = Ui.Upper(ready ? "Hazırsın · bekleniyor" : "Hazırım");
        _ready.BackgroundColor = ready ? Theme.Paper : Theme.Accent;
        _ready.TextColor = ready ? Theme.Blue : Theme.OnAccent;
        _ready.BorderColor = ready ? Theme.Blue : Theme.Ink;
        _ready.BorderWidth = ready ? 1.5 : 0;
        _ready.IsEnabled = !ready;
        Tick(_client.ServerNow);
    }

    /// <summary>One numbered rule line on the ruled sheet (also used by the in-game rules sheet).</summary>
    public static View Article(int i, string text, bool animate = true)
    {
        var num = Ui.Head($"{i + 1:00}", 26, Theme.Ink, TextAlignment.Start);
        num.WidthRequest = 36;
        num.VerticalOptions = LayoutOptions.Start;
        num.Margin = new Thickness(0, 2, 0, 0);
        var margin = new BoxView { Color = Theme.Stroke, WidthRequest = 1 };
        var line = Ui.Text(text, Theme.FontBody + 1, Theme.Ink);
        var row = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)],
            ColumnSpacing = 10,
            Padding = new Thickness(0, 10),
        };
        row.Add(num, 0);
        row.Add(margin, 1);
        row.Add(line, 2);
        if (animate) _ = Anim.Enter(row, i + 4, 10);
        return row;
    }

    public void OnGameEvent(GameEventDto e) { }

    public void Tick(DateTimeOffset now)
    {
        _bar.Tick(now);
        _seconds.Text = $"{Math.Ceiling(_bar.Remaining)} SN";
    }
}

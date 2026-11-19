using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Parmak İzi — prop: the interrogation lamp in a dark room. The lamp lights on this phone's synced clock at the
/// server's LightAt; the reaction is measured here (ms since the lamp actually lit) so latency doesn't matter.
/// Tapping in the dark leaves a fingerprint (−1).
/// </summary>
public sealed class ParmakIziGame(GameClient client) : GameViewBase<ParmakIziView>(client)
{
    static readonly Color LampOff = Color.FromArgb("#3A3833");
    static readonly Color LampOn = Color.FromArgb("#F6E7B0");

    Border? _room;
    Ellipse? _lamp;
    Label? _big, _small;
    readonly Stopwatch _sinceLit = new();
    bool _lit, _pressed;
    int _armedRound = -1;

    protected override string PhaseLabel(ParmakIziView v) => v.Phase switch
    {
        ParmakIziPhases.Armed => $"Tur {v.Round}/{v.TotalRounds} · lambayı bekle",
        ParmakIziPhases.Reveal => $"Tur {v.Round}/{v.TotalRounds} · sonuç",
        _ => v.Phase,
    };

    protected override string BodyKey(ParmakIziView v) => $"{v.Phase}:{v.Round}";

    protected override View BuildBody(ParmakIziView v) =>
        v.Phase == ParmakIziPhases.Armed ? BuildRoom(v) : BuildReveal(v);

    // ---------- Armed: the dark room ----------

    View BuildRoom(ParmakIziView v)
    {
        _lit = false;
        _pressed = v.YourPress != null;
        _sinceLit.Reset();

        _lamp = new Ellipse { Fill = new SolidColorBrush(LampOff), WidthRequest = 120, HeightRequest = 120, HorizontalOptions = LayoutOptions.Center };
        var shade = new Polygon
        {
            Points = [new(30, 0), new(90, 0), new(120, 46), new(0, 46)],
            Fill = new SolidColorBrush(Color.FromArgb("#1F1E1B")),
            HorizontalOptions = LayoutOptions.Center,
        };
        var cord = new BoxView { Color = Color.FromArgb("#55524B"), WidthRequest = 2, HeightRequest = 36, HorizontalOptions = LayoutOptions.Center };
        _big = Ui.Head("Bekle…", 64, Color.FromArgb("#6E6A61"));
        _small = Ui.CaseLabel("Lamba yanınca ekrana bas", Color.FromArgb("#8D877B"), TextAlignment.Center);
        var lampStack = Ui.Stack(0, cord, shade, _lamp);
        lampStack.Margin = new Thickness(0, -10, 0, 0);
        var inner = Ui.Stack(26, lampStack, _big, _small);
        inner.VerticalOptions = LayoutOptions.Center;

        _room = new Border
        {
            Content = inner,
            BackgroundColor = Theme.Redact,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 4 },
            Padding = new Thickness(16, 0, 16, 24),
        };
        // A transparent button on top: Pressed fires on touch-down (faster than a tap gesture).
        var hit = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CornerRadius = 4 };
        hit.Pressed += (_, _) => OnPress();
        var area = new Grid();
        area.Add(_room);
        area.Add(hit);

        var round = Ui.CaseLabel($"Tur {v.Round}/{v.TotalRounds} · erken basan iz bırakır (−1)", Theme.Ink);
        var page = new Grid
        {
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)],
            RowSpacing = 12,
            Padding = new Thickness(Theme.Pad, 8, Theme.Pad, 18),
        };
        page.Add(round, 0, 0);
        page.Add(area, 0, 1);

        if (_pressed) ShowPress(v.YourPress!);
        else ScheduleLamp(v);
        return page;
    }

    void ScheduleLamp(ParmakIziView v)
    {
        if (v.LightAt is not { } at) return;
        var round = v.Round;
        _armedRound = round;
        var wait = at - Now;
        if (wait <= TimeSpan.Zero) { Light(); return; }
        Dispatcher.DispatchDelayed(wait, () => { if (_armedRound == round && Cur.Phase == ParmakIziPhases.Armed) Light(); });
    }

    void Light()
    {
        if (_lit || _pressed || _room == null) return;
        _lit = true;
        _sinceLit.Restart();
        _room.BackgroundColor = Theme.Paper;
        _lamp!.Fill = new SolidColorBrush(LampOn);
        _lamp.Shadow = new Shadow { Brush = new SolidColorBrush(LampOn), Radius = 40, Opacity = 0.9f };
        _big!.Text = "BAS!";
        _big.TextColor = Theme.Ink;
        _small!.Text = Ui.Upper("Şimdi!");
        _small.TextColor = Theme.Ink;
        Sfx.Play(SfxKind.Lamp);
    }

    void OnPress()
    {
        if (_pressed || Cur.Phase != ParmakIziPhases.Armed) return;
        _pressed = true;
        if (_lit)
        {
            var ms = (int)_sinceLit.ElapsedMilliseconds;
            Anim.Tick();
            Sfx.Play(SfxKind.Stamp);
            _ = Client.Act(Actions.Press, flag: true, number: ms);
            ShowPress(new PressDto(ms, false));
        }
        else
        {
            Anim.Buzz(160);
            Sfx.Play(SfxKind.Bad);
            _ = Client.Act(Actions.Press, flag: false);
            ShowPress(new PressDto(null, true));
        }
    }

    void ShowPress(PressDto p)
    {
        if (_room == null) return;
        if (p.Early)
        {
            _room.BackgroundColor = Theme.Redact;
            _room.Stroke = Theme.Signal;
            _room.StrokeThickness = 4;
            _big!.Text = "ERKEN!";
            _big.TextColor = Theme.Signal;
            _small!.Text = Ui.Upper("Parmak izi bıraktın · −1");
            _small.TextColor = Theme.Signal;
            _ = Anim.ShakeOnce(_room, 12, 5);
        }
        else
        {
            _big!.Text = $"{p.Ms} MS";
            _big.TextColor = Theme.Blue;
            _small!.Text = Ui.Upper("Kaydedildi · diğerleri bekleniyor");
            _small.TextColor = Theme.Blue;
            _ = Anim.Pulse(_big, 1.1);
        }
    }

    // ---------- Reveal: the round's fingerprint card ----------

    View BuildReveal(ParmakIziView v)
    {
        var rows = Ui.Stack(0);
        var i = 0;
        foreach (var p in v.Presses)
        {
            var player = P(p.PlayerId);
            var caption = p.PlayerId == Me ? "sen" : null;
            var value = p.Early
                ? Ui.Head("Erken −1", 24, Theme.Signal, TextAlignment.End)
                : p.Ms is int ms
                    ? Ui.Head($"{ms} ms", 28, p.Fastest ? Theme.Success : Theme.Ink, TextAlignment.End)
                    : Ui.Type("basmadı", Theme.FontCaption, Theme.TextMuted, false, TextAlignment.End);
            View? middle = p.Fastest ? Ui.StampMark("En hızlı +1", Theme.Success, 15, -4) : null;
            var row = Desk.LedgerRow(player, caption, middle, value, dim: p.Ms == null && !p.Early);
            rows.Add(row);
            rows.Add(Ui.Rule());
            _ = Anim.Enter(row, i++);
        }

        var mine = v.Presses.FirstOrDefault(p => p.PlayerId == Me);
        if (mine?.Fastest == true) Sfx.Play(SfxKind.Good);
        else if (mine?.Early == true) Sfx.Play(SfxKind.Bad);
        else Sfx.Play(SfxKind.Paper);

        var tally = string.Join("  ·  ", v.Tally.Where(t => t.Value != 0).OrderByDescending(t => t.Value)
            .Select(t => $"{NameOf(t.Key)} {Ui.Signed(t.Value)}"));
        var sheet = Ui.Card(Ui.Stack(8,
            Ui.CaseLabel($"Parmak izi kaydı · tur {v.Round}/{v.TotalRounds}", Theme.Ink),
            Ui.Rule(Theme.Ink),
            rows,
            Ui.CaseLabel(string.IsNullOrEmpty(tally) ? "Henüz puan yok" : "Toplam · " + tally, Theme.TextMuted)), padding: 16);
        Ui.Stained(sheet, Ui.Corner.TopRight, "stain_a.png", 92, 35);
        sheet.Rotation = -0.6;
        return Page(Ui.Narrator(v.Round < v.TotalRounds ? "Not ettim. Lamba birazdan yine yanacak." : "Parmak izleri dosyada. Sorgu bitti."),
            sheet);
    }

    protected override void Refresh(ParmakIziView v)
    {
        // Server-side verdict for my tap (e.g. a "superhuman" tap counted as early) wins over the local guess.
        if (v.Phase == ParmakIziPhases.Armed && v.YourPress is { Early: true } p && _room != null && _big?.Text != "ERKEN!")
        {
            _pressed = true;
            ShowPress(p);
        }
    }
}

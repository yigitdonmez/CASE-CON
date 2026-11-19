using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Ortaklık — literally a prisoner's dilemma: two suspects in separate cells, one statement form each.
/// "Paylaş" / "Çal" are rubber stamps; the reveal stamps both forms.
/// </summary>
public sealed class OrtaklikGame(GameClient client) : GameViewBase<OrtaklikView>(client)
{
    Label _total = null!;
    Button? _share, _steal;
    bool _revealSoundPlayed;

    protected override string PhaseLabel(OrtaklikView v) => v.Phase switch
    {
        OrtaklikPhases.Talk => "Pazarlık",
        OrtaklikPhases.Choose => "Gizli seçim",
        OrtaklikPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    protected override string BodyKey(OrtaklikView v) => $"{v.Phase}:{v.Round}";

    protected override View BuildBody(OrtaklikView v)
    {
        _share = _steal = null;
        _revealSoundPlayed = false;
        _total = Ui.Type("", Theme.FontLabel + 1, Theme.Ink, true, TextAlignment.End);
        var top = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        top.Add(Ui.CaseLabel($"İfade formu · tur {v.Round}/{v.TotalRounds}", Theme.Ink), 0);
        top.Add(_total, 1);

        if (v.Phase == OrtaklikPhases.Reveal && v.RoundResults != null)
            return Page(top, Ui.Rule(Theme.Ink), BuildReveal(v));

        var partner = P(v.YourPartnerId);
        if (partner == null)
        {
            var waiting = Ui.Stack(4,
                Ui.Head("Bu tur beklemedesin", 40, Theme.Ink, TextAlignment.Start),
                Ui.Text("Diğer eşleri izle, kim kime ihanet ediyor?", Theme.FontBody, Theme.TextMuted));
            return Page(top, Ui.Rule(Theme.Ink), waiting, PairsSheet(v));
        }

        var cells = Cells(P(Me), partner, null, null);
        _ = Anim.SlideIn(cells);

        if (v.Phase == OrtaklikPhases.Choose)
        {
            _share = Ui.StampButton("Paylaş", () => Pick(Choices.Paylas), Theme.Ink, 84, -3);
            _steal = Ui.StampButton("Çal", () => Pick(Choices.Cal), Theme.Signal, 84, 2.5);
            var choiceGrid = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 16, Padding = new Thickness(4, 6) };
            choiceGrid.Add(_share, 0);
            choiceGrid.Add(_steal, 1);
            var form = Ui.Card(Ui.Stack(10,
                Ui.CaseLabel("İfaden · tek seçim, gizli", Theme.Ink),
                Ui.Rule(Theme.Ink),
                choiceGrid,
                Ui.Rule(),
                Ui.Type("Seçimin gizli. İkiniz de Paylaş: +1/+1 · Biri Çal: +2/−1 · İkiniz de Çal: −2/−2", Theme.FontLabel, Theme.TextMuted)),
                padding: 14);
            return Page(top, Ui.Rule(Theme.Ink), cells, form);
        }

        return Page(top, Ui.Rule(Theme.Ink),
            Ui.Narrator("Ayrı hücreler, aynı suç. Biri konuşursa diğeri yanar."),
            cells,
            Ui.Text("Konuşun, söz verin… Sözler bağlayıcı değil.", Theme.FontBody, Theme.TextMuted),
            PairsSheet(v));
    }

    void Pick(string key)
    {
        ShowChoice(key);
        _ = Client.Act(Actions.Choose, choice: key);
    }

    void ShowChoice(string? key)
    {
        if (_share == null || _steal == null) return;
        Style(_share, Theme.Ink, key == Choices.Paylas, key);
        Style(_steal, Theme.Signal, key == Choices.Cal, key);

        static void Style(Button b, Color ink, bool sel, string? key)
        {
            b.BackgroundColor = sel ? ink : Colors.Transparent;
            b.TextColor = sel ? Theme.OnInk : ink;
            b.Opacity = key != null && !sel ? 0.4 : 1;
        }
    }

    /// <summary>Two cells side by side, each holding a mugshot behind bars; optional stamp + delta under each.</summary>
    View Cells(PlayerDto? a, PlayerDto? b, (string Choice, int Delta)? ra, (string Choice, int Delta)? rb, int stampIndex = 0)
    {
        var g = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 14 };
        g.Add(Cell(a, "Hücre A", a?.Id == Me, ra, stampIndex), 0);
        g.Add(Cell(b, "Hücre B", b?.Id == Me, rb, stampIndex + 1), 1);
        return g;
    }

    View Cell(PlayerDto? p, string label, bool you, (string Choice, int Delta)? result, int stampIndex)
    {
        var photo = Ui.Polaroid(p, 100, 0);
        photo.HorizontalOptions = LayoutOptions.Center;
        var bars = new Grid { InputTransparent = true, HorizontalOptions = LayoutOptions.Fill };
        for (var i = 0; i < 6; i++) bars.ColumnDefinitions.Add(new(GridLength.Star));
        for (var i = 1; i < 6; i++)
            bars.Add(new BoxView { Color = Theme.Ink, WidthRequest = 3, Opacity = 0.6, HorizontalOptions = LayoutOptions.Start }, i, 0);

        var inside = new Grid { Padding = new Thickness(8, 10), BackgroundColor = Theme.Surface2 };
        inside.Add(photo);
        inside.Add(bars);
        if (result is { } r)
        {
            var share = r.Choice == Choices.Paylas;
            var stamp = Ui.StampMark(share ? "Paylaştı" : "Çaldı", share ? Theme.Ink : Theme.Signal, 19, share ? -8 : 7);
            stamp.Padding = new Thickness(8, 2, 8, 4);
            stamp.BackgroundColor = Color.FromRgba(251, 248, 242, 0.85);
            inside.Add(stamp);
            _ = Anim.StampIn(stamp, stampIndex);
        }

        var stack = Ui.Stack(6, Ui.CaseLabel(you ? label + " · sen" : label, you ? Theme.Blue : Theme.TextMuted, TextAlignment.Center), new Border
        {
            Content = inside,
            Stroke = Theme.Ink,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
        });
        if (result is { } rr)
            stack.Add(Ui.Head(Ui.Signed(rr.Delta) + " puan", 30, Ui.DeltaColor(rr.Delta)));
        return stack;
    }

    View PairsSheet(OrtaklikView v)
    {
        var rows = Ui.Stack(8, Ui.CaseLabel("Bu turun eşleri", Theme.Ink), Ui.Rule(Theme.Ink));
        foreach (var pr in v.Pairs)
        {
            var mine = pr.PlayerAId == Me || pr.PlayerBId == Me;
            var g = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 8 };
            g.Add(Ui.PlayerName(P(pr.PlayerAId), Theme.FontBody, mine), 0);
            var amp = Ui.Type("&", Theme.FontCaption, Theme.TextMuted, true);
            amp.VerticalOptions = LayoutOptions.Center;
            g.Add(amp, 1);
            var right = Ui.PlayerName(P(pr.PlayerBId), Theme.FontBody, mine);
            right.HorizontalOptions = LayoutOptions.End;
            g.Add(right, 2);
            rows.Add(g);
            rows.Add(Ui.Rule());
        }
        if (rows.Children.LastOrDefault() is BoxView last) rows.Remove(last);
        return Ui.Card(rows, padding: 14);
    }

    View BuildReveal(OrtaklikView v)
    {
        var list = Ui.Stack(18);
        var mineResult = v.RoundResults!.FirstOrDefault(r => r.PlayerAId == Me || r.PlayerBId == Me);
        var others = v.RoundResults!.Where(r => r != mineResult).ToList();

        if (mineResult != null)
        {
            var r = mineResult;
            list.Add(Cells(P(r.PlayerAId), P(r.PlayerBId), (r.ChoiceA, r.DeltaA), (r.ChoiceB, r.DeltaB)));
            var myDelta = r.PlayerAId == Me ? r.DeltaA : r.DeltaB;
            _ = PlayOutcome(myDelta > 0 ? SfxKind.Good : SfxKind.Bad);
        }
        else Sfx.Play(SfxKind.Paper);

        if (others.Count > 0)
        {
            var ledger = Ui.Stack(8, Ui.CaseLabel("Diğer hücreler", Theme.Ink), Ui.Rule(Theme.Ink));
            int i = 0;
            foreach (var r in others)
            {
                var g = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 10 };
                g.Add(Half(P(r.PlayerAId), r.ChoiceA, r.DeltaA), 0);
                g.Add(Half(P(r.PlayerBId), r.ChoiceB, r.DeltaB), 1);
                ledger.Add(g);
                ledger.Add(Ui.Rule());
                _ = Anim.Enter(g, 3 + i++);
            }
            if (ledger.Children.LastOrDefault() is BoxView last) ledger.Remove(last);
            list.Add(Ui.Stained(Ui.Card(ledger, padding: 14), Ui.Corner.TopRight, "stain_b.png", 84, 140));
        }
        return list;
    }

    async Task PlayOutcome(SfxKind kind)
    {
        if (_revealSoundPlayed) return;
        _revealSoundPlayed = true;
        await Task.Delay(520);
        Sfx.Play(kind);
    }

    static View Half(PlayerDto? p, string choice, int delta)
    {
        var share = choice == Choices.Paylas;
        var name = Ui.PlayerName(p, Theme.FontBody, true);
        var verdict = Ui.Type(share ? "PAYLAŞTI" : "ÇALDI", Theme.FontLabel, share ? Theme.Ink : Theme.Signal, true);
        verdict.CharacterSpacing = 1.5;
        var d = Ui.Head(Ui.Signed(delta), 22, Ui.DeltaColor(delta), TextAlignment.Start);
        return Ui.Stack(0, name, Ui.Row(10, verdict, d));
    }

    protected override void Refresh(OrtaklikView v)
    {
        _total.Text = Ui.Upper($"Toplamın {Ui.Signed(v.YourTotal)} puan");
        _total.TextColor = Ui.DeltaColor(v.YourTotal) == Theme.TextMuted ? Theme.Ink : Ui.DeltaColor(v.YourTotal);
        ShowChoice(v.YourChoice);
    }
}

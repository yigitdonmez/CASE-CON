using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Final: the prime suspect's file. The leader tells a story; everyone else bets points on the truth.</summary>
public sealed class LiderAviGame(GameClient client) : GameViewBase<LiderAviView>(client)
{
    NumberStepper? _stepper;
    Button? _confirm;
    Label? _progress, _yourBet;
    DeskStampChoice? _vote;

    protected override string PhaseLabel(LiderAviView v) => v.Phase switch
    {
        LiderAviPhases.Betting => "Güven puanları",
        LiderAviPhases.Story => "Anlatım",
        LiderAviPhases.Voting => "Oylama",
        LiderAviPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    protected override string BodyKey(LiderAviView v) => $"{v.Phase}:{v.NarratorIndex}";

    /// <summary>The "baş şüpheli" file: a manila-edged paper sheet with the leader's mugshot clipped on.</summary>
    View SuspectFile(LiderAviView v, PlayerDto? narrator, bool compact = false)
    {
        var no = v.NarratorCount > 1 ? $"Baş şüpheli {v.NarratorIndex}/{v.NarratorCount}" : "Baş şüpheli";
        var pol = Ui.Polaroid(narrator, compact ? 70 : 104, -4);
        pol.VerticalOptions = LayoutOptions.Start;
        var name = Ui.Head(narrator?.Name ?? "?", compact ? 38 : 50, Theme.Ink, TextAlignment.Start);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var facts = Ui.Stack(6, Ui.CaseLabel("Dosya · " + no), name, Ui.Rule());
        if (!compact)
        {
            facts.Add(Ui.Type("Suç: en çok puan", Theme.FontCaption, Theme.Ink));
            facts.Add(Ui.Type("Durum: sorguda", Theme.FontCaption, Theme.Ink));
        }
        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 16 };
        g.Add(pol, 0);
        g.Add(facts, 1);
        var sheet = new Border
        {
            Content = g,
            Padding = new Thickness(14, 14, 16, 14),
            BackgroundColor = Theme.Paper,
            Stroke = Theme.Stroke,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.12f, Radius = 6, Offset = new Point(0, 3) },
        };
        Ui.Stained(sheet, Ui.Corner.TopRight, "stain_b.png", 88, 60);
        // manila folder edge peeking out underneath
        var under = new Border
        {
            BackgroundColor = Theme.Manila,
            Stroke = Theme.ManilaDark,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 3 },
            Rotation = 1.6,
            Margin = new Thickness(6, 6, -4, -6),
        };
        var stack = new Grid();
        stack.Add(under);
        stack.Add(sheet);
        return stack;
    }

    static View Command(bool truth, double size = 34)
    {
        var text = Ui.Head(Narration.CommandText(truth), size, Theme.Ink);
        return Ui.HoldReveal(Ui.Stack(6, Ui.CaseLabel("Müfettiş'in emri", Theme.TextMuted, TextAlignment.Center), text),
            "Basılı tut · emrini oku", "EMİR");
    }

    Label BetLine(LiderAviView v) =>
        Ui.Type(v.YourBet is int b ? $"Ortaya koyduğun: {b} puan" : "Puan koymadın", Theme.FontCaption + 1,
            v.YourBet != null ? Theme.Blue : Theme.TextMuted, true);

    protected override View BuildBody(LiderAviView v)
    {
        _stepper = null; _confirm = null; _vote = null; _yourBet = null;
        _progress = Desk.Counter();
        var narrator = P(v.NarratorId);
        var amNarrator = v.NarratorId == Me;

        switch (v.Phase)
        {
            case LiderAviPhases.Betting when amNarrator:
                return Page(
                    Ui.Head("Baş şüpheli sensin", 50, Theme.Ink, TextAlignment.Start),
                    Ui.Narrator("En çok puan sende. Bakalım hikâyen bunu hak ediyor mu."),
                    Command(v.YourCommandIsTruth ?? true), _progress,
                    Ui.Text("Diğerleri şu an gizlice puan koyuyor. Yanılanların koyduğu puan sana geçer.", Theme.FontBody, Theme.TextMuted));

            case LiderAviPhases.Betting:
            {
                _stepper = new NumberStepper(0, v.YourMaxBet, v.YourBet ?? 0);
                _stepper.ShowQuickChips();
                _yourBet = Ui.Type("", Theme.FontCaption + 1, Theme.Blue, true, TextAlignment.Center);
                _confirm = Ui.Button("Puanı ortaya koy", () =>
                {
                    Anim.Tick();
                    Sfx.Play(SfxKind.Stamp);
                    _ = Client.Act(Actions.PlaceBet, number: _stepper.Value);
                }, Theme.Accent, Theme.OnAccent, 64);
                var betCard = Ui.Stack(10,
                    Ui.Head("Ne kadar ortaya koyuyorsun?", 26, Theme.Ink),
                    _stepper,
                    Ui.Center($"En fazla {v.YourMaxBet} puan · Doğru bilirsen 2 katı, yanılırsan lidere geçer.", Theme.FontCaption, Theme.TextMuted));
                return PageWithAction(_confirm, SuspectFile(v, narrator),
                    Ui.Narrator("Ona ne kadar güvendiğinizi puanla gösterin."),
                    Ui.Folder(betCard, "GÜVEN", "Ne koyduğun gizli"), _yourBet, _progress);
            }

            case LiderAviPhases.Story when amNarrator:
                return Page(Ui.Head("Anlat! Herkesi inandır.", 50, Theme.Ink, TextAlignment.Start),
                    Command(v.YourCommandIsTruth ?? true, 26));
            case LiderAviPhases.Story:
                return Page(SuspectFile(v, narrator), Ui.Head("Sorgula!", 72, Theme.Ink, TextAlignment.Start), BetLine(v));

            case LiderAviPhases.Voting when amNarrator:
                return Page(Ui.Head("Dinleyiciler karar veriyor…", 44, Theme.Ink, TextAlignment.Start), _progress);
            case LiderAviPhases.Voting:
                _vote = new DeskStampChoice(
                [
                    new("true", "İNANDIM", Theme.Ink, "doğru söylüyor"),
                    new("false", "SAÇMALIYOR", Theme.Signal, "yalan söylüyor"),
                ], k => _ = Client.Act(Actions.Believe, flag: k == "true"), height: 104, fontSize: 30);
                return Page(SuspectFile(v, narrator, compact: true), BetLine(v),
                    Ui.Head("Ne düşünüyorsun?", 40, Theme.Ink, TextAlignment.Start), _vote, _progress);

            default:
            {
                var truth = v.RevealedTruth ?? false;
                var deltas = v.RevealedDeltas ?? new Dictionary<string, int>();
                var stamp = Desk.Stamp(truth ? "Gerçekti" : "Uydurmaydı", truth ? Theme.Success : Theme.Signal, 36, -7, 1);
                stamp.HorizontalOptions = LayoutOptions.End;
                stamp.VerticalOptions = LayoutOptions.End;
                stamp.Margin = new Thickness(0, 0, 4, -14);
                var file = new Grid();
                file.Add(SuspectFile(v, narrator, compact: true));
                file.Add(stamp);
                Sfx.Play(SfxKind.Gavel);
                var myDelta = deltas.GetValueOrDefault(Me);
                if (deltas.ContainsKey(Me)) Sfx.Play(myDelta > 0 ? SfxKind.Good : myDelta < 0 ? SfxKind.Bad : SfxKind.Paper);

                var rows = deltas.OrderByDescending(kv => kv.Value).Select(kv =>
                    (View)Desk.LedgerRow(P(kv.Key), kv.Key == v.NarratorId ? "baş şüpheli" : kv.Key == Me ? "sen" : null,
                        null, Desk.Delta(kv.Value, 32))).ToList();
                return Page(file, Ui.Rule(Colors.Transparent, 8), Desk.Ledger("Hüküm · puan dökümü", rows, 4));
            }
        }
    }

    protected override void Refresh(LiderAviView v)
    {
        if (_progress != null)
            _progress.Text = Ui.Upper(v.Phase == LiderAviPhases.Betting
                ? $"{v.BetCount}/{Math.Max(1, Players.Count - 1)} kişi puan koydu"
                : $"{v.VotedCount}/{Math.Max(1, Players.Count - 1)} oy verdi");
        _vote?.Select(v.YourVote?.ToString().ToLowerInvariant());
        if (_stepper != null) _stepper.SetRange(0, v.YourMaxBet);
        if (_confirm != null) _confirm.Text = Ui.Upper(v.YourBet == null ? "Puanı ortaya koy" : "Puanı güncelle");
        if (_yourBet != null) _yourBet.Text = v.YourBet is int b ? $"ONAYLANDI · {b} PUAN" : "";
    }
}

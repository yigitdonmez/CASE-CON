using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Sorgu: the jury. Three ballot tokens (A · B · C) — the fewest votes win.</summary>
public sealed class AzinlikGame(GameClient client) : GameViewBase<AzinlikView>(client)
{
    static readonly string[] Options = [Choices.A, Choices.B, Choices.C];

    DeskStampChoice? _choice;
    View? _flipPrompt;
    Label? _progress, _count;
    string _lastCount = "";

    protected override string PhaseLabel(AzinlikView v) => v.Phase switch
    {
        AzinlikPhases.Talk => "Konuşma",
        AzinlikPhases.Choose => "Gizli seçim",
        AzinlikPhases.Flip => "Çevirmeye hazır",
        AzinlikPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    /// <summary>A round jury token (pul) with a letter.</summary>
    static Border Token(string letter, double size, bool filled, Color? ink = null)
    {
        var c = ink ?? Theme.Ink;
        var l = Ui.Head(letter, size * 0.5, filled ? Theme.OnInk : c);
        l.VerticalTextAlignment = TextAlignment.Center;
        return new Border
        {
            Content = l,
            WidthRequest = size,
            HeightRequest = size,
            Stroke = c,
            StrokeThickness = 3,
            BackgroundColor = filled ? c : Theme.Paper,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = size / 2 },
            HorizontalOptions = LayoutOptions.Center,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.14f, Radius = 4, Offset = new Point(0, 2) },
        };
    }

    protected override View BuildBody(AzinlikView v)
    {
        _choice = null; _flipPrompt = null; _count = null;
        _progress = Desk.Counter();
        _lastCount = "";

        switch (v.Phase)
        {
            case AzinlikPhases.Talk:
            {
                var tokens = new Grid { ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)] };
                for (int i = 0; i < 3; i++)
                {
                    var t = Token(Options[i], 96, false);
                    t.Rotation = Ui.Tilt(i) * 2;
                    tokens.Add(t, i);
                    _ = Anim.SlideIn(t, i);
                }
                return Page(
                    Ui.Head("En az seçilen kazanır", 46, Theme.Ink, TextAlignment.Start),
                    Ui.Narrator("Jüri üç pul dağıttı. Kalabalığa uyan kaybeder."),
                    tokens,
                    Ui.Text("Ne seçeceğini söyle… ya da blöf yap. Birazdan herkes gizlice seçecek.", Theme.FontBody, Theme.TextMuted));
            }

            case AzinlikPhases.Choose:
            {
                _choice = new DeskStampChoice(Options.Select(o => new DeskOption(o, o, Theme.Ink)).ToList(), k =>
                {
                    _ = Client.Act(Actions.Choose, choice: k);
                    ShowFlipPrompt();
                }, height: 100, fontSize: 54, token: true);

                var flip = Ui.Card(Ui.Stack(4,
                    Ui.CaseLabel("Pul atıldı", Theme.TextMuted, TextAlignment.Center),
                    Ui.Head("Telefonunu ters çevir!", 34, Theme.Ink),
                    Ui.Center("Ekranın masaya baksın. 3-2-1'de hep birlikte açın.", Theme.FontBody, Theme.TextMuted)), padding: 16);
                flip.Rotation = -1;
                _flipPrompt = flip;
                _flipPrompt.IsVisible = v.YourChoice != null;
                var ballot = Ui.Card(Ui.Stack(14,
                    Ui.CaseLabel("Jüri oy pusulası · tek pul"),
                    Ui.Rule(),
                    _choice,
                    Ui.Rule(),
                    _progress), padding: 18);
                ballot.Rotation = 0.8;
                return Page(Ui.Head("Gizlice seç", 46, Theme.Ink, TextAlignment.Start),
                    Ui.Narrator("Pulunu seç. Kimseye gösterme."),
                    ballot, _flipPrompt);
            }

            case AzinlikPhases.Flip:
            {
                _count = new Label
                {
                    FontSize = 180,
                    FontFamily = Theme.FontHead,
                    TextColor = Theme.Ink,
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 24, 0, 0),
                };
                var mine = v.YourChoice != null
                    ? Ui.Stack(8, Ui.CaseLabel("Senin pulun", Theme.TextMuted, TextAlignment.Center), Token(v.YourChoice, 64, true))
                    : (View)Ui.CaseLabel("Seçim yapmadın", Theme.TextMuted, TextAlignment.Center);
                OnTick(Now);
                return Page(Ui.Head("Telefonlar ters…", 34, Theme.TextMuted), _count, mine);
            }

            default:
                return BuildReveal(v);
        }
    }

    void ShowFlipPrompt()
    {
        if (_flipPrompt == null || _flipPrompt.IsVisible) return;
        _flipPrompt.IsVisible = true;
        _ = Anim.SlideIn(_flipPrompt);
    }

    View BuildReveal(AzinlikView v)
    {
        var winners = v.WinningOptions ?? [];
        var choices = v.RevealedChoices ?? new Dictionary<string, string>();
        var won = v.YourChoice != null && winners.Contains(v.YourChoice);

        var you = Ui.Head(won ? "Kazandın! +2" : v.YourChoice == null ? "Seçim yapmadın" : "Bu sefer olmadı", 44,
            won ? Theme.Success : Theme.TextMuted, TextAlignment.Start);
        _ = Anim.Enter(you);
        Sfx.Play(SfxKind.Paper);
        if (v.YourChoice != null) Sfx.Play(won ? SfxKind.Good : SfxKind.Bad);

        // Tally: one column per token, the voters' polaroids piled underneath; the minority gets stamped.
        var tally = new Grid { ColumnSpacing = 10, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)] };
        var k = 0;
        for (int i = 0; i < 3; i++)
        {
            var o = Options[i];
            var voters = Players.Where(p => choices.TryGetValue(p.Id, out var c) && c == o).ToList();
            var win = winners.Contains(o);
            var col = Ui.Stack(8);
            var token = Token(o, 78, win, win ? Theme.Success : Theme.Ink);
            _ = Anim.FlipIn(token, i);
            col.Add(token);
            col.Add(Ui.Head($"{voters.Count} kişi", 22, win ? Theme.Success : Theme.TextMuted));
            foreach (var p in voters)
            {
                var pol = Ui.Polaroid(p, 66, Ui.Tilt(k), p.Id == Me ? "sen" : null, dim: !win);
                pol.HorizontalOptions = LayoutOptions.Center;
                col.Add(pol);
                _ = Anim.SlideIn(pol, 3 + k++);
            }
            if (win)
            {
                var stamp = Desk.Stamp("Azınlık", Theme.Success, 15, -8, 4 + voters.Count);
                stamp.Padding = new Thickness(6, 1, 6, 3);
                stamp.Margin = new Thickness(0, 6, 0, 0);
                col.Add(stamp);
            }
            tally.Add(col, i);
        }
        var others = Players.Where(p => !choices.ContainsKey(p.Id)).Select(p => p.Name).ToList();
        var page = Ui.Stack(18, you, Ui.CaseLabel("Jüri sayımı · en az seçilen +2"), tally);
        if (others.Count > 0) page.Add(Ui.Type("Pul atmayan: " + string.Join(", ", others), Theme.FontCaption, Theme.TextMuted));
        return Page(page);
    }

    protected override void Refresh(AzinlikView v)
    {
        _choice?.Select(v.YourChoice);
        if (v.YourChoice != null && _flipPrompt is { IsVisible: false }) ShowFlipPrompt();
        if (_progress != null) _progress.Text = Ui.Upper($"{v.ChosenCount}/{Players.Count} seçti");
    }

    protected override void OnTick(DateTimeOffset now)
    {
        if (_count == null || Cur.PhaseEndsAt == null) return;
        var remaining = (Cur.PhaseEndsAt.Value - now).TotalSeconds;
        var n = Math.Min(3, (int)Math.Ceiling(remaining) - 1);
        var text = n >= 1 ? n.ToString() : "AÇ!";
        if (text == _lastCount) return;
        _lastCount = text;
        _count.Text = text;
        _count.FontSize = n >= 1 ? 180 : 130;
        Sfx.Play(n >= 1 ? SfxKind.Tick : SfxKind.Paper);
        _ = Anim.Pop(_count, 0.5, 300);
        Anim.Tick();
    }
}

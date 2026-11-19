using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Farklı Emoji — prop: the "teşhis" lineup. Your emoji sits face-down in a folder (a glance at it would
/// expose the odd one); voting is picking a suspect off a height-chart lineup.
/// </summary>
public sealed class FarkliEmojiGame(GameClient client) : GameViewBase<FarkliEmojiView>(client)
{
    readonly Dictionary<string, (View Cell, Border Photo, Border Mark)> _lineup = new();
    Label? _progress;
    string? _shownVote;

    protected override string PhaseLabel(FarkliEmojiView v) =>
        v.Phase == FarkliEmojiPhases.Voting ? "Oylama" : "Sorgulama";

    protected override View BuildBody(FarkliEmojiView v)
    {
        _lineup.Clear();
        _shownVote = null;
        var voting = v.Phase == FarkliEmojiPhases.Voting;

        var emoji = Ui.Emoji(v.YourEmoji, voting ? 76 : 130);
        var secret = Ui.Stack(4, emoji,
            Ui.CaseLabel("Senin gördüğün", Theme.TextMuted, TextAlignment.Center));
        secret.VerticalOptions = LayoutOptions.Center;
        var card = Ui.HoldReveal(secret, "Basılı tut · emojine bak", "Teşhis kartı");

        var rule = Ui.StampMark("Adını söylemek yasak!", Theme.Ink, 18, -2);
        rule.HorizontalOptions = LayoutOptions.Start;

        if (!voting)
        {
            return Page(
                Ui.Narrator("Hepiniz aynı şeyi gördünüz. Biriniz hariç — ve o bunu bilmiyor."),
                card,
                rule,
                Ui.Text("Birinin emojisi farklı ve bunu bilmiyor. Soru sorun, açık vermeyin.", Theme.FontBody, Theme.TextMuted));
        }

        _progress = Ui.CaseLabel("");
        var title = Ui.Stack(6,
            Ui.CaseLabel("Teşhis sırası", Theme.Ink),
            Ui.Head("Farklı olan kim?", 40, Theme.Ink, TextAlignment.Start));
        return Page(
            Ui.Narrator("Sıraya dizin. Tanık parmağıyla gösterecek."),
            title,
            BuildLineup(),
            _progress,
            card);
    }

    /// <summary>A height-chart wall with the suspects standing in front of it; tap one to point them out.</summary>
    View BuildLineup()
    {
        var wall = new Grid { BackgroundColor = Theme.Surface, Padding = new Thickness(10, 14, 10, 12) };
        // height marks
        var marks = new VerticalStackLayout { Spacing = 0, InputTransparent = true };
        foreach (var h in new[] { "190", "180", "170", "160", "150", "140", "130" })
        {
            var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 6, HeightRequest = 34 };
            g.Add(Ui.Type(h, 10, Theme.TextFaint), 0);
            g.Add(new BoxView { Color = Theme.Stroke, HeightRequest = 1, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, 6, 0, 0) }, 1);
            marks.Add(g);
        }
        wall.Add(marks);

        var flex = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceEvenly,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Start,
            Margin = new Thickness(18, 0, 0, 0),
        };
        int i = 0;
        foreach (var p in Others)
        {
            var player = p;
            var photo = Ui.Polaroid(p, 86, Ui.Tilt(i) * 0.6, $"No. {i + 1}");
            var mark = Ui.StampMark("Bu!", Theme.Signal, 26, -12);
            mark.IsVisible = false;
            var cell = new Grid { Margin = new Thickness(4, 4, 4, 10) };
            cell.Add(photo);
            cell.Add(mark);
            Ui.Tappable(cell, () =>
            {
                if (Cur.YourVoteTargetId == player.Id && _shownVote == player.Id) return;
                ShowVote(player.Id, animate: true);
                _ = Client.Act(Actions.Vote, target: player.Id);
            });
            _lineup[p.Id] = (cell, photo, mark);
            flex.Add(cell);
            i++;
        }
        wall.Add(flex);

        return new Border
        {
            Content = wall,
            Stroke = Theme.Stroke,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 2 },
        };
    }

    void ShowVote(string? id, bool animate)
    {
        if (id == _shownVote) return;
        _shownVote = id;
        foreach (var (pid, (_, photo, mark)) in _lineup)
        {
            var sel = pid == id;
            photo.Opacity = id != null && !sel ? 0.5 : 1;
            photo.Stroke = sel ? Theme.Signal : Theme.Stroke;
            photo.StrokeThickness = sel ? 2 : 1;
            mark.IsVisible = sel;
            if (sel && animate) _ = Anim.StampIn(mark);
        }
    }

    protected override void Refresh(FarkliEmojiView v)
    {
        if (v.Phase != FarkliEmojiPhases.Voting) return;
        ShowVote(v.YourVoteTargetId, animate: false);
        if (_progress != null) _progress.Text = Ui.Upper($"{v.VotedCount}/{Players.Count} şüpheli oy verdi");
    }
}

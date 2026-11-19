using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>Shared pieces for the storytelling games (Sahte Dedektör, Lider Avı).</summary>
public static class Narration
{
    public static string CommandText(bool truth) => truth ? "GERÇEK BİR ANINI ANLAT" : "İLGİNÇ BİR ANI UYDUR";

    /// <summary>
    /// The narrator's secret order in a manila folder. Both orders look identical apart from the words
    /// (same ink, same size) so nothing leaks across the table.
    /// </summary>
    public static View CommandCard(bool truth, bool big = true)
    {
        var who = Ui.CaseLabel("Müfettiş'in emri", Theme.TextMuted, TextAlignment.Center);
        var text = Ui.Head(CommandText(truth), big ? 40 : 24, Theme.Ink);
        text.LineBreakMode = LineBreakMode.WordWrap;
        var card = Ui.Folder(Ui.Stack(6, who, text), "EMİR", "Sadece sen görüyorsun");
        if (big) _ = Anim.StampIn(text);
        return card;
    }

    /// <summary>Who is talking: their mugshot pinned left, the name in poster type, an optional typed note.</summary>
    public static View NarratorCard(PlayerDto? narrator, string caption, string? sub = null)
    {
        var photo = Ui.Polaroid(narrator, 64, -3);
        photo.VerticalOptions = LayoutOptions.Center;
        var name = Ui.Head(narrator?.Name ?? "?", 40, Theme.Ink, TextAlignment.Start);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var right = Ui.Stack(2, Ui.CaseLabel(caption), name);
        right.VerticalOptions = LayoutOptions.Center;
        if (sub != null)
        {
            var s = Ui.Type("▸ " + sub, Theme.FontBody - 1, Theme.Blue, true);
            right.Add(s);
        }
        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 16 };
        g.Add(photo, 0);
        g.Add(right, 1);
        return Ui.Card(g, padding: 14);
    }

    /// <summary>The verdict stamp slammed onto the page: GERÇEKTİ (blue ink) or UYDURMAYDI (red).</summary>
    public static View Verdict(bool truth)
    {
        var stamp = Ui.StampMark(truth ? "GERÇEKTİ" : "UYDURMAYDI", truth ? Theme.Blue : Theme.Signal, 44, truth ? -5 : 4);
        var note = Ui.CaseLabel(truth ? "Anlatılan olay kayıtlarla eşleşiyor" : "Anlatılan olay hiç yaşanmadı",
            Theme.TextMuted, TextAlignment.Center);
        var wrap = Ui.Stack(10, stamp, note);
        wrap.Padding = new Thickness(0, 12, 0, 6);
        _ = Anim.StampIn(stamp);
        return wrap;
    }

    /// <summary>Reveal row: a form line with the suspect, their vote as a small stamp, and the outcome.</summary>
    public static View VoteRow(PlayerDto? p, bool believed, bool truth, int? delta, bool isMe, int index)
    {
        var correct = believed == truth;
        var g = new Grid
        {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 12,
            Padding = new Thickness(0, 10),
        };
        var name = Ui.PlayerName(p, Theme.FontBody + 1, true, isMe ? "  (sen)" : null);
        name.VerticalOptions = LayoutOptions.Center;
        g.Add(name, 0);
        var vote = Ui.StampMark(believed ? "İNANDI" : "SAÇMALIYOR", believed ? Theme.Blue : Theme.Signal, 15,
            index % 2 == 0 ? -3 : 2);
        vote.StrokeThickness = 2;
        vote.Padding = new Thickness(8, 1, 8, 2);
        g.Add(vote, 1);
        var right = delta is int d
            ? Ui.Head(Ui.Signed(d), 28, Ui.DeltaColor(d), TextAlignment.End)
            : Ui.Head(correct ? "✓" : "✗", 26, correct ? Theme.Success : Theme.TextMuted, TextAlignment.End);
        right.MinimumWidthRequest = 44;
        right.VerticalTextAlignment = TextAlignment.Center;
        g.Add(right, 2);
        var row = new VerticalStackLayout { Spacing = 0, Children = { g, Ui.Rule() } };
        if (isMe)
        {
            var mark = new BoxView { Color = Theme.Blue, WidthRequest = 3, HorizontalOptions = LayoutOptions.Start, Margin = new Thickness(-10, 8, 0, 8) };
            var holder = new Grid();
            holder.Add(row);
            holder.Add(mark);
            _ = Anim.SlideIn(holder, index + 2, 24);
            return holder;
        }
        _ = Anim.SlideIn(row, index + 2, 24);
        return row;
    }
}

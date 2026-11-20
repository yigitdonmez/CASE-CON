using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Açık Artırma — prop: a seized item in an evidence bag with a lot tag and a hanging price tag.
/// The bid book is a typed ledger; the hint is a manila folder.
/// </summary>
public sealed class AcikArtirmaGame(GameClient client) : GameViewBase<AcikArtirmaView>(client)
{
    Label _bid = null!, _bidder = null!;
    BoxView _bidderDot = null!;
    Button _plus = null!;
    VerticalStackLayout _feed = null!;
    int _lastBid = -1;

    protected override string PhaseLabel(AcikArtirmaView v) => "Açık artırma";

    protected override View BuildBody(AcikArtirmaView v)
    {
        var narrator = Ui.Narrator("Bu eşya emanetten çıktı. Değerini bilen var mı, yoksa hepiniz mi rol yapıyorsunuz?");

        _bid = Ui.Head("0", 56, Theme.Ink, TextAlignment.Start);
        _bidderDot = Ui.Dot(Theme.TextFaint, 12);
        _bidder = Ui.Type("Henüz teklif yok", Theme.FontCaption, Theme.TextMuted, true);
        var bidderRow = Ui.Row(8, _bidderDot, _bidder);
        _bid.Margin = new Thickness(0, 4, 0, 0);
        var bidBlock = Ui.Stack(0, Ui.CaseLabel("Güncel teklif", Theme.Ink), _bid, bidderRow);
        bidBlock.VerticalOptions = LayoutOptions.Center;

        _plus = Ui.Button($"Teklif +{v.BidStep}", () =>
        {
            Anim.Tick();
            _ = Client.Act(Actions.Bid);
        }, Theme.Accent, Theme.OnAccent, 76, 32);
        _plus.VerticalOptions = LayoutOptions.Center;

        _feed = new VerticalStackLayout { Spacing = 0 };
        var ledger = Ui.Stained(Ui.Card(Ui.Stack(8,
            Ui.CaseLabel("Teklif defteri", Theme.Ink),
            Ui.Rule(Theme.Ink),
            _feed), padding: 14), Ui.Corner.TopRight, "stain_c.png", 80, 20);
        ledger.Rotation = 0.6;

        var children = new List<View> { narrator, EvidenceBag(v) };
        if (v.YourHint != null)
        {
            var hint = Ui.Folder(Ui.Stack(4,
                Ui.CaseLabel("Ekspertiz notu · gerçek değer", Theme.TextMuted, TextAlignment.Center),
                Ui.Head(v.YourHint, 34, Theme.Ink),
                Ui.Type("Paylaş, sakla ya da blöf yap.", Theme.FontLabel, Theme.TextMuted, false, TextAlignment.Center)));
            children.Add(hint);
        }
        children.Add(ledger);
        // The current bid and the bid button are the whole game under a ticking clock: pinned together at the
        // bottom, never below the fold.
        var action = new Grid { ColumnDefinitions = [new(new GridLength(0.9, GridUnitType.Star)), new(new GridLength(1.1, GridUnitType.Star))], ColumnSpacing = 12 };
        action.Add(bidBlock, 0);
        action.Add(_plus, 1);
        return PageWithAction(action, children.ToArray());
    }

    /// <summary>Clear evidence bag with an ink "DELİL" header strip, the item inside, and a price tag hanging off the corner.</summary>
    View EvidenceBag(AcikArtirmaView v)
    {
        var emoji = Ui.Emoji(v.ItemEmoji, 100);
        emoji.Margin = new Thickness(0, 14, 0, 4);
        _ = Anim.Pop(emoji);

        var stripText = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        stripText.Add(Ui.CaseLabel("Delil · emanet", Theme.OnInk), 0);
        stripText.Add(Ui.CaseLabel("Lot 0" + (v.ItemName.Sum(c => c) % 90 + 10), Theme.OnInk, TextAlignment.End), 1);
        var strip = new Border
        {
            Content = stripText,
            BackgroundColor = Theme.Ink,
            StrokeThickness = 0,
            Padding = new Thickness(12, 6),
        };
        // zip-lock seal under the strip
        var seal = new BoxView { Color = Theme.Stroke, HeightRequest = 3, Margin = new Thickness(0, 4, 0, 0) };

        var name = Ui.Head(v.ItemName, 32, Theme.Ink);
        name.Margin = new Thickness(12, 0, 12, 4);
        var form = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 8, Margin = new Thickness(14, 0, 14, 14) };
        form.Add(Ui.Type("El koyan:", Theme.FontLabel, Theme.TextMuted), 0);
        var rule = Ui.Rule();
        rule.VerticalOptions = LayoutOptions.End;
        form.Add(rule, 1);

        var bag = new Border
        {
            Content = Ui.Stack(0, strip, seal, emoji, name, form),
            BackgroundColor = Color.FromRgba(255, 255, 255, 0.55),
            Stroke = Theme.Stroke,
            StrokeThickness = 1.5,
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Rotation = -1.2,
            Shadow = Ui.PaperShadow(0.12f, 8, 0, 4),
        };

        var host = new Grid { Padding = new Thickness(0, 0, 0, v.EstimatedPrice > 0 ? 30 : 0) };
        host.Add(bag);
        if (v.EstimatedPrice > 0)
        {
            var tag = new Border
            {
                Content = Ui.Stack(0,
                    Ui.CaseLabel("Tahmini değer", Theme.TextMuted, TextAlignment.Center),
                    Ui.Head($"~{v.EstimatedPrice}", 30, Theme.Ink)),
                BackgroundColor = Theme.Paper,
                Stroke = Theme.Ink,
                StrokeThickness = 1.5,
                StrokeShape = new RoundRectangle { CornerRadius = 2 },
                Padding = new Thickness(14, 6, 14, 6),
                Rotation = 5,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.End,
                Margin = new Thickness(0, 0, 6, -30),
                Shadow = Ui.PaperShadow(0.18f, 4, 1, 2),
            };
            host.Add(tag);
        }
        return host;
    }

    protected override void Refresh(AcikArtirmaView v)
    {
        var bidder = P(v.CurrentBidderId);
        if (v.CurrentBid != _lastBid)
        {
            if (_lastBid >= 0) { _ = Anim.Pulse(_bid, 1.12); Sfx.Play(SfxKind.Count); }
            _lastBid = v.CurrentBid;
        }
        _bid.FormattedText = new FormattedString
        {
            Spans =
            {
                new Span { Text = v.CurrentBid.ToString(), FontFamily = Theme.FontHead, FontSize = 56 },
            },
        };
        _bidderDot.Color = bidder == null ? Theme.TextFaint : Theme.PlayerColor(bidder.ColorIndex);
        _bidder.Text = bidder == null ? "Henüz teklif yok" : bidder.Id == Me ? "En yüksek teklif sende" : bidder.Name;
        _bidder.TextColor = bidder == null ? Theme.TextMuted : bidder.Id == Me ? Theme.Blue : Theme.Ink;

        var mine = v.CurrentBidderId == Me;
        Ui.SetEnabled(_plus, !mine);
        _plus.Text = Ui.Upper(mine ? "Teklif sende" : $"Teklif +{v.BidStep}");

        _feed.Clear();
        var recent = v.Bids.Reverse().Take(5).ToList();
        if (recent.Count == 0)
            _feed.Add(Ui.Type("— kayıt yok —", Theme.FontCaption, Theme.TextFaint, false, TextAlignment.Center));
        for (int i = 0; i < recent.Count; i++)
        {
            var b = recent[i];
            var p = P(b.PlayerId);
            var top = i == 0;
            var ink = top ? Theme.Ink : Theme.TextMuted;
            var row = new Grid
            {
                ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
                ColumnSpacing = 12,
                Padding = new Thickness(0, 7),
            };
            row.Add(Ui.Type(b.At.ToLocalTime().ToString("HH:mm:ss"), Theme.FontLabel, Theme.TextFaint), 0);
            var who = Ui.Row(6, Ui.Dot(Theme.PlayerColor(p?.ColorIndex ?? 0), 9),
                Ui.Type(Ui.Upper(p?.Name ?? "?"), Theme.FontLabel + 1, ink, top));
            row.Add(who, 1);
            row.Add(Ui.Type($"{b.Amount}", Theme.FontCaption, ink, true, TextAlignment.End), 2);
            _feed.Add(row);
            if (i < recent.Count - 1) _feed.Add(Ui.Rule());
        }
    }
}

using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Case-file header shown on every game screen:
///   SORGU 3/7 · DOSYA 4-0427                 [ FİNAL ]
///   AÇIK ARTIRMA                                  27
///   ▸ TEKLİF TOPLANIYOR                         SN
///   ───────────────────────────── (draining ink line)
/// </summary>
public sealed class GameHeader : VerticalStackLayout
{
    readonly Label _file;
    readonly Label _title;
    readonly Border _finalBadge;
    readonly Label _phase;
    readonly Label _seconds;
    readonly Label _secondsUnit;
    readonly CountdownBar _bar;
    int _lastShownSecond = -1;

    /// <summary>Raised when the player taps "KURALLAR" (the screen shows the rules sheet).</summary>
    public event Action? RulesRequested;

    public GameHeader()
    {
        Spacing = 6;
        Padding = new Thickness(Theme.Pad, 14, Theme.Pad, 6);

        _file = Ui.CaseLabel("");
        _title = Ui.Head("", 38, Theme.Ink, TextAlignment.Start);
        _title.LineBreakMode = LineBreakMode.TailTruncation;
        _title.MaxLines = 1;
        _finalBadge = Ui.Pill("FİNAL", Theme.Signal, Theme.OnInk, 12);
        _finalBadge.IsVisible = false;
        _phase = Ui.Type("", Theme.FontLabel + 1, Theme.Ink, true);
        _phase.CharacterSpacing = 1.5;
        _seconds = new Label
        {
            FontSize = 44,
            FontFamily = Theme.FontHead,
            TextColor = Theme.Ink,
            HorizontalTextAlignment = TextAlignment.End,
            VerticalTextAlignment = TextAlignment.End,
            LineHeight = 0.9,
            MinimumWidthRequest = 56,
        };
        _secondsUnit = Ui.CaseLabel("sn", Theme.TextMuted, TextAlignment.End);

        _file.MaxLines = 1;
        _file.LineBreakMode = LineBreakMode.TailTruncation;
        // Rules tag: a typed tab on the file, big enough to hit with a thumb.
        var rulesLabel = Ui.Type("KURALLAR", Theme.FontLabel, Theme.Ink, true, TextAlignment.Center);
        rulesLabel.CharacterSpacing = 1.5;
        var rules = new Border
        {
            Content = rulesLabel,
            Stroke = Theme.Ink,
            StrokeThickness = 1.2,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 2 },
            Padding = new Thickness(8, 3),
            BackgroundColor = Theme.Paper,
            VerticalOptions = LayoutOptions.Center,
            MinimumHeightRequest = 26,
        };
        Ui.Tappable(rules, () => RulesRequested?.Invoke(), tapSound: false);
        var fileRow = new Grid
        {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 8,
        };
        fileRow.Add(_file, 0);
        fileRow.Add(_finalBadge, 1);
        fileRow.Add(rules, 2);

        var left = Ui.Stack(0, _title, _phase);
        var right = Ui.Stack(0, _seconds, _secondsUnit);
        right.VerticalOptions = LayoutOptions.End;
        var top = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
        };
        top.Add(left, 0);
        top.Add(right, 1);

        _bar = new CountdownBar();
        Add(fileRow);
        Add(top);
        Add(_bar);
    }

    public void Set(string title, string phase, SeriesInfoDto? series)
    {
        _title.Text = Ui.Upper(title);
        _phase.Text = "▸ " + Ui.Upper(phase);
        _file.Text = series == null
            ? "SORGU KAYDI"
            : $"SORGU {series.GameNumber}/{series.TotalGames}  ·  DOSYA {CaseNo.Of(series.GameNumber)}";
        _finalBadge.IsVisible = series?.IsFinal == true;
    }

    public void SetDeadline(DateTimeOffset? endsAt, DateTimeOffset now, double? total)
    {
        _bar.SetDeadline(endsAt, now, total);
        _seconds.IsVisible = _secondsUnit.IsVisible = endsAt != null;
        Tick(now);
    }

    public void Tick(DateTimeOffset now)
    {
        _bar.Tick(now);
        if (!_seconds.IsVisible) return;
        var s = (int)Math.Ceiling(_bar.Remaining);
        if (s == _lastShownSecond) return;
        _lastShownSecond = s;
        _seconds.Text = s.ToString();
        var warm = s <= 5 && s > 0;
        _seconds.TextColor = warm ? Theme.Signal : Theme.Ink;
        if (warm)
        {
            Sfx.Play(SfxKind.Tick);
            _ = Anim.Pulse(_seconds, 1.2);
        }
    }
}

/// <summary>Stable fake case numbers so every "sorgu" in a series reads like a real file ("4-0427").</summary>
public static class CaseNo
{
    /// <summary>Set once per series (e.g. from the room code) so numbers stay stable across screens.</summary>
    public static string Seed { get; set; } = "TRUST";

    static int Hash()
    {
        var h = 17;
        foreach (var c in Seed) h = unchecked(h * 31 + c);
        return Math.Abs(h % 100000);
    }

    public static string Of(int gameNumber) => $"{gameNumber}-{Hash() % 900 + 100:000}{gameNumber}";

    /// <summary>The case ("dava") number for the whole series, e.g. "1987/KRAL".</summary>
    public static string Case => $"{1950 + Hash() % 40}/{Seed}";
}

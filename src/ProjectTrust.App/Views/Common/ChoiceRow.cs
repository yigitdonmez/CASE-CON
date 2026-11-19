using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;

namespace ProjectTrust.App.Views.Common;

public sealed record ChoiceOption(string Key, string Label, string? Emoji, Color Color);

/// <summary>
/// Big secret-choice stamps (Paylaş/Çal, Katıl/Sabote, İNANDIM/SAÇMALIYOR, A/B/C ...).
/// Each option is a rubber stamp outlined in its ink, set at a slight angle; the picked one is
/// slammed down (filled with its ink), the rest fade back.
/// </summary>
public sealed class ChoiceRow : Grid
{
    readonly Dictionary<string, (Border Cell, ChoiceOption Opt, Label Label)> _cells = new();
    readonly Action<string> _onPick;
    bool _enabled = true;
    string? _selected;

    public ChoiceRow(IReadOnlyList<ChoiceOption> options, Action<string> onPick, bool vertical = false,
        double height = Theme.BigButtonHeight + 30, double fontSize = 24)
    {
        _onPick = onPick;
        ColumnSpacing = 14;
        RowSpacing = 14;
        Padding = new Thickness(4, 6);
        for (int i = 0; i < options.Count; i++)
        {
            if (vertical) RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            else ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var o = options[i];
            var label = Ui.Head(o.Label, fontSize + 4, o.Color);
            label.CharacterSpacing = 1.5;
            label.LineBreakMode = LineBreakMode.WordWrap;
            var stack = new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center };
            if (o.Emoji != null) stack.Add(Ui.Emoji(o.Emoji, fontSize + 8));
            stack.Add(label);
            // Inner hairline: the double rule of a rubber stamp's frame.
            var inner = new Border
            {
                Content = stack,
                StrokeThickness = 1,
                Stroke = o.Color,
                BackgroundColor = Colors.Transparent,
                StrokeShape = new RoundRectangle { CornerRadius = 2 },
                Padding = 6,
            };
            var cell = new Border
            {
                Content = inner,
                HeightRequest = height,
                Padding = 4,
                StrokeThickness = 3,
                Stroke = o.Color,
                BackgroundColor = Theme.Paper,
                StrokeShape = new RoundRectangle { CornerRadius = 4 },
                Rotation = (i % 2 == 0 ? -1.6 : 1.3) * (vertical ? 0.5 : 1),
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) =>
            {
                if (!_enabled || !cell.IsEnabled) return;
                Sfx.Play(SfxKind.Stamp);
                Anim.Tick();
                _ = Anim.Thump(cell);
                Select(o.Key);
                _onPick(o.Key);
            };
            cell.GestureRecognizers.Add(tap);
            _cells[o.Key] = (cell, o, label);
            if (vertical) this.Add(cell, 0, i);
            else this.Add(cell, i, 0);
        }
    }

    public void Select(string? key)
    {
        _selected = key;
        foreach (var (k, (cell, opt, label)) in _cells)
        {
            var sel = k == key;
            cell.BackgroundColor = sel ? opt.Color : Theme.Paper;
            if (cell.Content is Border inner) inner.Stroke = sel ? Theme.OnInk : opt.Color;
            label.TextColor = sel ? Theme.OnInk : opt.Color;
            cell.Opacity = !_enabled && !sel ? 0.3 : (key != null && !sel ? 0.4 : 1);
        }
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Select(_selected);
    }

    // Shared option sets. Blue = calm/trust, red = betrayal/accusation.
    public static ChoiceOption[] PaylasCal =>
    [
        new("Paylas", "Paylaş", null, Theme.Blue),
        new("Cal", "Çal", null, Theme.Signal),
    ];

    public static ChoiceOption[] Believe =>
    [
        new("true", "İNANDIM", null, Theme.Blue),
        new("false", "SAÇMALIYOR", null, Theme.Signal),
    ];
}

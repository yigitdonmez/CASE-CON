using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Two-column grid of suspect tiles (a small mugshot + typed name), hand-placed with tiny tilts.
/// The picked suspect's tile is inked in (black paper, light type); the rest fade back.
/// </summary>
public sealed class PlayerPicker : Grid
{
    sealed record Cell(Border Tile, Label Name, Label? Sub, Label Mark);

    readonly Action<PlayerDto> _onPick;
    readonly Dictionary<string, Cell> _cells = new();
    string _signature = "";
    string? _selected;
    bool _enabled = true;

    public PlayerPicker(Action<PlayerDto> onPick)
    {
        _onPick = onPick;
        ColumnSpacing = 12;
        RowSpacing = 12;
        ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)];
    }

    /// <summary>Optional extra text under each name, e.g. a bank amount.</summary>
    public Func<PlayerDto, string?>? Subtitle { get; set; }

    public void SetPlayers(IEnumerable<PlayerDto> players, string? selectedId, bool enabled = true)
    {
        var list = players.ToList();
        var sig = string.Join("|", list.Select(p => p.Id + p.Name + p.IsConnected + (Subtitle?.Invoke(p) ?? "")));
        if (sig != _signature)
        {
            _signature = sig;
            Children.Clear();
            RowDefinitions.Clear();
            _cells.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                if (i % 2 == 0) RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var cell = BuildCell(list[i], i);
                _cells[list[i].Id] = cell;
                this.Add(cell.Tile, i % 2, i / 2);
            }
            _selected = null;
        }
        _enabled = enabled;
        Select(selectedId);
    }

    public void Select(string? id)
    {
        _selected = id;
        foreach (var (pid, c) in _cells)
        {
            var sel = pid == id;
            c.Tile.BackgroundColor = sel ? Theme.Ink : Theme.Paper;
            c.Tile.Stroke = sel ? Theme.Ink : Theme.Stroke;
            c.Name.TextColor = sel ? Theme.OnInk : Theme.Ink;
            if (c.Sub != null) c.Sub.TextColor = sel ? Theme.Stroke : Theme.TextMuted;
            c.Mark.IsVisible = sel;
            c.Tile.Opacity = !_enabled && !sel ? 0.4 : (id != null && !sel ? 0.62 : 1);
        }
    }

    Cell BuildCell(PlayerDto p, int index)
    {
        // Mini mugshot: the suspect's ink as the photo, initial in poster type.
        var initial = Ui.Head(p.Name.Length > 0 ? p.Name[..1] : "?", 26, Theme.OnInk);
        initial.VerticalTextAlignment = TextAlignment.Center;
        var photo = new Border
        {
            Content = initial,
            BackgroundColor = Theme.PlayerColor(p.ColorIndex),
            StrokeThickness = 3,
            Stroke = Theme.Paper,
            StrokeShape = new Rectangle(),
            WidthRequest = 44,
            HeightRequest = 50,
            VerticalOptions = LayoutOptions.Center,
        };

        var name = Ui.Text(p.Name, Theme.FontBody + 2, Theme.Ink, true);
        name.LineBreakMode = LineBreakMode.TailTruncation;
        name.MaxLines = 1;
        var mark = Ui.CaseLabel("▸ seçildi", Theme.Stroke);
        mark.IsVisible = false;
        var text = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        text.Add(name);
        Label? sub = null;
        var subText = Subtitle?.Invoke(p);
        if (subText != null)
        {
            sub = Ui.Type(subText, Theme.FontLabel, Theme.TextMuted, true);
            text.Add(sub);
        }
        text.Add(mark);

        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 10 };
        g.Add(photo, 0);
        g.Add(text, 1);

        var tile = new Border
        {
            Content = g,
            Padding = new Thickness(6, 6, 10, 6),
            MinimumHeightRequest = 64,
            BackgroundColor = Theme.Paper,
            StrokeThickness = 1.5,
            Stroke = Theme.Stroke,
            StrokeShape = new RoundRectangle { CornerRadius = Theme.RadiusSmall },
            Rotation = Ui.Tilt(index) * 0.35,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.10f, Radius = 4, Offset = new Point(1, 2) },
        };
        if (!p.IsConnected) photo.Opacity = 0.5;
        Ui.Tappable(tile, () =>
        {
            if (!_enabled) return;
            Anim.Tick();
            Select(p.Id);
            _onPick(p);
        });
        return new Cell(tile, name, sub, mark);
    }
}

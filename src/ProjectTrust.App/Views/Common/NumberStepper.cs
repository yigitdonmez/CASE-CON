using ProjectTrust.App.Effects;
using ProjectTrust.App.Styles;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Big "− value +" stepper: poster-type number written on a ruled line between two square
/// ink-outlined keys, with optional typed quick chips (0, ½, Hepsi).
/// </summary>
public sealed class NumberStepper : VerticalStackLayout
{
    readonly Label _value;
    readonly Button _minus, _plus;
    readonly HorizontalStackLayout _chips;
    int _min, _max, _v;
    bool _enabled = true;

    public event Action<int>? ValueChanged;

    public NumberStepper(int min, int max, int value, double valueSize = Theme.FontDisplay, string? suffix = null)
    {
        Spacing = 10;
        Suffix = suffix;
        _min = min; _max = max; _v = Math.Clamp(value, min, max);
        _value = new Label
        {
            FontSize = valueSize,
            FontFamily = Theme.FontHead,
            TextColor = Theme.Ink,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.End,
        };
        _minus = Key("−", () => Set(_v - 1, true));
        _plus = Key("+", () => Set(_v + 1, true));
        var line = Ui.Rule(Theme.Ink, 1.5);
        line.VerticalOptions = LayoutOptions.End;
        line.Margin = new Thickness(6, 0, 6, 2);
        var center = new Grid();
        center.Add(_value);
        center.Add(line);
        var row = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 8,
        };
        row.Add(_minus, 0);
        row.Add(center, 1);
        row.Add(_plus, 2);
        Add(row);
        _chips = new HorizontalStackLayout { Spacing = 10, HorizontalOptions = LayoutOptions.Center, IsVisible = false };
        Add(_chips);
        Refresh();
    }

    static Button Key(string text, Action onTap)
    {
        var b = Ui.Button(text, onTap, Theme.Paper, Theme.Ink, 60, 32);
        b.WidthRequest = 60;
        b.BorderWidth = 2;
        b.Padding = 0;
        b.VerticalOptions = LayoutOptions.Center;
        return b;
    }

    public string? Suffix { get; set; }
    public int Value => _v;

    public void ShowQuickChips()
    {
        _chips.Clear();
        _chips.IsVisible = true;
        _chips.Add(Chip("0", () => _min));
        _chips.Add(Chip("½", () => _max / 2));
        _chips.Add(Chip("Hepsi", () => _max));
    }

    Button Chip(string text, Func<int> value)
    {
        var b = Ui.Ghost(text, () => Set(value(), true), 42, Theme.FontCaption + 1);
        b.TextColor = Theme.Ink;
        b.BorderColor = Theme.Ink;
        b.BorderWidth = 1;
        b.CornerRadius = (int)Theme.RadiusSmall;
        b.MinimumWidthRequest = 76;
        return b;
    }

    public void SetRange(int min, int max)
    {
        _min = min; _max = Math.Max(min, max);
        _v = Math.Clamp(_v, _min, _max);
        Refresh();
    }

    public void SetValue(int v) { _v = Math.Clamp(v, _min, _max); Refresh(); }

    public void SetEnabled(bool enabled) { _enabled = enabled; Refresh(); }

    void Set(int v, bool user)
    {
        if (!_enabled) return;
        v = Math.Clamp(v, _min, _max);
        if (v == _v) return;
        _v = v;
        Refresh();
        if (user) { Anim.Tick(); _ = Anim.Pulse(_value, 1.12); ValueChanged?.Invoke(_v); }
    }

    void Refresh()
    {
        _value.Text = _v + (Suffix ?? "");
        Ui.SetEnabled(_minus, _enabled && _v > _min);
        Ui.SetEnabled(_plus, _enabled && _v < _max);
        foreach (var c in _chips.Children.OfType<Button>()) Ui.SetEnabled(c, _enabled);
    }
}

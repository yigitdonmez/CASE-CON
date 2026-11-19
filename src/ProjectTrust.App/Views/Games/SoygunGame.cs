using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Sorgu: the heist plan. A faded blueprint of the vault floor lies on the table.</summary>
public sealed class SoygunGame(GameClient client) : GameViewBase<SoygunView>(client)
{
    DeskStampChoice? _choice;
    Label? _progress;

    static readonly Color Line = Theme.Blue;
    static readonly Color Grid1 = Color.FromRgba(47, 74, 109, 0.10);

    protected override string PhaseLabel(SoygunView v) => v.Phase switch
    {
        SoygunPhases.Talk => "Plan",
        SoygunPhases.Choose => "Gizli seçim",
        SoygunPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    static View Rules() => Desk.Notes("Planın şartları",
        "Herkes katılırsa: herkes +1",
        "Tek kişi sabote ederse: o +3, diğerleri 0",
        "2+ kişi sabote ederse: yalnızca sabote edenler −1");

    /// <summary>Blueprint sheet: grid paper, rooms outlined in faded blue, the vault marked with an X.</summary>
    static Grid Blueprint(double height = 176, View? overlay = null)
    {
        var g = new Grid { HeightRequest = height, BackgroundColor = Color.FromArgb("#F4F2EC") };
        for (var y = 16.0; y < height; y += 16)
            g.Add(new BoxView { Color = Grid1, HeightRequest = 1, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, y, 0, 0) });
        for (var x = 16.0; x < 440; x += 16)
            g.Add(new BoxView { Color = Grid1, WidthRequest = 1, HorizontalOptions = LayoutOptions.Start, Margin = new Thickness(x, 0, 0, 0) });

        var sy = height / 176.0; // squeeze the plan vertically on shorter sheets
        View Room(double l, double t, double w, double h, string? name, double stroke = 2)
        {
            t = 22 + (t - 22) * sy;
            h *= sy;
            var b = new Border
            {
                Stroke = Line,
                StrokeThickness = stroke,
                BackgroundColor = Colors.Transparent,
                StrokeShape = new Rectangle(),
                WidthRequest = w,
                HeightRequest = h,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(l, t, 0, 0),
                Opacity = 0.75,
            };
            if (name != null)
            {
                var lab = Ui.Type(Ui.Upper(name), 11, Line, true, TextAlignment.Center);
                lab.VerticalTextAlignment = TextAlignment.Center;
                b.Content = lab;
            }
            return b;
        }

        // Floor plan (fixed coordinates; fits the narrowest phone width).
        g.Add(Room(14, 22, 330, 134, null, 3));                 // outer wall
        g.Add(Room(14, 22, 110, 62, "Giriş"));
        g.Add(Room(14, 84, 110, 72, "Güvenlik"));
        g.Add(Room(124, 22, 120, 134, "Koridor"));
        g.Add(Room(244, 22, 100, 134, null, 3));                // vault room
        var vault = Ui.Head("Kasa", 22, Line);
        vault.HorizontalOptions = LayoutOptions.Start;
        vault.VerticalOptions = LayoutOptions.Start;
        vault.Margin = new Thickness(272, 22 + 90 * sy, 0, 0);
        g.Add(vault);
        foreach (var rot in new[] { 45.0, -45.0 })   // the target: an inked X
            g.Add(new BoxView
            {
                Color = Theme.Ink,
                WidthRequest = 44,
                HeightRequest = 4,
                Rotation = rot,
                Opacity = 0.8,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(272, 22 + 48 * sy, 0, 0),
            });
        // the route: a dashed line from the door to the vault
        for (var i = 0; i < 8; i++)
            g.Add(new BoxView
            {
                Color = Line,
                WidthRequest = 12,
                HeightRequest = 2,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(100 + i * 20, 22 + 40 * sy, 0, 0),
            });
        var lbl = Ui.CaseLabel("Plan · Kat 0 · Mavi kopya", Line);
        lbl.Margin = new Thickness(14, 4, 0, 0);
        lbl.VerticalOptions = LayoutOptions.Start;
        g.Add(lbl);
        if (overlay != null) g.Add(overlay);
        return g;
    }

    static Border Sheet(View content) => new()
    {
        Content = content,
        Padding = 0,
        Stroke = Theme.Stroke,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 2 },
        Rotation = -1.2,
        Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.14f, Radius = 8, Offset = new Point(1, 4) },
    };

    protected override View BuildBody(SoygunView v)
    {
        _choice = null;
        _progress = Desk.Counter();
        switch (v.Phase)
        {
            case SoygunPhases.Talk:
            {
                var plan = Sheet(Blueprint());
                _ = Anim.SlideIn(plan);
                return Page(Ui.Head("Soygunu planlayın", 46, Theme.Ink, TextAlignment.Start), plan,
                    Ui.Narrator("Plan masada. Kasaya kadar hepiniz beraber… kâğıt üstünde."),
                    Ui.Text("Kime güveniyorsun? Kim sabote edecek?", Theme.FontBody, Theme.TextMuted), Rules());
            }
            case SoygunPhases.Choose:
                _choice = new DeskStampChoice(
                [
                    new(Choices.Katil, "Katıl", Theme.Blue, "plana sadık"),
                    new(Choices.Sabote, "Sabote Et", Theme.Signal, "planı sat"),
                ], k => _ = Client.Act(Actions.Choose, choice: k), height: 104, fontSize: 32);
                return Page(Ui.Head("Gizlice seç", 46, Theme.Ink, TextAlignment.Start), Sheet(Blueprint(132)),
                    _choice, _progress, Rules());
            default:
            {
                var choices = v.RevealedChoices ?? new Dictionary<string, string>();
                var sabCount = choices.Values.Count(c => c == Choices.Sabote);
                var saboteur = sabCount == 1 ? P(choices.First(kv => kv.Value == Choices.Sabote).Key) : null;
                var (word, ink, sub) = sabCount switch
                {
                    0 => ("Başarılı", Theme.Success, "Soygun başarılı! Herkes +1"),
                    1 => ("İhanet", Theme.Signal, $"Bir hain var! {saboteur?.Name ?? "O"} +3 aldı"),
                    _ => ("Patladı", Theme.Signal, "Soygun patladı! Sabote edenler −1"),
                };
                var stamp = Desk.Stamp(word, ink, 44, -9, 1);
                stamp.BackgroundColor = Color.FromRgba(244, 242, 236, 0.85);
                var plan = Sheet(Blueprint(150, stamp));
                Sfx.Play(SfxKind.Paper);
                var mine = choices.GetValueOrDefault(Me);
                if (mine != null) Sfx.Play(Delta(mine, sabCount) > 0 ? SfxKind.Good : SfxKind.Bad);

                var rows = new List<View>();
                foreach (var p in Players)
                {
                    choices.TryGetValue(p.Id, out var c);
                    var sab = c == Choices.Sabote;
                    var tag = c == null ? Desk.Tag("—", Theme.TextMuted) : sab ? Desk.Tag("Sabote", Theme.Signal, true) : Desk.Tag("Katıldı", Theme.Blue);
                    rows.Add(Desk.LedgerRow(p, p.Id == Me ? "sen" : null, tag, c == null ? null : Desk.Delta(Delta(c, sabCount), 26)));
                }
                var head = Ui.Head(sub, 28, sabCount == 0 ? Theme.Success : Theme.Signal, TextAlignment.Start);
                return Page(plan, head, Desk.Ledger("Ekip dökümü", rows));
            }
        }
    }

    /// <summary>Points per the plan's terms (display only).</summary>
    static int Delta(string choice, int sabCount) => sabCount switch
    {
        0 => 1,
        1 => choice == Choices.Sabote ? 3 : 0,
        _ => choice == Choices.Sabote ? -1 : 0,
    };

    protected override void Refresh(SoygunView v)
    {
        _choice?.Select(v.YourChoice);
        if (_progress != null) _progress.Text = Ui.Upper($"{v.ChosenCount}/{Players.Count} seçti");
    }
}

using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// El Bombası — prop: a grenade on the evidence table with a red wire. Red is allowed here: it is danger.
/// Arrival = hard shake that settles into a wobble; explosion = red flash.
/// </summary>
public sealed class ElBombasiGame(GameClient client) : GameViewBase<ElBombasiView>(client)
{
    Label? _bomb;
    Button? _send;
    Border? _pickPanel;
    PlayerPicker? _picker;

    protected override string PhaseLabel(ElBombasiView v) =>
        v.Phase == ElBombasiPhases.Exploded ? "Patladı" : "Bomba dolaşıyor";

    protected override string BodyKey(ElBombasiView v) => $"{v.Phase}:{v.YouHaveBomb}:{v.ReceivedAt?.ToUnixTimeMilliseconds()}";

    protected override View BuildBody(ElBombasiView v)
    {
        if (_bomb != null) Anim.StopShake(_bomb);
        _bomb = null; _send = null; _pickPanel = null; _picker = null;

        if (v.Phase == ElBombasiPhases.Exploded) return BuildExploded(v);
        if (!v.YouHaveBomb) return BuildCalm();

        _bomb = Ui.Emoji("💣", 140);
        _bomb.Margin = new Thickness(0, 18, 0, 0);
        var fresh = v.ReceivedAt == null || (Now - v.ReceivedAt.Value).TotalSeconds < 3;
        Anim.StartBombShake(_bomb, fresh);
        // No sound when the bomb arrives: everyone at the table would hear whose phone it is. Vibration only.
        if (fresh) Anim.Buzz(250);

        var table = new Grid();
        table.Add(Wire());
        table.Add(_bomb);

        var title = Ui.Head("Bomba sende!", 54, Theme.Signal);
        var secret = Ui.Folder(Ui.Stack(6,
            Ui.CaseLabel("Delil No. 6 · pimi çekik", Theme.Ink, TextAlignment.Center),
            table,
            title,
            Ui.Type("Belli etme. Sakin görün, ya da hemen başkasına at.", Theme.FontCaption, Theme.Ink, false, TextAlignment.Center)));

        _send = Ui.Button("Gönder", OpenPicker, Theme.Signal, Theme.OnInk, 72, 24);
        _picker = new PlayerPicker(p =>
        {
            Anim.Tick();
            Sfx.Play(SfxKind.Paper);
            _ = Client.Act(Actions.Send, target: p.Id);
            if (_bomb != null) _ = _bomb.TranslateToAsync(400, -60, 220, Easing.CubicIn);
            if (_pickPanel != null) _pickPanel.IsVisible = false;
        });
        _pickPanel = Ui.Card(Ui.Stack(12,
            Ui.CaseLabel("Teslim tutanağı", Theme.Ink),
            Ui.Head("Kime atıyorsun?", 32, Theme.Ink, TextAlignment.Start),
            Ui.Rule(Theme.Ink),
            _picker));
        _pickPanel.IsVisible = false;
        OnTick(Now);
        return Page(secret, _send, _pickPanel);
    }

    /// <summary>A loose red wire curling across the table behind the bomb.</summary>
    static View Wire() => new Microsoft.Maui.Controls.Shapes.Path
    {
        Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(
            "M0,120 C40,60 90,170 150,120 S250,40 300,110")!,
        Stroke = Theme.Signal,
        StrokeThickness = 4,
        StrokeLineCap = PenLineCap.Round,
        Aspect = Stretch.Fill,
        HeightRequest = 120,
        VerticalOptions = LayoutOptions.End,
        Margin = new Thickness(0, 0, 0, 6),
        InputTransparent = true,
    };

    void OpenPicker()
    {
        if (_pickPanel == null || _picker == null) return;
        Anim.Tick();
        _picker.SetPlayers(Others, null);
        _pickPanel.IsVisible = true;
        _ = Anim.SlideIn(_pickPanel);
    }

    View BuildCalm()
    {
        var head = Ui.Head("Sende bomba yok…", 52, Theme.Ink, TextAlignment.Start);
        head.Margin = new Thickness(0, 8, 0, 0);
        Anim.StartBreathing(head, 0.015, 2600);
        var maybe = Ui.Type("…ya da var mı?", Theme.FontBody, Theme.TextMuted);

        // empty spot on the evidence table: dashed outline where the bomb would be
        var empty = new Border
        {
            Content = Ui.Stack(4,
                Ui.CaseLabel("Delil masası", Theme.TextMuted, TextAlignment.Center),
                Ui.Head("Boş", 40, Theme.TextFaint)),
            Stroke = Theme.TextFaint,
            StrokeThickness = 1.5,
            StrokeDashArray = [5, 4],
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
            Padding = new Thickness(18, 28),
            Rotation = -1,
        };

        return Page(
            Ui.Narrator("Biri bir şey saklıyor. Yüzlere bakın, ellere değil."),
            Ui.Stack(0, head, maybe),
            empty,
            Ui.Text("Bombanın kimde olduğunu sadece tutan bilir. Gergin görün, blöf yap, kimin rahatladığını izle.",
                Theme.FontBody, Theme.TextMuted));
    }

    View BuildExploded(ElBombasiView v)
    {
        var victim = P(v.VictimId);
        var me = v.VictimId == Me;
        var boom = Ui.Emoji("💥", me ? 170 : 110);
        Sfx.Play(SfxKind.Boom);
        if (me)
        {
            FlashLayer.Color = Theme.Flash;
            _ = Anim.Flash(FlashLayer, 0.95, 600);
            Anim.Buzz(500);
            boom.Scale = 0.2;
            _ = BurstAsync(boom);
            var penalty = Ui.StampMark("−2 puan", Theme.Signal, 40, -7);
            _ = StampLater(penalty, 650);
            return Page(boom,
                Ui.Head("Bomba sende patladı!", 56, Theme.Signal),
                penalty,
                SenderLine(v));
        }
        _ = Anim.Pop(boom, 0.6);
        var photo = Ui.Polaroid(victim, 120, -2, "elinde patlayan");
        var mark = Ui.StampMark("Patladı", Theme.Signal, 30, -14);
        var board = new Grid { HorizontalOptions = LayoutOptions.Center };
        board.Add(photo);
        board.Add(mark);
        _ = StampLater(mark, 450);
        return Page(boom,
            Ui.Head("Bomba patladı", 52, Theme.Ink),
            board,
            v.LastSenderId == Me
                ? Ui.Head("Son sen gönderdin · +1", 30, Theme.Success)
                : Ui.Type("Bu sefer sen değildin.", Theme.FontCaption, Theme.TextMuted, false, TextAlignment.Center),
            SenderLine(v));
    }

    /// <summary>"Son gönderen: X +1" (empty when the bomb never moved, or when it's you: you got the big line).</summary>
    View SenderLine(ElBombasiView v)
    {
        if (v.LastSenderId is not { } id || id == Me) return new ContentView();
        return Ui.Type($"Bombayı son gönderen {NameOf(id)} · +1", Theme.FontCaption, Theme.Ink, true, TextAlignment.Center);
    }

    static async Task StampLater(VisualElement v, int ms)
    {
        v.Opacity = 0;
        await Task.Delay(ms);
        await Anim.StampIn(v);
    }

    static async Task BurstAsync(VisualElement v)
    {
        await v.ScaleToAsync(1.45, 220, Easing.CubicOut);
        await v.ScaleToAsync(1, 380, Anim.Overshoot);
        await Anim.ShakeOnce(v, 16, 8);
    }

    protected override void OnTick(DateTimeOffset now)
    {
        if (_send == null) return;
        var can = Cur.CanSendAt;
        var wait = can == null ? 0 : (can.Value - now).TotalSeconds;
        var ok = wait <= 0;
        Ui.SetEnabled(_send, ok);
        _send.Text = Ui.Upper(ok ? "Gönder" : $"Gönderebilmene {Math.Ceiling(wait)} sn");
    }

    public override void OnGameEvent(GameEventDto e)
    {
        if (e.Kind == EventKinds.BombReceived && _bomb != null)
            Anim.StartBombShake(_bomb, true);
    }
}

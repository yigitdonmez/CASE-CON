using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>
/// Final: the revolver on the table, 10 chambers, one bullet, the cylinder never re-spun.
/// Single persistent layout (the cylinder keeps its rotation between rounds); sections toggle by phase.
/// </summary>
public sealed class SonTetikGame(GameClient client) : GameViewBase<SonTetikView>(client)
{
    const int Chambers = 10;
    const double CylSize = 220, ChamberSize = 36, ChamberRadius = 72;

    Grid _cylinder = null!;
    readonly List<Ellipse> _chambers = new();
    Label _round = null!, _chance = null!, _chancePct = null!, _status = null!, _bank = null!, _triggerText = null!;
    Border _statusCard = null!;
    DeskStampChoice _choice = null!;
    VerticalStackLayout _players = null!;
    VerticalStackLayout _root = null!;
    int _fired = -1;
    int _effectRound = -1;
    bool _endedSounded;
    string _playersSig = "";

    static readonly Color Steel = Color.FromArgb("#4A4842");
    static readonly Color SteelEdge = Color.FromArgb("#2A2925");
    static readonly Color Brass = Color.FromArgb("#141413"); // loaded chambers: dark holes

    protected override string PhaseLabel(SonTetikView v) => v.Phase switch
    {
        SonTetikPhases.Decide => "Devam mı, dur mu?",
        SonTetikPhases.Trigger => "Tetik",
        SonTetikPhases.Ended => "Bitti",
        _ => v.Phase,
    };

    protected override string BodyKey(SonTetikView v) => "main";

    protected override View BuildBody(SonTetikView v)
    {
        // --- round + odds ---
        _round = Ui.Head("", 46, Theme.Ink, TextAlignment.Start);
        _chance = Ui.Head("", 46, Theme.Signal, TextAlignment.End);
        _chancePct = Ui.CaseLabel("", Theme.Signal, TextAlignment.End);
        var top = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
        _round.Margin = _chance.Margin = new Thickness(0, 8, 0, 0);
        top.Add(Ui.Stack(0, Ui.CaseLabel("Tur"), _round), 0);
        var odds = Ui.Stack(0, Ui.CaseLabel("Patlama ihtimali", Theme.Signal, TextAlignment.End), _chance, _chancePct);
        top.Add(odds, 1);

        // --- cylinder ---
        _cylinder = new Grid { WidthRequest = CylSize, HeightRequest = CylSize, HorizontalOptions = LayoutOptions.Center };
        _cylinder.Add(new Ellipse
        {
            Fill = new SolidColorBrush(Steel), Stroke = new SolidColorBrush(SteelEdge), StrokeThickness = 4,
        });
        // flutes between the chambers
        for (int i = 0; i < Chambers; i++)
        {
            var a = ((i + 0.5) * 360.0 / Chambers - 90) * Math.PI / 180;
            _cylinder.Add(new Ellipse
            {
                WidthRequest = 12, HeightRequest = 12,
                Fill = new SolidColorBrush(SteelEdge),
                HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
                TranslationX = (CylSize / 2 - 4) * Math.Cos(a),
                TranslationY = (CylSize / 2 - 4) * Math.Sin(a),
            });
        }
        _chambers.Clear();
        for (int i = 0; i < Chambers; i++)
        {
            var a = (i * 360.0 / Chambers - 90) * Math.PI / 180;
            var c = new Ellipse
            {
                WidthRequest = ChamberSize,
                HeightRequest = ChamberSize,
                Fill = new SolidColorBrush(Brass),
                Stroke = new SolidColorBrush(Color.FromArgb("#8A857B")),
                StrokeThickness = 3,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                TranslationX = ChamberRadius * Math.Cos(a),
                TranslationY = ChamberRadius * Math.Sin(a),
            };
            _chambers.Add(c);
            _cylinder.Add(c);
        }
        _cylinder.Add(new Ellipse
        {
            WidthRequest = 44, HeightRequest = 44, Fill = new SolidColorBrush(SteelEdge),
            Stroke = new SolidColorBrush(Color.FromArgb("#8A857B")), StrokeThickness = 2,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
        });
        // firing position: red = danger
        var marker = new Polygon
        {
            Points = [new(0, 0), new(18, 0), new(9, 12)],
            Fill = new SolidColorBrush(Theme.Signal),
            HorizontalOptions = LayoutOptions.Center,
        };
        var cylWrap = Ui.Stack(4, marker, _cylinder);
        cylWrap.Margin = new Thickness(0, 4, 0, 0);

        _triggerText = Ui.Head("", 56, Theme.Ink);
        _triggerText.IsVisible = false;

        _status = Ui.Head("", 32, Theme.Ink, TextAlignment.Start);
        _status.Margin = new Thickness(0, 6, 0, 0);
        _bank = Ui.Type("", Theme.FontCaption + 1, Theme.TextMuted);
        _statusCard = Ui.Card(Ui.Stack(4, Ui.CaseLabel("Senin durumun"), _status, _bank), padding: 16);
        _statusCard.Rotation = -0.8;

        _choice = new DeskStampChoice(
        [
            new(Choices.Devam, "Devam", Theme.Signal, "bir tur daha"),
            new(Choices.Dur, "Dur", Theme.Blue, "puanı sakla"),
        ], k => _ = Client.Act(Actions.Choose, choice: k), height: 88, fontSize: 36);

        _players = Ui.Stack(0);
        _playersSig = "";
        var playersSheet = Ui.Card(Ui.Stack(4, Ui.CaseLabel("Masadakiler"), _players), padding: 16);

        _root = Ui.Body(top,
            Ui.Narrator("On hazne, tek mermi. Silindir bir daha dönmeyecek."),
            cylWrap, _triggerText, _statusCard,
            Ui.Type("Devam eden her tur +1 biriktirir. Duran puanını güvenceye alır. Patlarsa devam edenler her şeyi kaybeder.",
                Theme.FontCaption, Theme.TextMuted),
            playersSheet);
        // DEVAM / DUR is pinned at the bottom: with a 15 s timer it must never be below the fold.
        return WithAction(Ui.Scroll(_root), _choice);
    }

    protected override void Refresh(SonTetikView v)
    {
        _round.Text = $"{v.Round}/10";
        var left = Math.Max(1, v.ChambersLeft);
        _chance.Text = $"1/{left}";
        _chancePct.Text = $"%{Math.Round(100.0 / left)}";

        // cylinder rotation: one chamber per round
        var fired = Math.Clamp(Chambers - v.ChambersLeft, 0, Chambers);
        if (fired != _fired)
        {
            var angle = -fired * 360.0 / Chambers;
            if (_fired < 0) _cylinder.Rotation = angle;
            else _ = _cylinder.RotateToAsync(angle, 550, Anim.InOut);
            for (int i = 0; i < Chambers; i++)
                _chambers[i].Fill = new SolidColorBrush(i < fired ? Theme.Bg : Brass);
            _fired = fired;
        }

        var myStatus = v.Statuses.GetValueOrDefault(Me, SonTetikStatus.Active);
        var myBank = v.Banks.GetValueOrDefault(Me);
        switch (myStatus)
        {
            case SonTetikStatus.Stopped:
                _status.Text = "DURDUN · GÜVENDESİN";
                _status.TextColor = Theme.Blue;
                _bank.Text = $"Güvencedeki puanın: {myBank}";
                break;
            case SonTetikStatus.Dead:
                _status.Text = "PATLADIN";
                _status.TextColor = Theme.Signal;
                _bank.Text = "Biriktirdiklerin gitti.";
                break;
            default:
                _status.Text = $"BİRİKEN: {myBank} PUAN";
                _status.TextColor = Theme.Ink;
                _bank.Text = "Hâlâ masadasın";
                break;
        }

        var deciding = v.Phase == SonTetikPhases.Decide && myStatus == SonTetikStatus.Active;
        _choice.IsVisible = deciding;
        _choice.SetEnabled(deciding);
        _choice.Select(v.YourChoice);

        _triggerText.IsVisible = v.Phase != SonTetikPhases.Decide;
        if (v.Phase == SonTetikPhases.Trigger && Prev?.Phase != SonTetikPhases.Trigger)
        {
            _triggerText.Text = "TETİK ÇEKİLİYOR…";
            _triggerText.FontSize = 34;
            _triggerText.TextColor = Theme.TextMuted;
            _ = Anim.ShakeOnce(_cylinder, 3, 6);
        }
        if (v.Phase == SonTetikPhases.Ended && v.LastTriggerBanged != true && Prev?.Phase != SonTetikPhases.Ended)
        {
            _triggerText.Text = "HERKES DURDU";
            _triggerText.FontSize = 40;
            _triggerText.TextColor = Theme.Blue;
        }
        if (v.Phase == SonTetikPhases.Ended && v.LastTriggerBanged != true && !_endedSounded)
        {
            _endedSounded = true;
            Sfx.Play(SfxKind.Gavel);
        }
        if (v.Phase is SonTetikPhases.Trigger or SonTetikPhases.Ended && v.LastTriggerBanged is bool banged && _effectRound != v.Round)
            _ = TriggerEffect(v.Round, banged);

        RenderPlayers(v);
    }

    async Task TriggerEffect(int round, bool bang)
    {
        if (_effectRound == round) return;
        _effectRound = round;
        await Task.Delay(900); // a beat of suspense
        _triggerText.FontSize = 72;
        if (bang)
        {
            _triggerText.Text = "BAM!";
            _triggerText.TextColor = Theme.Signal;
            Sfx.Play(SfxKind.Bang);
            FlashLayer.Color = Theme.Flash;
            _ = Anim.Flash(FlashLayer, 0.9, 500);
            Anim.Buzz(400);
            _ = Anim.Pop(_triggerText, 0.4, 300);
            await Anim.ShakeOnce(_root, 18, 10);
        }
        else
        {
            _triggerText.Text = "KLİK.";
            _triggerText.TextColor = Theme.Ink;
            Sfx.Play(SfxKind.Click);
            Anim.Tick();
            await _cylinder.TranslateToAsync(0, -10, 60, Easing.CubicOut);
            await _cylinder.TranslateToAsync(0, 0, 260, Easing.SpringOut);
        }
    }

    void RenderPlayers(SonTetikView v)
    {
        var sig = string.Join("|", Players.Select(p => $"{p.Id}{v.Statuses.GetValueOrDefault(p.Id)}{v.Banks.GetValueOrDefault(p.Id)}"));
        if (sig == _playersSig) return;
        _playersSig = sig;
        _players.Children.Clear();
        int k = 0;
        foreach (var p in Players)
        {
            var st = v.Statuses.GetValueOrDefault(p.Id, SonTetikStatus.Active);
            var tag = st switch
            {
                SonTetikStatus.Stopped => Desk.Tag("Durdu", Theme.Blue),
                SonTetikStatus.Dead => Desk.Tag("Patladı", Theme.Signal, true),
                _ => Desk.Tag("Masada", Theme.Ink),
            };
            var bank = Ui.Head(v.Banks.GetValueOrDefault(p.Id).ToString(), 26,
                st == SonTetikStatus.Dead ? Theme.TextFaint : Theme.Ink, TextAlignment.End);
            bank.MinimumWidthRequest = 36;
            if (k++ > 0) _players.Add(Ui.Rule());
            _players.Add(Desk.LedgerRow(p, p.Id == Me ? "sen" : null, tag, bank, dim: st == SonTetikStatus.Dead));
        }
    }

    public override void OnGameEvent(GameEventDto e)
    {
        if (e.Kind is not (EventKinds.TriggerClick or EventKinds.TriggerBang)) return;
        var round = e.Data.TryGetValue("round", out var r) && int.TryParse(r, out var n) ? n : Cur.Round;
        _ = TriggerEffect(round, e.Kind == EventKinds.TriggerBang);
    }
}

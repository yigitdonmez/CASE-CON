using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Final: the evidence vault. A steel door with a combination dial and a dot-matrix counter.</summary>
public sealed class SonKasaGame(GameClient client) : GameViewBase<SonKasaView>(client)
{
    static readonly Color Steel = Color.FromArgb("#262522");
    static readonly Color SteelLight = Color.FromArgb("#3A3934");
    static readonly Color Screen = Color.FromArgb("#121211");
    static readonly Color Phosphor = Color.FromArgb("#EDE6D6");

    NumberStepper? _stepper;
    Button? _confirm;
    Label? _progress, _vault, _vaultStatus, _yourDeposit;
    Grid? _dial;
    DeskStampChoice? _choice;
    int _lastVault = -1;

    protected override string PhaseLabel(SonKasaView v) => v.Phase switch
    {
        SonKasaPhases.Deposit => "Kasaya yatır",
        SonKasaPhases.Talk => "Pazarlık",
        SonKasaPhases.Choose => "Gizli seçim",
        SonKasaPhases.Reveal => "Sonuç",
        _ => v.Phase,
    };

    static Grid Dial(double size)
    {
        var g = new Grid { WidthRequest = size, HeightRequest = size, VerticalOptions = LayoutOptions.Center };
        g.Add(new Ellipse { Fill = new SolidColorBrush(SteelLight), Stroke = new SolidColorBrush(Theme.Redact), StrokeThickness = 3 });
        var r = size / 2 - 9;
        for (var i = 0; i < 40; i++)
        {
            var a = i * 9.0;
            var rad = (a - 90) * Math.PI / 180;
            var major = i % 5 == 0;
            g.Add(new BoxView
            {
                Color = Phosphor,
                Opacity = major ? 0.9 : 0.45,
                WidthRequest = 2,
                HeightRequest = major ? 9 : 5,
                Rotation = a,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                TranslationX = r * Math.Cos(rad),
                TranslationY = r * Math.Sin(rad),
            });
        }
        var knob = size * 0.52;
        g.Add(new Ellipse
        {
            WidthRequest = knob, HeightRequest = knob,
            Fill = new SolidColorBrush(Steel), Stroke = new SolidColorBrush(Phosphor), StrokeThickness = 1,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
        });
        g.Add(new BoxView
        {
            Color = Phosphor, WidthRequest = 3, HeightRequest = knob * 0.36,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            TranslationY = -knob * 0.22,
        });
        return g;
    }

    View VaultCard()
    {
        _vault = Ui.Readout("0", 76, Phosphor, TextAlignment.Start);
        _vault.LineHeight = 0.9;
        _vaultStatus = Ui.Readout("KİLİTLİ", 14, Theme.TextFaint, TextAlignment.Start);
        _lastVault = -1;
        _dial = Dial(112);
        var marker = new Polygon { Points = [new(0, 0), new(12, 0), new(6, 8)], Fill = new SolidColorBrush(Phosphor), HorizontalOptions = LayoutOptions.Center };
        var dialWrap = Ui.Stack(2, marker, _dial);
        dialWrap.VerticalOptions = LayoutOptions.Center;

        var screen = new Border
        {
            Content = Ui.Stack(2, Ui.Readout("KASADA", 14, Theme.TextFaint, TextAlignment.Start), _vault,
                Ui.Readout("PUAN", 14, Theme.TextFaint, TextAlignment.Start)),
            BackgroundColor = Screen,
            StrokeThickness = 0,
            Padding = new Thickness(12, 8),
            StrokeShape = new RoundRectangle { CornerRadius = 2 },
        };
        var right = Ui.Stack(8, screen, _vaultStatus);
        right.VerticalOptions = LayoutOptions.Center;

        var g = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 16 };
        g.Add(dialWrap, 0);
        g.Add(right, 1);
        return new Border
        {
            Content = Ui.Stack(10, Ui.CaseLabel("Delil kasası · emanet no " + CaseNo.Of(State.Series?.GameNumber ?? 0), Theme.TextFaint), g),
            BackgroundColor = Steel,
            StrokeThickness = 0,
            Padding = new Thickness(14, 12),
            StrokeShape = new RoundRectangle { CornerRadius = 4 },
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.25f, Radius = 10, Offset = new Point(0, 5) },
        };
    }

    static View Terms() => Desk.Notes("Kasanın kuralı",
        "Herkes paylaşırsa: herkes koyduğunun 2 katını alır",
        "Tek kişi kaçarsa: kasanın tamamı onun",
        "2+ kişi kaçarsa: kasa yanar");

    protected override View BuildBody(SonKasaView v)
    {
        _stepper = null; _confirm = null; _choice = null; _yourDeposit = null;
        _progress = Desk.Counter();
        var vault = VaultCard();

        switch (v.Phase)
        {
            case SonKasaPhases.Deposit:
            {
                _stepper = new NumberStepper(0, v.YourMaxDeposit, v.YourDeposit ?? 0);
                _stepper.ShowQuickChips();
                _yourDeposit = Ui.Type("", Theme.FontCaption + 1, Theme.Blue, true, TextAlignment.Center);
                _confirm = Ui.Button("Onayla", () =>
                {
                    Anim.Tick();
                    Sfx.Play(SfxKind.Stamp);
                    _ = Client.Act(Actions.PlaceBet, number: _stepper.Value);
                }, Theme.Accent, Theme.OnAccent, 64);
                var secret = Ui.Folder(Ui.Stack(10,
                    Ui.Head("Kasaya ne kadar koyuyorsun?", 26, Theme.Ink),
                    _stepper,
                    Ui.Center($"En fazla {v.YourMaxDeposit} puan. 0 koymak da serbest.", Theme.FontCaption, Theme.TextMuted)),
                    "EMANET", "Ne koyduğun gizli");
                return PageWithAction(_confirm, vault, Ui.Narrator("Kasa tek, şifre herkeste. Bakalım kim kapıyı arkasından kapatacak."),
                    secret, _yourDeposit, _progress);
            }
            case SonKasaPhases.Talk:
                return Page(vault, Mine(v), Ui.Head("Konuşun", 56, Theme.Ink, TextAlignment.Start), Terms());
            case SonKasaPhases.Choose:
                _choice = new DeskStampChoice(
                [
                    new(Choices.Paylas, "Paylaş", Theme.Blue, "kasayı aç"),
                    new(Choices.Kac, "Kaç", Theme.Signal, "kasayla kaç"),
                ], k => _ = Client.Act(Actions.Choose, choice: k), height: 104, fontSize: 36);
                return Page(vault, Mine(v), Ui.Head("Gizlice seç", 46, Theme.Ink, TextAlignment.Start), _choice, _progress);
            default:
            {
                var choices = v.RevealedChoices ?? new Dictionary<string, string>();
                var deltas = v.RevealedDeltas ?? new Dictionary<string, int>();
                var runners = choices.Values.Count(c => c == Choices.Kac);
                var runner = runners == 1 ? P(choices.First(kv => kv.Value == Choices.Kac).Key) : null;
                var (word, ink, title, status) = runners switch
                {
                    0 => ("Paylaşıldı", Theme.Success, "Herkes paylaştı! Kasa ikiye katlandı", "AÇIK · x2"),
                    1 => ("Soyuldu", Theme.Signal, $"{runner?.Name ?? "Biri"} kasayla kaçtı!", "BOŞ"),
                    _ => ("Yandı", Theme.Signal, "Kasa yandı!", "YANDI"),
                };
                if (_vaultStatus != null)
                {
                    _vaultStatus.Text = status;
                    _vaultStatus.TextColor = runners == 0 ? Phosphor : Theme.Signal;
                }
                var stamp = Desk.Stamp(word, ink, 44, -6, 2);
                stamp.Margin = new Thickness(0, 4, 0, 12);
                Sfx.Play(SfxKind.Gavel);
                if (deltas.ContainsKey(Me))
                {
                    var md = deltas[Me];
                    Sfx.Play(md > 0 ? SfxKind.Good : md < 0 ? SfxKind.Bad : SfxKind.Paper);
                }
                if (_dial != null) _ = _dial.RotateToAsync(_dial.Rotation + (runners == 0 ? 720 : runners == 1 ? 270 : -180), 900, Anim.InOut);

                var rows = Players.Select(p =>
                {
                    choices.TryGetValue(p.Id, out var c);
                    var run = c == Choices.Kac;
                    var tag = c == null ? Desk.Tag("—", Theme.TextMuted) : run ? Desk.Tag("Kaçtı", Theme.Signal, true) : Desk.Tag("Paylaştı", Theme.Blue);
                    return (View)Desk.LedgerRow(p, p.Id == Me ? "sen" : null, tag, Desk.Delta(deltas.GetValueOrDefault(p.Id), 28));
                }).ToList();
                var head = Ui.Head(title, 30, runners == 0 ? Theme.Success : Theme.Signal, TextAlignment.Start);
                return Page(vault, stamp, head, Desk.Ledger("Kasa dökümü", rows, 4));
            }
        }
    }

    View Mine(SonKasaView v) =>
        Ui.Folder(Ui.Head(v.YourDeposit is int d ? $"Senin payın: {d} puan" : "Kasaya bir şey koymadın", 26, Theme.Ink),
            "EMANET", "Sadece sen görüyorsun");

    protected override void Refresh(SonKasaView v)
    {
        if (_vault != null)
        {
            if (_lastVault >= 0 && _lastVault != v.VaultTotal)
            {
                Anim.CountTo(_vault, _lastVault, v.VaultTotal, 500);
                _ = Anim.Pulse(_vault, 1.1);
                Sfx.Play(SfxKind.Count);
                if (_dial != null) _ = _dial.RotateToAsync(_dial.Rotation + (v.VaultTotal - _lastVault) * 27, 500, Anim.InOut);
            }
            else
            {
                _vault.Text = v.VaultTotal.ToString();
                if (_dial != null && _lastVault < 0) _dial.Rotation = v.VaultTotal * 27 % 360;
            }
            _lastVault = v.VaultTotal;
        }
        if (_progress != null)
            _progress.Text = Ui.Upper(v.Phase == SonKasaPhases.Deposit
                ? $"{v.DepositedCount}/{Players.Count} yatırdı"
                : $"{v.ChosenCount}/{Players.Count} seçti");
        if (_vaultStatus != null && v.Phase != SonKasaPhases.Reveal)
            _vaultStatus.Text = v.Phase == SonKasaPhases.Deposit ? $"EMANET {v.DepositedCount}/{Players.Count}" : "KİLİTLİ";
        _choice?.Select(v.YourChoice);
        if (_stepper != null) _stepper.SetRange(0, v.YourMaxDeposit);
        if (_confirm != null) _confirm.Text = Ui.Upper(v.YourDeposit == null ? "Onayla" : "Güncelle");
        if (_yourDeposit != null) _yourDeposit.Text = v.YourDeposit is int d ? $"KASAYA KOYDUĞUN · {d} PUAN" : "";
    }
}

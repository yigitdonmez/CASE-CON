using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using ProjectTrust.App.Effects;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Games;

/// <summary>Sorgu: the polygraph. A dot-matrix machine display and a live needle trace sit on the table.</summary>
public sealed class SahteDedektorGame(GameClient client) : GameViewBase<SahteDedektorView>(client)
{
    DeskStampChoice? _vote;
    Label? _progress;
    Polygraph? _poly;

    protected override string PhaseLabel(SahteDedektorView v) => v.Phase switch
    {
        SahteDedektorPhases.Prepare => "Hazırlık",
        SahteDedektorPhases.Story => "Anlatım",
        SahteDedektorPhases.Voting => "Oylama",
        SahteDedektorPhases.Reveal => "Gerçek ortaya çıkıyor",
        _ => v.Phase,
    };

    protected override string BodyKey(SahteDedektorView v) => $"{v.Phase}:{v.Round}";

    /// <summary>The narrator's command, hidden until held (a glance across the table would give it away).</summary>
    static View Command(bool truth, double size = 34)
    {
        var text = Ui.Head(Narration.CommandText(truth), size, Theme.Ink);
        return Ui.HoldReveal(Ui.Stack(6, Ui.CaseLabel("Müfettiş'in emri", Theme.TextMuted, TextAlignment.Center), text),
            "Basılı tut · emrini oku", "EMİR");
    }

    protected override View BuildBody(SahteDedektorView v)
    {
        _vote = null;
        _progress = Desk.Counter();
        var narrator = P(v.NarratorId);
        var amNarrator = v.NarratorId == Me;
        var round = $"TUR {v.Round}/{v.TotalRounds}";
        _poly = new Polygraph(round);

        switch (v.Phase)
        {
            case SahteDedektorPhases.Prepare when amNarrator:
            {
                _poly.Set(Polygraph.Mode.Idle, "KALİBRASYON…");
                Button ready = null!;
                ready = Ui.Button("Hazırım", () =>
                {
                    Anim.Tick();
                    Ui.SetEnabled(ready, false);
                    ready.Text = "BAŞLA!";
                    _ = Client.Act(Actions.NarratorReady);
                }, Theme.Accent, Theme.OnAccent, 64);
                return Page(_poly,
                    Ui.Head("Anlatıcı sensin", 46, Theme.Ink, TextAlignment.Start),
                    Ui.Narrator("Kabloları taktım. Emrini oku ve yüzünü bozma."),
                    Command(v.YourCommandIsTruth ?? true), ready);
            }
            case SahteDedektorPhases.Prepare:
                _poly.Set(Polygraph.Mode.Idle, "KALİBRASYON…");
                return Page(_poly,
                    Desk.Suspect(narrator, "Makineye bağlanan", "hazırlanıyor…"),
                    Ui.Narrator("Makine her şeyi duyar. Siz de dikkatli dinleyin."),
                    Ui.Text("Anlatıcının ekranında gizli bir emir var: gerçek bir anı mı, uydurma mı?", Theme.FontBody, Theme.TextMuted));

            case SahteDedektorPhases.Story when amNarrator:
                _poly.Set(Polygraph.Mode.Live, "KAYIT ●");
                Sfx.Play(SfxKind.Polygraph);
                return Page(_poly,
                    Ui.Head("Anlat! Herkesi inandır.", 46, Theme.Ink, TextAlignment.Start),
                    Command(v.YourCommandIsTruth ?? true, 26),
                    Ui.Type("Sorulara hazırlıklı ol.", Theme.FontCaption, Theme.TextMuted));
            case SahteDedektorPhases.Story:
                _poly.Set(Polygraph.Mode.Live, "KAYIT ●");
                Sfx.Play(SfxKind.Polygraph);
                return Page(_poly,
                    Desk.Suspect(narrator, "Makinedeki şüpheli"),
                    Ui.Head("Sorgula!", 64, Theme.Ink, TextAlignment.Start),
                    Ui.Text("Detay sor, çelişki yakala. Gerçek mi, uydurma mı?", Theme.FontBody, Theme.TextMuted));

            case SahteDedektorPhases.Voting when amNarrator:
                _poly.Set(Polygraph.Mode.Analyze, "ANALİZ…");
                return Page(_poly,
                    Ui.Head("Dinleyiciler karar veriyor…", 40, Theme.Ink, TextAlignment.Start),
                    _progress,
                    Ui.Type("Kandırdığın her kişi için +1.", Theme.FontCaption, Theme.TextMuted));
            case SahteDedektorPhases.Voting:
                _poly.Set(Polygraph.Mode.Analyze, "ANALİZ…");
                _vote = new DeskStampChoice(
                [
                    new("true", "İNANDIM", Theme.Ink, "doğru söylüyor"),
                    new("false", "SAÇMALIYOR", Theme.Signal, "yalan söylüyor"),
                ], k => _ = Client.Act(Actions.Believe, flag: k == "true"), height: 104, fontSize: 30);
                return Page(_poly,
                    Desk.Suspect(narrator, "Makinedeki şüpheli", null, 64),
                    Ui.Head("Ne düşünüyorsun?", 40, Theme.Ink, TextAlignment.Start),
                    _vote, _progress);

            default: // Reveal
            {
                var truth = v.RevealedTruth ?? false;
                _poly.Set(truth ? Polygraph.Mode.Calm : Polygraph.Mode.Spike, truth ? "SONUÇ: DOĞRU" : "SONUÇ: YALAN");
                var fooled = v.RevealedVotes?.Count(kv => kv.Value != truth) ?? 0;

                var stamp = Desk.Stamp(truth ? "Gerçekti" : "Uydurmaydı", truth ? Theme.Success : Theme.Signal, 40, -5, 1);
                Sfx.Play(SfxKind.Paper);
                var mine = amNarrator ? fooled > 0 : v.YourVote is bool yv && yv == truth;
                if (amNarrator || v.YourVote != null) Sfx.Play(mine ? SfxKind.Good : SfxKind.Bad);

                var rows = new List<View>();
                if (v.RevealedVotes != null)
                    foreach (var (pid, believed) in v.RevealedVotes)
                    {
                        var correct = believed == truth;
                        rows.Add(Desk.LedgerRow(P(pid), pid == Me ? "sen" : null,
                            Desk.Tag(believed ? "İnandı" : "Saçmalıyor", believed ? Theme.Ink : Theme.Signal),
                            correct ? Desk.Delta(1, 26) : Ui.Head("—", 26, Theme.TextFaint, TextAlignment.End),
                            dim: !correct));
                    }
                var narratorLine = Ui.Type($"{narrator?.Name ?? "Anlatıcı"} {fooled} kişiyi kandırdı · +{fooled}",
                    Theme.FontCaption + 1, Theme.Ink, true);
                return Page(_poly, stamp, narratorLine, Desk.Ledger("Dinleyici ifadeleri", rows));
            }
        }
    }

    protected override void Refresh(SahteDedektorView v)
    {
        _vote?.Select(v.YourVote?.ToString().ToLowerInvariant());
        var text = $"{v.VotedCount}/{Math.Max(1, Players.Count - 1)} oy verdi";
        if (_progress != null) _progress.Text = Ui.Upper(text);
        if (v.Phase == SahteDedektorPhases.Voting) _poly?.SetFooter($"OY {v.VotedCount}/{Math.Max(1, Players.Count - 1)}");
    }

    /// <summary>
    /// The lie detector: a dark machine body with a dot-matrix display and a paper strip the needle draws on.
    /// The trace scrolls continuously; its temper depends on the mode.
    /// </summary>
    sealed class Polygraph : Border
    {
        public enum Mode { Idle, Live, Analyze, Calm, Spike }

        const int Samples = 96;
        static readonly Color Body = Color.FromArgb("#262522");
        static readonly Color Screen = Color.FromArgb("#121211");
        static readonly Color Phosphor = Color.FromArgb("#EDE6D6");

        readonly Label _status, _footer, _pulse;
        readonly BoxView _led;
        readonly Grid _strip;
        readonly Polyline _trace;
        readonly double[] _buf = new double[Samples];
        readonly Random _rng = new(7);
        readonly Stopwatch _sw = Stopwatch.StartNew();
        Mode _mode = Mode.Idle;
        double _lastSample, _lastPulse, _amp;

        public Polygraph(string round)
        {
            _status = Ui.Readout("", 20, Phosphor, TextAlignment.Start);
            _status.LineBreakMode = LineBreakMode.TailTruncation;
            _status.MaxLines = 1;
            _led = new BoxView { Color = Phosphor, WidthRequest = 8, HeightRequest = 8, CornerRadius = 4, VerticalOptions = LayoutOptions.Center };
            _footer = Ui.Readout(round, 13, Theme.TextFaint, TextAlignment.Start);
            _pulse = Ui.Readout("NABIZ 072", 13, Theme.TextFaint, TextAlignment.End);

            var top = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
            top.Add(_status, 0);
            top.Add(_led, 1);
            var screen = new Border
            {
                Content = top,
                BackgroundColor = Screen,
                StrokeThickness = 0,
                Padding = new Thickness(12, 8),
                StrokeShape = new RoundRectangle { CornerRadius = 2 },
            };

            // Paper strip with chart grid; the needle trace is drawn on top.
            _strip = new Grid { HeightRequest = 96, BackgroundColor = Theme.Paper };
            for (var i = 1; i < 4; i++)
                _strip.Add(new BoxView
                {
                    Color = i == 2 ? Theme.Stroke : Color.FromRgba(47, 74, 109, 0.14),
                    HeightRequest = 1,
                    VerticalOptions = LayoutOptions.Start,
                    Margin = new Thickness(0, 96.0 * i / 4, 0, 0),
                });
            for (var i = 1; i < 12; i++)
                _strip.Add(new BoxView
                {
                    Color = Color.FromRgba(47, 74, 109, 0.10),
                    WidthRequest = 1,
                    HorizontalOptions = LayoutOptions.Start,
                    Margin = new Thickness(i * 32, 0, 0, 0),
                });
            _trace = new Polyline { Stroke = new SolidColorBrush(Theme.Ink), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            _strip.Add(_trace);
            var stripFrame = new Border
            {
                Content = _strip,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 1 },
            };

            var foot = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 10 };
            foot.Add(_footer, 0);
            foot.Add(_pulse, 1);

            var label = Ui.CaseLabel("Poligraf · model 4-B", Theme.TextFaint);
            Content = Ui.Stack(8, label, screen, stripFrame, foot);
            BackgroundColor = Body;
            StrokeThickness = 0;
            Padding = new Thickness(12, 10, 12, 10);
            StrokeShape = new RoundRectangle { CornerRadius = 4 };
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.25f, Radius = 10, Offset = new Point(0, 5) };

            for (var i = 0; i < Samples; i++) _buf[i] = 0.1 * Math.Sin(i * 0.4) + 0.05 * (_rng.NextDouble() - 0.5);
            Loaded += (_, _) => Start();
        }

        public void Set(Mode mode, string status)
        {
            _mode = mode;
            _status.Text = status;
            var alarm = mode == Mode.Spike;
            _status.TextColor = alarm ? Theme.Signal : Phosphor;
            _trace.Stroke = new SolidColorBrush(alarm ? Theme.Signal : Theme.Ink);
            _led.Color = alarm ? Theme.Signal : Phosphor;
        }

        public void SetFooter(string text) => _footer.Text = text;

        double TargetAmp => _mode switch
        {
            Mode.Idle => 0.12,
            Mode.Live => 0.55,
            Mode.Analyze => 0.3,
            Mode.Calm => 0.1,
            _ => 1.0,
        };

        void Start()
        {
            this.AbortAnimation("poly");
            new Animation(_ => Step()).Commit(this, "poly", 16, 1000, Easing.Linear, repeat: () => Window != null);
        }

        void Step()
        {
            var t = _sw.Elapsed.TotalSeconds;
            // blinking "recording" lamp
            _led.Opacity = _mode == Mode.Live || _mode == Mode.Spike ? (Math.Sin(t * 8) > 0 ? 1 : 0.15) : 0.8;
            if (t - _lastSample < 0.033) return;
            _lastSample = t;
            _amp += (TargetAmp - _amp) * 0.08;

            var y = _amp * (0.55 * Math.Sin(t * 2 * Math.PI * 1.1) + 0.3 * Math.Sin(t * 2 * Math.PI * 2.9 + 1.2))
                    + _amp * 0.35 * (_rng.NextDouble() - 0.5);
            if (_mode == Mode.Spike && _rng.NextDouble() < 0.12) y = (_rng.NextDouble() < 0.5 ? -1 : 1) * (0.7 + 0.3 * _rng.NextDouble());
            if (_mode == Mode.Live && _rng.NextDouble() < 0.04) y += (_rng.NextDouble() - 0.5) * 0.9;
            Array.Copy(_buf, 1, _buf, 0, Samples - 1);
            _buf[^1] = Math.Clamp(y, -1, 1);

            var w = _strip.Width;
            var h = _strip.Height;
            if (w <= 0 || h <= 0) return;
            var pts = new PointCollection();
            for (var i = 0; i < Samples; i++)
                pts.Add(new Point(i * w / (Samples - 1), h / 2 - _buf[i] * h * 0.44));
            _trace.Points = pts;

            if (t - _lastPulse > 0.6)
            {
                _lastPulse = t;
                var bpm = (int)(68 + _amp * 70 + _rng.Next(0, 5));
                _pulse.Text = $"NABIZ {bpm:000}";
            }
        }
    }
}

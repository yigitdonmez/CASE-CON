using ProjectTrust.App.Pages;
using ProjectTrust.App.Services;
using ProjectTrust.App.Styles;
using ProjectTrust.App.Views.Common;
using ProjectTrust.Shared;

namespace ProjectTrust.App.Demo;

/// <summary>
/// Offline preview: feeds fake RoomStateDtos into the GameClient so every screen
/// (lobby, intro, 13 games in key phases, scoreboard, podium) can be seen on one device.
/// Actions are applied locally so buttons react.
/// </summary>
public sealed class DemoController
{
    readonly GameClient _client;
    readonly List<(string Name, Func<RoomStateDto> Build, Action? After)> _scenes;
    int _index;
    RoomStateDto? _state;
    Label? _label;
    CancellationTokenSource _cts = new();

    const string Me = "p1";

    public DemoController(GameClient client)
    {
        _client = client;
        _scenes = BuildScenes();
    }

    public void Start()
    {
        _client.EnterDemo(HandleAsync);
        Show(0);
    }

    public void Stop()
    {
        _cts.Cancel();
        _client.ExitDemo();
    }

    /// <summary>Dev aid: advance through every scene automatically (stops after one full loop).</summary>
    public void AutoPlay(int intervalMs)
    {
        var shown = 0;
        var timer = Application.Current!.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(intervalMs);
        timer.Tick += (_, _) =>
        {
            if (!_client.IsDemo || ++shown >= _scenes.Count) { timer.Stop(); System.Diagnostics.Debug.WriteLine("DEMO AUTOPLAY DONE"); DevLog.Write("autoplay done"); return; }
            Show(_index + 1);
            DevLog.Write("scene " + _scenes[_index].Name);
            var idx = _index;
            Later(intervalMs - 900, () => _ = CaptureAsync($"{idx:D2}"));
        };
        timer.Start();
        Later(intervalMs - 900, () => _ = CaptureAsync("00"));
    }

    public static async Task CaptureAsync(string name)
    {
#if DEBUG
        try
        {
            if (!Screenshot.Default.IsCaptureSupported) return;
            var shot = await Screenshot.Default.CaptureAsync();
            var dir = Environment.GetEnvironmentVariable("TRUST_SHOT_DIR") is { Length: > 0 } custom
                ? custom : System.IO.Path.Combine(FileSystem.AppDataDirectory, "shots");
            Directory.CreateDirectory(dir);
            await using var src = await shot.OpenReadAsync(ScreenshotFormat.Png);
            await using var dst = File.Create(System.IO.Path.Combine(dir, name + ".png"));
            await src.CopyToAsync(dst);
        }
        catch (Exception ex) { DevLog.Write("capture failed " + ex.Message); }
#endif
    }

    public View BuildBar()
    {
        _label = Ui.CaseLabel("", Theme.OnInk, TextAlignment.Center);
        _label.VerticalTextAlignment = TextAlignment.Center;
        _label.LineBreakMode = LineBreakMode.TailTruncation;
        _label.MaxLines = 1;
        var prev = BarKey("‹", () => Show(_index - 1), 24);
        var next = BarKey("›", () => Show(_index + 1), 24);
        var exit = BarKey("✕", Exit, 16);
        var g = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 6,
            Padding = new Thickness(8, 4),
            BackgroundColor = Theme.Ink,
        };
        g.Add(prev, 0);
        g.Add(_label, 1);
        g.Add(next, 2);
        g.Add(exit, 3);
        return g;
    }

    static Button BarKey(string text, Action onTap, double size)
    {
        var b = Ui.Button(text, onTap, Theme.Ink, Theme.OnInk, 40, size);
        b.BorderColor = Theme.TextMuted;
        b.BorderWidth = 1;
        b.WidthRequest = 46;
        b.Padding = 0;
        b.MinimumHeightRequest = 40;
        return b;
    }

    void Exit()
    {
        Stop();
        App.SetRoot(new HomePage(_client));
    }

    void Show(int index)
    {
        _cts.Cancel();
        _cts = new CancellationTokenSource();
        _index = (index % _scenes.Count + _scenes.Count) % _scenes.Count;
        var scene = _scenes[_index];
        if (_label != null) _label.Text = $"DEMO {_index + 1}/{_scenes.Count} · {scene.Name}";
        Push(scene.Build());
        scene.After?.Invoke();
    }

    void Push(RoomStateDto s)
    {
        _state = s with { ServerNow = DateTimeOffset.UtcNow };
        _client.InjectState(_state);
    }

    async void Later(int ms, Action a)
    {
        var token = _cts.Token;
        try { await Task.Delay(ms, token); } catch { return; }
        if (!token.IsCancellationRequested) MainThread.BeginInvokeOnMainThread(a);
    }

    // ------------------------------------------------------------------ fake data

    static readonly PlayerDto[] BasePlayers =
    [
        new("p1", "Ayşe", 7, 0, true, false, true),
        new("p2", "Mehmet", 9, 1, false, false, true),
        new("p3", "Zeynep", 4, 2, false, false, true),
        new("p4", "Can", 6, 3, false, false, false),
        new("p5", "Elif", 3, 4, false, false, true),
        new("p6", "Bot Burak", 5, 5, false, true, true),
    ];

    static DateTimeOffset In(double s) => DateTimeOffset.UtcNow.AddSeconds(s);

    static RoomStateDto Room(RoomStage stage, GameKind? game = null, GameViewDto? view = null, IntroDto? intro = null,
        RoundResultsDto? results = null, int gameNo = 3, bool final = false) =>
        new("KRAL", stage, Me, "p1", BasePlayers, new RoomSettingsDto(5) { DisabledGames = [GameKind.ElBombasi], Tempo = GameTempo.Fast }, DateTimeOffset.UtcNow,
            stage == RoomStage.Lobby ? null : new SeriesInfoDto(final ? 7 : gameNo, 7, game, final)
            {
                Rules = ["Demo: gerçek oyunda bu sayfada oyunun kuralları madde madde yazar.",
                    "Kurallar sunucudan gelir; brifing ekranındakiyle aynıdır.",
                    "Süre bu sayfa açıkken de işlemeye devam eder."],
            },
            intro, view, results, 4, 8);

    static RoomStateDto Play(GameViewDto view, bool final = false) =>
        Room(RoomStage.Playing, GameInfo.KindOf(view), view, final: final);

    List<(string, Func<RoomStateDto>, Action?)> BuildScenes()
    {
        string[] nicks = ["Kartal", "Kaplan", "Baykuş", "Yunus", "Tilki", "Kurt"];

        return
        [
            ("Lobi", () => Room(RoomStage.Lobby), null),

            ("Kurallar", () => Room(RoomStage.Intro, GameKind.TakmaAd, intro: new IntroDto(GameKind.TakmaAd, "Takma Ad",
                "Herkes kendine bir takma ad yazar. Kim kim?",
                [
                    "Gizlice kendine bir takma ad yaz, kimseye gösterme. Süre bitene kadar değiştirebilirsin.",
                    "Bütün takma adlar ekrana gelir; kimin hangisi olduğu gizli kalır.",
                    "60 saniye konuşun, birbirinizi sorgulayın. Kendi takma adını belli etme.",
                    "Sonunda her takma adın kime ait olduğunu eşleştir.",
                    "Hepsini doğru bilen +2 alır. Bunu tek başına başaran +3 alır.",
                    "Takma adını kimse doğru eşleştiremediyse +1 alırsın.",
                ], 20, In(20), ["p3", "p6"]), gameNo: 1), null),

            ("Takma Ad · Yazma", () => Play(new TakmaAdView
            {
                Phase = TakmaAdPhases.Write, PhaseEndsAt = In(30), YourNickname = "", Nicknames = [], SubmittedCount = 2,
            }), null),

            ("Takma Ad · Sorgu", () => Play(new TakmaAdView
            {
                Phase = TakmaAdPhases.Discuss, PhaseEndsAt = In(60), YourNickname = "Kartal", Nicknames = nicks,
            }), null),

            ("Takma Ad · Eşleştirme", () => Play(new TakmaAdView
            {
                Phase = TakmaAdPhases.Guessing, PhaseEndsAt = In(60), YourNickname = "Kartal", Nicknames = nicks,
                SubmittedCount = 1,
            }), null),

            ("Açık Artırma", () => Play(new AcikArtirmaView
            {
                Phase = AcikArtirmaPhases.Bidding, PhaseEndsAt = In(15), ItemName = "Antika cep saati", ItemEmoji = "⌚", EstimatedPrice = 500,
                YourHint = "400 - 600 arası", CurrentBid = 120, CurrentBidderId = "p2",
                Bids = [new("p3", 100, In(-8)), new("p5", 110, In(-5)), new("p2", 120, In(-2))],
            }), null),

            ("Farklı Emoji · Sorgu", () => Play(new FarkliEmojiView
            {
                Phase = FarkliEmojiPhases.Discuss, PhaseEndsAt = In(120), YourEmoji = "🐶",
            }), null),

            ("Farklı Emoji · Oylama", () => Play(new FarkliEmojiView
            {
                Phase = FarkliEmojiPhases.Voting, PhaseEndsAt = In(20), YourEmoji = "🐶", VotedCount = 3,
            }), null),

            ("Sıcak Paket", () => Play(new SicakPaketView
            {
                Phase = SicakPaketPhases.Playing, PhaseEndsAt = In(95),
                Packages =
                [
                    new(PackageColors.Mavi, Me, In(-4), In(26), true, 2),
                    new(PackageColors.Kirmizi, "p4", In(-33), In(-3), false, null),
                    new(PackageColors.Sari, "p2", In(-12), In(18), false, null),
                ],
            }), null),

            ("Ortaklık · Seçim", () => Play(new OrtaklikView
            {
                Phase = OrtaklikPhases.Choose, PhaseEndsAt = In(8), Round = 2, TotalRounds = 3, YourPartnerId = "p3", YourTotal = 1,
                Pairs = [new("p1", "p3"), new("p2", "p5"), new("p4", "p6")],
            }), null),

            ("Ortaklık · Sonuç", () => Play(new OrtaklikView
            {
                Phase = OrtaklikPhases.Reveal, PhaseEndsAt = In(4), Round = 2, TotalRounds = 3, YourPartnerId = "p3", YourTotal = 3,
                YourChoice = Choices.Paylas,
                Pairs = [new("p1", "p3"), new("p2", "p5"), new("p4", "p6")],
                RoundResults =
                [
                    new("p1", Choices.Paylas, 1, "p3", Choices.Paylas, 1),
                    new("p2", Choices.Cal, 2, "p5", Choices.Paylas, -1),
                    new("p4", Choices.Cal, -2, "p6", Choices.Cal, -2),
                ],
            }), null),

            ("El Bombası · Bomba geldi!", () => Play(new ElBombasiView
            {
                Phase = ElBombasiPhases.Playing, YouHaveBomb = true, ReceivedAt = In(0), CanSendAt = In(10),
            }), null),

            ("El Bombası · Sakin", () => Play(new ElBombasiView { Phase = ElBombasiPhases.Playing }), null),

            ("El Bombası · Patladı", () => Play(new ElBombasiView { Phase = ElBombasiPhases.Exploded, VictimId = Me, LastSenderId = "p3", PhaseEndsAt = In(4) }), null),

            ("Kaptan · Dağıtım (kaptan sensin)", () => Play(new KaptanView
            {
                Phase = KaptanPhases.Distribute, PhaseEndsAt = In(60), CaptainId = Me, Pool = 6,
                Allocation = new Dictionary<string, int> { ["p1"] = 2, ["p2"] = 1, ["p3"] = 1 }, Unallocated = 2,
            }), null),

            ("Kaptan · Onay", () => Play(new KaptanView
            {
                Phase = KaptanPhases.Approval, PhaseEndsAt = In(20), CaptainId = "p2", Pool = 6, VotedCount = 2,
                Allocation = new Dictionary<string, int> { ["p2"] = 3, ["p1"] = 1, ["p3"] = 1, ["p5"] = 1 }, Unallocated = 0,
            }), null),

            ("Kaptan · Sonuç", () => Play(new KaptanView
            {
                Phase = KaptanPhases.Reveal, PhaseEndsAt = In(5), CaptainId = "p2", Pool = 6, AcceptCount = 2, RejectCount = 3, Accepted = false,
                Allocation = new Dictionary<string, int> { ["p2"] = 3, ["p1"] = 1, ["p3"] = 1, ["p5"] = 1 }, Unallocated = 0,
            }), null),

            ("Sahte Dedektör · Anlatıcı", () => Play(new SahteDedektorView
            {
                Phase = SahteDedektorPhases.Prepare, PhaseEndsAt = In(10), Round = 1, TotalRounds = 3, NarratorId = Me, YourCommandIsTruth = false,
            }), null),

            ("Sahte Dedektör · Oylama", () => Play(new SahteDedektorView
            {
                Phase = SahteDedektorPhases.Voting, PhaseEndsAt = In(15), Round = 2, TotalRounds = 3, NarratorId = "p5", VotedCount = 2,
            }), null),

            ("Sahte Dedektör · Sonuç", () => Play(new SahteDedektorView
            {
                Phase = SahteDedektorPhases.Reveal, PhaseEndsAt = In(5), Round = 2, TotalRounds = 3, NarratorId = "p5", RevealedTruth = false,
                YourVote = true,
                RevealedVotes = new Dictionary<string, bool> { ["p1"] = true, ["p2"] = false, ["p3"] = true, ["p4"] = false, ["p6"] = false },
            }), null),

            ("Azınlık · Seçim", () => Play(new AzinlikView { Phase = AzinlikPhases.Choose, PhaseEndsAt = In(10), ChosenCount = 2 }), null),

            ("Azınlık · 3-2-1", () => Play(new AzinlikView { Phase = AzinlikPhases.Flip, PhaseEndsAt = In(4), YourChoice = "B", ChosenCount = 6 }), null),

            ("Azınlık · Sonuç", () => Play(new AzinlikView
            {
                Phase = AzinlikPhases.Reveal, PhaseEndsAt = In(6), YourChoice = "B", ChosenCount = 6, WinningOptions = ["B"],
                RevealedChoices = new Dictionary<string, string> { ["p1"] = "B", ["p2"] = "A", ["p3"] = "C", ["p4"] = "A", ["p5"] = "C", ["p6"] = "A" },
            }), null),

            ("Parmak İzi · Lamba", () => Play(new ParmakIziView
            {
                Phase = ParmakIziPhases.Armed, Round = 2, TotalRounds = 3, LightAt = In(2.2), Presses = [],
                Tally = new Dictionary<string, int> { ["p3"] = 1, ["p5"] = -1 },
            }), null),

            ("Parmak İzi · Sonuç", () => Play(new ParmakIziView
            {
                Phase = ParmakIziPhases.Reveal, PhaseEndsAt = In(4), Round = 2, TotalRounds = 3,
                Presses =
                [
                    new("p3", 248, false, true), new("p1", 291, false, false), new("p2", 344, false, false),
                    new("p6", 420, false, false), new("p5", null, true, false), new("p4", null, false, false),
                ],
                Tally = new Dictionary<string, int> { ["p3"] = 2, ["p5"] = -2 },
            }), null),

            ("Soygun · Seçim", () => Play(new SoygunView { Phase = SoygunPhases.Choose, PhaseEndsAt = In(10), ChosenCount = 1 }), null),

            ("Soygun · Sonuç", () => Play(new SoygunView
            {
                Phase = SoygunPhases.Reveal, PhaseEndsAt = In(6), YourChoice = Choices.Katil,
                RevealedChoices = new Dictionary<string, string>
                {
                    ["p1"] = Choices.Katil, ["p2"] = Choices.Sabote, ["p3"] = Choices.Katil, ["p4"] = Choices.Katil, ["p5"] = Choices.Katil, ["p6"] = Choices.Katil,
                },
            }), null),

            ("Lider Avı · Güven", () => Play(new LiderAviView
            {
                Phase = LiderAviPhases.Betting, PhaseEndsAt = In(20), NarratorId = "p2", NarratorIndex = 1, NarratorCount = 1, YourMaxBet = 7, BetCount = 2,
            }, final: true), null),

            ("Lider Avı · Sonuç", () => Play(new LiderAviView
            {
                Phase = LiderAviPhases.Reveal, PhaseEndsAt = In(6), NarratorId = "p2", NarratorIndex = 1, NarratorCount = 1, YourMaxBet = 7,
                YourBet = 3, YourVote = false, RevealedTruth = false,
                RevealedDeltas = new Dictionary<string, int> { ["p1"] = 6, ["p2"] = 4, ["p3"] = -2, ["p4"] = 0, ["p5"] = -2, ["p6"] = 2 },
            }, final: true), null),

            ("Son Kasa · Yatır", () => Play(new SonKasaView
            {
                Phase = SonKasaPhases.Deposit, PhaseEndsAt = In(20), YourMaxDeposit = 7, VaultTotal = 9, DepositedCount = 3,
            }, final: true), null),

            ("Son Kasa · Sonuç", () => Play(new SonKasaView
            {
                Phase = SonKasaPhases.Reveal, PhaseEndsAt = In(6), YourMaxDeposit = 7, YourDeposit = 3, VaultTotal = 17, DepositedCount = 6,
                YourChoice = Choices.Paylas,
                RevealedChoices = new Dictionary<string, string>
                {
                    ["p1"] = Choices.Paylas, ["p2"] = Choices.Kac, ["p3"] = Choices.Paylas, ["p4"] = Choices.Paylas, ["p5"] = Choices.Paylas, ["p6"] = Choices.Paylas,
                },
                RevealedDeltas = new Dictionary<string, int> { ["p1"] = -3, ["p2"] = 13, ["p3"] = -4, ["p4"] = -2, ["p5"] = -1, ["p6"] = -3 },
            }, final: true), null),

            ("Son Tetik · Karar", () => Play(TetikView(4, SonTetikPhases.Decide, null), final: true), null),

            ("Son Tetik · Tetik", () => Play(TetikView(4, SonTetikPhases.Decide, null), final: true), () =>
            {
                Later(1200, () => Push(Play(TetikView(4, SonTetikPhases.Trigger, false), final: true)));
                Later(4500, () => Push(Play(TetikView(5, SonTetikPhases.Decide, null), final: true)));
                Later(6000, () => Push(Play(TetikView(5, SonTetikPhases.Trigger, true), final: true)));
            }),

            ("Puan Tablosu", () => Room(RoomStage.RoundResults, GameKind.Kaptan, results: Results(false)), null),

            ("Seri Sonu", () => Room(RoomStage.SeriesEnd, null, results: Results(true), final: true), null),
        ];
    }

    static SonTetikView TetikView(int round, string phase, bool? banged) => new()
    {
        Phase = phase,
        PhaseEndsAt = In(phase == SonTetikPhases.Decide ? 15 : 3),
        Round = round,
        ChambersLeft = 11 - round,
        LastTriggerBanged = banged,
        Statuses = new Dictionary<string, string>
        {
            ["p1"] = banged == true ? SonTetikStatus.Dead : SonTetikStatus.Active,
            ["p2"] = SonTetikStatus.Stopped,
            ["p3"] = banged == true ? SonTetikStatus.Dead : SonTetikStatus.Active,
            ["p4"] = SonTetikStatus.Stopped,
            ["p5"] = banged == true ? SonTetikStatus.Dead : SonTetikStatus.Active,
            ["p6"] = SonTetikStatus.Stopped,
        },
        Banks = new Dictionary<string, int>
        {
            ["p1"] = banged == true ? 0 : round - 1, ["p2"] = 2, ["p3"] = banged == true ? 0 : round - 1, ["p4"] = 1,
            ["p5"] = banged == true ? 0 : round - 1, ["p6"] = 3,
        },
    };

    static RoundResultsDto Results(bool final)
    {
        // before -> after; ranks computed with ties sharing rank
        var data = new (string Id, string Name, int Color, int Before, int Delta)[]
        {
            ("p1", "Ayşe", 0, 7, 2), ("p2", "Mehmet", 1, 9, -2), ("p3", "Zeynep", 2, 4, 3),
            ("p4", "Can", 3, 6, 0), ("p5", "Elif", 4, 3, 1), ("p6", "Bot Burak", 5, 5, -1),
        };
        int Rank(int score, IEnumerable<int> all) => 1 + all.Count(s => s > score);
        var befores = data.Select(d => d.Before).ToList();
        var afters = data.Select(d => d.Before + d.Delta).ToList();
        var rows = data
            .Select(d => new ScoreRowDto(d.Id, d.Name, d.Color, d.Before, d.Delta, d.Before + d.Delta,
                Rank(d.Before, befores), Rank(d.Before + d.Delta, afters)))
            .OrderBy(r => r.RankAfter).ToList();
        return new RoundResultsDto(final ? GameKind.SonKasa : GameKind.Kaptan, final ? "Final" : "Kaptan",
            final ? [] : ["Kaptan Mehmet'in dağılımı reddedildi.", "Mehmet −2 aldı."],
            rows, final, In(20), ["p6"]);
    }

    // ------------------------------------------------------------------ local action handling

    Task HandleAsync(GameActionDto a)
    {
        var s = _state;
        if (s == null) return Task.CompletedTask;
        var now = DateTimeOffset.UtcNow;

        switch (a.Type)
        {
            case "@SetReady" when s.Intro != null:
                Push(s with { Intro = s.Intro with { ReadyPlayerIds = [.. s.Intro.ReadyPlayerIds, Me] } });
                break;
            case "@SetReady" when s.Results != null:
                Push(s with { Results = s.Results with { ReadyPlayerIds = [.. s.Results.ReadyPlayerIds, Me] } });
                break;
            case "@AddBot":
                var n = s.Players.Count + 1;
                if (n <= 8) Push(s with { Players = [.. s.Players, new PlayerDto("b" + n, "Bot " + n, 0, n - 1, false, true, true)] });
                break;
            case "@StartSeries":
                Show(1);
                break;
            case "@ReturnToLobby":
                Show(0);
                break;
        }

        if (s.Game is not { } g) return Task.CompletedTask;
        switch (g, a.Type)
        {
            case (TakmaAdView t, Actions.SubmitNickname):
                Push(s with { Game = t with { YourNickname = (a.Text ?? "").Trim(), YouSubmitted = true,
                    SubmittedCount = t.SubmittedCount + (t.YouSubmitted ? 0 : 1) } });
                break;

            case (TakmaAdView t, Actions.SubmitGuess):
                Push(s with { Game = t with { YouSubmitted = true, SubmittedCount = t.SubmittedCount + 1 } });
                break;

            case (ParmakIziView pz, Actions.Press):
                Push(s with { Game = pz with { YourPress = new PressDto(a.Flag == true ? a.Number : null, a.Flag != true),
                    PressedCount = pz.PressedCount + 1 } });
                break;

            case (AcikArtirmaView ac, Actions.Bid):
            {
                var amount = ac.CurrentBid + ac.BidStep;
                Push(s with { Game = ac with { CurrentBid = amount, CurrentBidderId = Me, PhaseEndsAt = In(15), Bids = [.. ac.Bids, new BidDto(Me, amount, now)] } });
                _client.InjectEvent(new GameEventDto(EventKinds.BidPlaced, new() { ["playerId"] = Me, ["amount"] = amount.ToString() }));
                Later(1800, () =>
                {
                    if (_state?.Game is not AcikArtirmaView cur) return;
                    var amt = cur.CurrentBid + cur.BidStep;
                    Push(_state with { Game = cur with { CurrentBid = amt, CurrentBidderId = "p2", PhaseEndsAt = In(15), Bids = [.. cur.Bids, new BidDto("p2", amt, DateTimeOffset.UtcNow)] } });
                });
                break;
            }

            case (FarkliEmojiView fe, Actions.Vote):
                Push(s with { Game = fe with { YourVoteTargetId = a.TargetPlayerId, VotedCount = fe.VotedCount + (fe.YourVoteTargetId == null ? 1 : 0) } });
                break;

            case (SicakPaketView sp, Actions.Send or Actions.Steal):
            {
                var color = a.Choice ?? PackageColors.Mavi;
                var to = a.Type == Actions.Send ? a.TargetPlayerId! : Me;
                var from = sp.Packages.First(p => p.Color == color).HolderId;
                var pk = sp.Packages.Select(p => p.Color == color
                    ? p with { HolderId = to, HeldSince = now, StealableAt = now.AddSeconds(30), MustBeSent = false }
                    : p).ToList();
                Push(s with { Game = sp with { Packages = pk } });
                _client.InjectEvent(new GameEventDto(a.Type == Actions.Send ? EventKinds.PackageReceived : EventKinds.PackageStolen,
                    new() { ["color"] = color, ["fromId"] = from, ["toId"] = to }));
                if (a.Type == Actions.Send)
                    Later(3000, () =>
                    {
                        if (_state?.Game is not SicakPaketView cur) return;
                        var back = cur.Packages.Select(p => p.Color == color
                            ? p with { HolderId = Me, HeldSince = DateTimeOffset.UtcNow, StealableAt = DateTimeOffset.UtcNow.AddSeconds(30) } : p).ToList();
                        Push(_state with { Game = cur with { Packages = back } });
                        _client.InjectEvent(new GameEventDto(EventKinds.PackageReceived, new() { ["color"] = color, ["fromId"] = to, ["toId"] = Me }));
                    });
                break;
            }

            case (OrtaklikView o, Actions.Choose):
                Push(s with { Game = o with { YourChoice = a.Choice } });
                break;

            case (ElBombasiView eb, Actions.Send):
                Push(s with { Game = eb with { YouHaveBomb = false, ReceivedAt = null, CanSendAt = null } });
                Later(4000, () =>
                {
                    if (_state?.Game is not ElBombasiView cur) return;
                    Push(_state with { Game = cur with { YouHaveBomb = true, ReceivedAt = DateTimeOffset.UtcNow, CanSendAt = In(10) } });
                    _client.InjectEvent(new GameEventDto(EventKinds.BombReceived, new()));
                });
                break;

            case (KaptanView k, Actions.SetAllocation):
            {
                var alloc = new Dictionary<string, int>(k.Allocation) { [a.TargetPlayerId!] = a.Number ?? 0 };
                Push(s with { Game = k with { Allocation = alloc, Unallocated = k.Pool - alloc.Values.Sum() } });
                break;
            }
            case (KaptanView k, Actions.Vote):
                Push(s with { Game = k with { YourVoteTargetId = a.TargetPlayerId } });
                break;
            case (KaptanView k, Actions.Approve):
                Push(s with { Game = k with { YourApproval = a.Flag } });
                break;

            case (SahteDedektorView sd, Actions.NarratorReady):
                Push(s with { Game = sd with { Phase = SahteDedektorPhases.Story, PhaseEndsAt = In(45) } });
                break;
            case (SahteDedektorView sd, Actions.Believe):
                Push(s with { Game = sd with { YourVote = a.Flag } });
                break;

            case (AzinlikView az, Actions.Choose):
                Push(s with { Game = az with { YourChoice = a.Choice } });
                break;
            case (SoygunView so, Actions.Choose):
                Push(s with { Game = so with { YourChoice = a.Choice } });
                break;

            case (LiderAviView la, Actions.PlaceBet):
                Push(s with { Game = la with { YourBet = a.Number, BetCount = la.BetCount + (la.YourBet == null ? 1 : 0) } });
                break;
            case (LiderAviView la, Actions.Believe):
                Push(s with { Game = la with { YourVote = a.Flag } });
                break;

            case (SonKasaView sk, Actions.PlaceBet):
                Push(s with { Game = sk with { YourDeposit = a.Number, VaultTotal = sk.VaultTotal - (sk.YourDeposit ?? 0) + (a.Number ?? 0) } });
                break;
            case (SonKasaView sk, Actions.Choose):
                Push(s with { Game = sk with { YourChoice = a.Choice } });
                break;

            case (SonTetikView st, Actions.Choose):
                Push(s with { Game = st with { YourChoice = a.Choice } });
                break;
        }
        return Task.CompletedTask;
    }
}

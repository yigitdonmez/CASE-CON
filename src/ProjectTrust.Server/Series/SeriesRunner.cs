using ProjectTrust.Server.Games;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Rooms;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Series;

/// <summary>
/// Drives one series: Intro → Playing → RoundResults for each planned game, then SeriesEnd.
/// Called only under the room lock.
/// </summary>
public sealed class SeriesRunner
{
    public const double ResultsSeconds = 12;
    public const double BotMinDelaySeconds = 0.8, BotMaxDelaySeconds = 3.5;

    private readonly Room _room;
    private readonly HashSet<string> _ready = [];
    private readonly HashSet<string> _inGame = [];

    public SeriesRunner(Room room, IReadOnlyList<GameKind> plan)
    {
        _room = room;
        Plan = plan;
    }

    public IReadOnlyList<GameKind> Plan { get; }
    public int Index { get; private set; }
    public GameKind CurrentKind => Plan[Index];
    public bool IsLastGame => Index == Plan.Count - 1;
    public RoomStage Stage { get; private set; } = RoomStage.Intro;
    public DateTimeOffset StageEndsAt { get; private set; }
    public IMiniGame? Game { get; private set; }
    public RoundResultsDto? Results { get; private set; }
    public IReadOnlyCollection<string> ReadyIds => _ready;

    /// <summary>False for someone who joined while this game was running (they play from the next one).</summary>
    public bool IsInGame(string playerId) => _inGame.Contains(playerId);

    private DateTimeOffset Now => _room.Time.GetUtcNow();

    public void Start()
    {
        foreach (var p in _room.Players) p.Score = 0;
        EnterIntro(0);
    }

    private void EnterIntro(int index)
    {
        Index = index;
        Game = null;
        Results = null;
        _ready.Clear();
        Stage = RoomStage.Intro;
        StageEndsAt = Now + TimeSpan.FromSeconds(GameCatalog.Get(CurrentKind).ReadSeconds);
    }

    public void SetReady(string playerId)
    {
        if (Stage is RoomStage.Intro or RoomStage.RoundResults) _ready.Add(playerId);
    }

    /// <summary>Bots are always ready; every connected human must have pressed "Hazırım".</summary>
    public IReadOnlyList<string> ReadyPlayerIds =>
        _room.Players.Where(p => p.IsBot || _ready.Contains(p.Id)).Select(p => p.Id).ToList();

    private bool EveryoneReady => _room.Players.Where(p => p.IsConnectedHuman).All(p => _ready.Contains(p.Id));

    public void HandleAction(string playerId, GameActionDto action)
    {
        if (Stage != RoomStage.Playing || Game is null) return;
        Game.HandleAction(playerId, action);
        if (Game.IsFinished) EnterResults();
    }

    public void Tick()
    {
        var now = Now;
        switch (Stage)
        {
            case RoomStage.Intro when now >= StageEndsAt || EveryoneReady:
                StartGame();
                break;
            case RoomStage.Playing:
                Game!.Tick(now);
                if (!Game.IsFinished) RunBots(now);
                if (Game.IsFinished) EnterResults();
                break;
            case RoomStage.RoundResults when now >= StageEndsAt || EveryoneReady:
                if (IsLastGame) EnterSeriesEnd();
                else EnterIntro(Index + 1);
                break;
        }
    }

    private void StartGame()
    {
        var participants = _room.Players.Select(p => new GamePlayer(p.Id, p.Name, p.IsBot, p.Score)).ToList();
        _inGame.Clear();
        _inGame.UnionWith(participants.Select(p => p.Id));
        var ctx = new GameContext(participants, _room.Time, _room.Rng, _room.Emit, RoomSettingsDto.TempoFactor(_room.Settings.Tempo));
        Game = GameFactory.Create(CurrentKind);
        Stage = RoomStage.Playing;
        foreach (var bot in _room.Players.Where(p => p.IsBot)) bot.NextBotActionAt = Now + BotDelay();
        Game.Start(ctx);
    }

    private TimeSpan BotDelay() => TimeSpan.FromSeconds(_room.Rng.Between(BotMinDelaySeconds, BotMaxDelaySeconds));

    private void RunBots(DateTimeOffset now)
    {
        foreach (var bot in _room.Players.Where(p => p.IsBot && now >= p.NextBotActionAt))
        {
            Game!.BotAct(bot.Id, now);
            bot.NextBotActionAt = now + BotDelay();
            if (Game.IsFinished) return;
        }
    }

    private void EnterResults()
    {
        var outcome = Game!.GetOutcome();
        var before = _room.Players.ToDictionary(p => p.Id, p => p.Score);
        foreach (var p in _room.Players) p.Score += outcome.Deltas.GetValueOrDefault(p.Id);
        var after = _room.Players.ToDictionary(p => p.Id, p => p.Score);
        var rankBefore = Ranking.Ranks(before);
        var rankAfter = Ranking.Ranks(after);

        var rows = _room.Players
            .Select(p => new ScoreRowDto(p.Id, p.Name, p.ColorIndex, before[p.Id], after[p.Id] - before[p.Id], after[p.Id], rankBefore[p.Id], rankAfter[p.Id]))
            .OrderBy(r => r.RankAfter).ThenBy(r => r.RankBefore).ThenBy(r => r.Name, StringComparer.CurrentCulture)
            .ToList();

        _ready.Clear();
        Stage = RoomStage.RoundResults;
        StageEndsAt = Now + TimeSpan.FromSeconds(ResultsSeconds);
        Results = new RoundResultsDto(CurrentKind, GameCatalog.Get(CurrentKind).Title, outcome.Summary, rows, IsLastGame, StageEndsAt, []);
    }

    private void EnterSeriesEnd()
    {
        var last = Results!;
        var winners = last.Rows.Where(r => r.RankAfter == 1).Select(r => r.Name).ToList();
        var line = winners.Count == 1 ? $"🏆 Seriyi {winners[0]} kazandı!" : $"🏆 Seri berabere bitti: {string.Join(", ", winners)}";
        _ready.Clear();
        Stage = RoomStage.SeriesEnd;
        StageEndsAt = Now;
        Results = last with { Summary = [line, .. last.Summary], IsLastGame = true, EndsAt = Now };
    }
}

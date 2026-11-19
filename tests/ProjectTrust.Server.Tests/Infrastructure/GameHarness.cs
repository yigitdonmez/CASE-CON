using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Infrastructure;

/// <summary>Runs one mini game in isolation with fake time and a seeded RNG.</summary>
public sealed class GameHarness<T> where T : MiniGameBase
{
    public const double TickSeconds = 0.2;

    public GameHarness(T game, int players = 4, int seed = 1, int[]? scores = null)
    {
        Game = game;
        Ids = Enumerable.Range(1, players).Select(i => $"p{i}").ToList();
        var participants = Ids.Select((id, i) => new GamePlayer(id, $"Oyuncu{i + 1}", false, scores?[i] ?? 0)).ToList();
        Game.Start(new GameContext(participants, Time, new Random(seed), Events.Add));
    }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    public T Game { get; }
    public List<string> Ids { get; }
    public List<GameEvent> Events { get; } = [];
    public string Phase => Game.Phase;
    public DateTimeOffset Now => Time.GetUtcNow();

    public void Act(string playerId, GameActionDto action) => Game.HandleAction(playerId, action);

    public void Advance(double seconds)
    {
        var steps = (int)Math.Round(seconds / TickSeconds);
        for (var i = 0; i < steps && !Game.IsFinished; i++)
        {
            Time.Advance(TimeSpan.FromSeconds(TickSeconds));
            Game.Tick(Now);
        }
    }

    /// <summary>Jumps to the current phase end and ticks once.</summary>
    public void SkipPhase()
    {
        if (Game.PhaseEndsAt is { } end && end > Now) Time.Advance(end - Now);
        Game.Tick(Now);
    }

    public void SkipTo(string phase, int guard = 100)
    {
        while (Phase != phase && !Game.IsFinished && guard-- > 0) SkipPhase();
        Assert.Equal(phase, Phase);
    }

    public void RunToEnd(int guard = 1000)
    {
        while (!Game.IsFinished && guard-- > 0)
        {
            if (Game.PhaseEndsAt is null) Advance(1);
            else SkipPhase();
        }
        Assert.True(Game.IsFinished);
    }

    public int Delta(string playerId) => Game.GetOutcome().Deltas[playerId];

    public TView View<TView>(string playerId) where TView : GameViewDto => Assert.IsType<TView>(Game.BuildView(playerId));

    public static GameActionDto A(string type, string? target = null, string? text = null, int? number = null,
        string? choice = null, bool? flag = null, Dictionary<string, string>? map = null) =>
        new(type, target, text, number, choice, flag, map);
}

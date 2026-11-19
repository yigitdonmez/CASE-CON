namespace ProjectTrust.Server.Games.Core;

/// <summary>Snapshot of a participant at game start. Score = series score before this game.</summary>
public sealed record GamePlayer(string Id, string Name, bool IsBot, int Score);

/// <summary>Event emitted by a game. ToPlayerId null = everyone.</summary>
public sealed record GameEvent(string Kind, Dictionary<string, string> Data, string? ToPlayerId);

public sealed class GameContext
{
    private readonly Dictionary<string, GamePlayer> _byId;
    private readonly Action<GameEvent> _emit;

    /// <param name="tempo">Multiplier for timed phases (room's tempo setting); 1 = the lengths in the rules.</param>
    public GameContext(IReadOnlyList<GamePlayer> players, TimeProvider time, Random random, Action<GameEvent>? emit = null,
        double tempo = 1.0)
    {
        Tempo = tempo;
        Players = players;
        PlayerIds = players.Select(p => p.Id).ToList();
        _byId = players.ToDictionary(p => p.Id);
        Time = time;
        Random = random;
        _emit = emit ?? (_ => { });
    }

    public IReadOnlyList<GamePlayer> Players { get; }
    public double Tempo { get; }
    public IReadOnlyList<string> PlayerIds { get; }
    public TimeProvider Time { get; }
    public Random Random { get; }
    public DateTimeOffset Now => Time.GetUtcNow();

    public bool IsPlayer(string? id) => id is not null && _byId.ContainsKey(id);
    public string NameOf(string id) => _byId.TryGetValue(id, out var p) ? p.Name : "?";
    public int ScoreOf(string id) => _byId[id].Score;

    public void Emit(string kind, Dictionary<string, string>? data = null, string? toPlayerId = null) =>
        _emit(new GameEvent(kind, data ?? [], toPlayerId));
}

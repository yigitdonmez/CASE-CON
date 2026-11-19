using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Core;

/// <summary>
/// One mini game. Not thread-safe: the owning room serializes all calls under its lock.
/// </summary>
public interface IMiniGame
{
    GameKind Kind { get; }
    void Start(GameContext ctx);

    /// <summary>Validates everything; invalid actions are silently ignored.</summary>
    void HandleAction(string playerId, GameActionDto action);

    /// <summary>Time based phase transitions.</summary>
    void Tick(DateTimeOffset now);

    bool IsFinished { get; }
    GameViewDto BuildView(string playerId);
    GameOutcome GetOutcome();
    void BotAct(string botId, DateTimeOffset now);
}

public sealed record GameOutcome(IReadOnlyDictionary<string, int> Deltas, IReadOnlyList<string> Summary);

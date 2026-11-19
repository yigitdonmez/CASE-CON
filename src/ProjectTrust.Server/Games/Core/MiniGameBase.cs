using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Core;

/// <summary>
/// Shared phase/timer plumbing. Subclasses implement <see cref="OnPhaseEnd"/> to move to the next phase
/// (called on timeout, or early via <see cref="EndPhaseNow"/> when everyone required has acted).
/// </summary>
public abstract class MiniGameBase : IMiniGame
{
    private GameContext? _ctx;

    public abstract GameKind Kind { get; }
    public string Phase { get; private set; } = "";
    public DateTimeOffset? PhaseEndsAt { get; protected set; }
    /// <summary>Full length of the current phase (sizes the client's countdown bar). Null = untimed.</summary>
    public double? PhaseSeconds { get; protected set; }
    public bool IsFinished { get; private set; }

    protected GameContext Ctx => _ctx ?? throw new InvalidOperationException("Game not started.");
    protected DateTimeOffset Now => Ctx.Now;
    protected Random Rng => Ctx.Random;
    protected IReadOnlyList<string> PlayerIds => Ctx.PlayerIds;

    /// <summary>Net score change per player for this game. Filled by the subclass.</summary>
    protected Dictionary<string, int> Deltas { get; } = [];
    protected List<string> Summary { get; } = [];

    public void Start(GameContext ctx)
    {
        _ctx = ctx;
        foreach (var id in ctx.PlayerIds) Deltas[id] = 0;
        OnStart();
    }

    public void HandleAction(string playerId, GameActionDto action)
    {
        if (_ctx is null || IsFinished || action is null || !Ctx.IsPlayer(playerId)) return;
        OnAction(playerId, action);
    }

    public void Tick(DateTimeOffset now)
    {
        if (_ctx is null || IsFinished) return;
        OnTick(now);
        if (!IsFinished && PhaseEndsAt is { } end && now >= end) OnPhaseEnd();
    }

    public void BotAct(string botId, DateTimeOffset now)
    {
        if (_ctx is null || IsFinished || !Ctx.IsPlayer(botId)) return;
        OnBotAct(botId, now);
    }

    public GameOutcome GetOutcome() => new(new Dictionary<string, int>(Deltas), Summary.ToList());

    /// <summary>The per-player view; phase timing is stamped on centrally so games never forget it.</summary>
    public GameViewDto BuildView(string playerId) =>
        CreateView(playerId) with { PhaseEndsAt = PhaseEndsAt, PhaseSeconds = PhaseEndsAt == null ? null : PhaseSeconds };

    /// <summary>Build this player's view. Phase / PhaseEndsAt / PhaseSeconds are filled in by <see cref="BuildView"/>.</summary>
    protected abstract GameViewDto CreateView(string playerId);

    protected abstract void OnStart();
    protected abstract void OnAction(string playerId, GameActionDto action);
    protected abstract void OnPhaseEnd();
    protected virtual void OnTick(DateTimeOffset now) { }
    protected abstract void OnBotAct(string botId, DateTimeOffset now);

    /// <summary>A phase length scaled by the room's tempo.</summary>
    protected double Scaled(double seconds) => seconds * Ctx.Tempo;

    /// <param name="seconds">Length at normal tempo (scaled here by the room's tempo); null = untimed.</param>
    protected void EnterPhase(string phase, double? seconds)
    {
        seconds = seconds is { } raw ? Scaled(raw) : null;
        Phase = phase;
        PhaseEndsAt = seconds is { } s ? Now + TimeSpan.FromSeconds(s) : null;
        PhaseSeconds = seconds;
        Ctx.Emit(EventKinds.PhaseChanged, new() { ["phase"] = phase });
    }

    protected void EndPhaseNow()
    {
        if (!IsFinished) OnPhaseEnd();
    }

    protected void Finish()
    {
        IsFinished = true;
        PhaseEndsAt = null;
        PhaseSeconds = null;
    }

    protected IEnumerable<string> OthersThan(string playerId) => PlayerIds.Where(id => id != playerId);

    protected string Name(string playerId) => Ctx.NameOf(playerId);

    protected void EmitReveal() => Ctx.Emit(EventKinds.Reveal);

    protected static string Signed(int value) => value > 0 ? $"+{value}" : value.ToString();
}

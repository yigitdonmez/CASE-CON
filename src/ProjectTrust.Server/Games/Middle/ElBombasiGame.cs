using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class ElBombasiGame : MiniGameBase
{
    public const double MinFuseSeconds = 60, MaxFuseSeconds = 120, SendCooldownSeconds = 5, ExplodedSeconds = 4;
    public const int Penalty = -2, SenderBonus = 1;

    private int _passes;
    private string? _lastSender;

    public override GameKind Kind => GameKind.ElBombasi;
    public string HolderId { get; private set; } = "";
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset ExplodesAt { get; private set; }
    public string? VictimId { get; private set; }
    /// <summary>Who passed the bomb to its victim (set when it explodes; null if it never moved).</summary>
    public string? LastSenderId { get; private set; }
    public DateTimeOffset CanSendAt => ReceivedAt + TimeSpan.FromSeconds(SendCooldownSeconds);

    protected override void OnStart()
    {
        ExplodesAt = Now + TimeSpan.FromSeconds(Rng.Between(MinFuseSeconds, MaxFuseSeconds));
        // The fuse is secret, so the Playing phase has no public end time.
        EnterPhase(ElBombasiPhases.Playing, null);
        GiveTo(Rng.Pick(PlayerIds));
    }

    private void GiveTo(string playerId)
    {
        HolderId = playerId;
        ReceivedAt = Now;
        Ctx.Emit(EventKinds.BombReceived, toPlayerId: playerId);
    }

    protected override void OnTick(DateTimeOffset now)
    {
        if (Phase == ElBombasiPhases.Playing && now >= ExplodesAt) Explode();
    }

    private void Explode()
    {
        VictimId = HolderId;
        Deltas[VictimId] += Penalty;
        Summary.Add($"💥 Bomba {Name(VictimId)} oyuncusunun elinde patladı! ({Penalty})");
        if (_lastSender is { } sender && sender != VictimId)
        {
            LastSenderId = sender;
            Deltas[sender] += SenderBonus;
            Summary.Add($"Bombayı ona son gönderen: {Name(sender)} (+{SenderBonus})");
        }
        Summary.Add($"Bomba toplam {_passes} kez el değiştirdi.");
        EnterPhase(ElBombasiPhases.Exploded, ExplodedSeconds);
        Ctx.Emit(EventKinds.BombExploded, new() { ["victimId"] = VictimId });
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Send || Phase != ElBombasiPhases.Playing) return;
        if (playerId != HolderId || Now < CanSendAt) return;
        if (!Ctx.IsPlayer(action.TargetPlayerId) || action.TargetPlayerId == playerId) return;
        _passes++;
        _lastSender = playerId;
        GiveTo(action.TargetPlayerId!);
    }

    protected override void OnPhaseEnd()
    {
        if (Phase == ElBombasiPhases.Exploded) Finish();
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var mine = Phase == ElBombasiPhases.Playing && playerId == HolderId;
        return new ElBombasiView
        {
            Phase = Phase,
            YouHaveBomb = mine,
            ReceivedAt = mine ? ReceivedAt : null,
            CanSendAt = mine ? CanSendAt : null,
            VictimId = VictimId,
            LastSenderId = LastSenderId,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == ElBombasiPhases.Playing && botId == HolderId && now >= CanSendAt && Rng.Chance(0.35))
            HandleAction(botId, new GameActionDto(Actions.Send, TargetPlayerId: Rng.Pick(OthersThan(botId).ToList())));
    }
}

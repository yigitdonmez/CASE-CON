using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class KaptanGame : MiniGameBase
{
    public const double VoteSeconds = 30, DistributeSeconds = 60, ApprovalSeconds = 20, RevealSeconds = 5;
    public const int RejectPenalty = -2;

    private readonly Dictionary<string, string> _captainVotes = [];
    private readonly Dictionary<string, int> _allocation = [];
    private readonly Dictionary<string, bool> _approvals = [];

    public override GameKind Kind => GameKind.Kaptan;
    public string? CaptainId { get; private set; }
    public int Pool => PlayerIds.Count;
    public int Unallocated => Pool - _allocation.Values.Sum();
    public bool? Accepted { get; private set; }
    public IReadOnlyDictionary<string, int> Allocation => _allocation;

    protected override void OnStart()
    {
        foreach (var id in PlayerIds) _allocation[id] = 0;
        EnterPhase(KaptanPhases.CaptainVote, VoteSeconds);
    }

    private int ApprovalVoterCount => PlayerIds.Count - 1;

    protected override void OnAction(string playerId, GameActionDto action)
    {
        switch (action.Type)
        {
            // You can't vote for yourself: everyone has to name someone else.
            case Actions.Vote when Phase == KaptanPhases.CaptainVote && Ctx.IsPlayer(action.TargetPlayerId)
                                   && action.TargetPlayerId != playerId:
                _captainVotes[playerId] = action.TargetPlayerId!;
                if (_captainVotes.Count == PlayerIds.Count) EndPhaseNow();
                break;
            case Actions.SetAllocation when Phase == KaptanPhases.Distribute && playerId == CaptainId:
                if (!Ctx.IsPlayer(action.TargetPlayerId) || action.Number is not { } n || n < 0) return;
                if (Unallocated + _allocation[action.TargetPlayerId!] - n < 0) return;
                _allocation[action.TargetPlayerId!] = n;
                break;
            case Actions.SubmitDistribution when Phase == KaptanPhases.Distribute && playerId == CaptainId && Unallocated == 0:
                EndPhaseNow();
                break;
            case Actions.Approve when Phase == KaptanPhases.Approval && playerId != CaptainId && action.Flag is { } flag:
                _approvals[playerId] = flag;
                if (_approvals.Count == ApprovalVoterCount) EndPhaseNow();
                break;
        }
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case KaptanPhases.CaptainVote:
                CaptainId = ElectCaptain();
                EnterPhase(KaptanPhases.Distribute, DistributeSeconds);
                break;
            case KaptanPhases.Distribute:
                _allocation[CaptainId!] += Unallocated; // timeout: the remainder goes to the captain
                EnterPhase(KaptanPhases.Approval, ApprovalSeconds);
                break;
            case KaptanPhases.Approval:
                Resolve();
                EnterPhase(KaptanPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case KaptanPhases.Reveal:
                Finish();
                break;
        }
    }

    private string ElectCaptain()
    {
        if (_captainVotes.Count == 0) return Rng.Pick(PlayerIds);
        var counts = _captainVotes.Values.GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
        var max = counts.Values.Max();
        return Rng.Pick(counts.Where(kv => kv.Value == max).Select(kv => kv.Key).OrderBy(id => id).ToList());
    }

    private int AcceptCount => _approvals.Values.Count(v => v);
    private int RejectCount => _approvals.Values.Count(v => !v);

    private void Resolve()
    {
        var captain = CaptainId!;
        Accepted = AcceptCount >= RejectCount;
        Summary.Add($"Kaptan: {Name(captain)}");
        Summary.Add($"Dağılım: {string.Join(", ", PlayerIds.Select(id => $"{Name(id)} {_allocation[id]}"))}");
        if (Accepted.Value)
        {
            foreach (var (id, points) in _allocation) Deltas[id] += points;
            Summary.Add($"Dağılım kabul edildi ({AcceptCount} Kabul, {RejectCount} Red).");
        }
        else
        {
            Deltas[captain] += RejectPenalty;
            Summary.Add($"Dağılım reddedildi ({AcceptCount} Kabul, {RejectCount} Red). Kimse puan almadı, kaptan {RejectPenalty}.");
        }
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var reveal = Phase == KaptanPhases.Reveal;
        return new KaptanView
        {
            Phase = Phase,
            CaptainId = CaptainId,
            Pool = Pool,
            Allocation = new Dictionary<string, int>(_allocation),
            Unallocated = Unallocated,
            YourVoteTargetId = _captainVotes.GetValueOrDefault(playerId),
            YourApproval = _approvals.TryGetValue(playerId, out var a) ? a : null,
            VotedCount = Phase == KaptanPhases.CaptainVote ? _captainVotes.Count : _approvals.Count,
            AcceptCount = reveal ? AcceptCount : null,
            RejectCount = reveal ? RejectCount : null,
            Accepted = reveal ? Accepted : null,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        switch (Phase)
        {
            case KaptanPhases.CaptainVote when !_captainVotes.ContainsKey(botId) && Rng.Chance(0.5):
                HandleAction(botId, new GameActionDto(Actions.Vote, TargetPlayerId: Rng.Pick(OthersThan(botId).ToList())));
                break;
            case KaptanPhases.Distribute when botId == CaptainId && Rng.Chance(0.4):
                BotDistribute(botId);
                break;
            case KaptanPhases.Approval when botId != CaptainId && !_approvals.ContainsKey(botId) && Rng.Chance(0.5):
                var happy = _allocation[botId] > 0 ? 0.8 : 0.3;
                HandleAction(botId, new GameActionDto(Actions.Approve, Flag: Rng.Chance(happy)));
                break;
        }
    }

    private void BotDistribute(string botId)
    {
        var plan = PlayerIds.ToDictionary(id => id, _ => 0);
        plan[botId] = Rng.Next(1, Pool + 1);
        var others = OthersThan(botId).ToList();
        for (var left = Pool - plan[botId]; left > 0; left--) plan[Rng.Pick(others)]++;
        foreach (var id in PlayerIds) HandleAction(botId, new GameActionDto(Actions.SetAllocation, TargetPlayerId: id, Number: 0));
        foreach (var (id, n) in plan) HandleAction(botId, new GameActionDto(Actions.SetAllocation, TargetPlayerId: id, Number: n));
        HandleAction(botId, new GameActionDto(Actions.SubmitDistribution));
    }
}

using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Finals;

/// <summary>
/// Every player tied for the top score narrates in turn. Bets are net: a right guess wins +bet,
/// a wrong guess (or no vote) loses the bet to the narrator.
/// </summary>
public sealed class LiderAviGame : MiniGameBase
{
    public const double BettingSeconds = 20, StorySeconds = 60, VotingSeconds = 15, RevealSeconds = 6;

    private List<string> _narrators = [];
    private readonly Dictionary<string, int> _bets = [];
    private readonly Dictionary<string, bool> _votes = [];
    private Dictionary<string, int>? _revealedDeltas;

    public override GameKind Kind => GameKind.LiderAvi;
    public IReadOnlyList<string> Narrators => _narrators;
    public int NarratorIndex { get; private set; }
    public string NarratorId => _narrators[NarratorIndex];
    public bool CommandIsTruth { get; private set; }

    /// <summary>Series score plus what this game has already changed.</summary>
    public int LiveScore(string playerId) => Ctx.ScoreOf(playerId) + Deltas[playerId];
    public int MaxBet(string playerId) => Math.Max(0, LiveScore(playerId));

    protected override void OnStart()
    {
        var top = Ctx.Players.Max(p => p.Score);
        _narrators = Rng.Shuffled(Ctx.Players.Where(p => p.Score == top).Select(p => p.Id));
        StartNarration(0);
    }

    private void StartNarration(int index)
    {
        NarratorIndex = index;
        CommandIsTruth = Rng.Chance(0.5);
        _bets.Clear();
        _votes.Clear();
        _revealedDeltas = null;
        EnterPhase(LiderAviPhases.Betting, BettingSeconds);
    }

    private int ListenerCount => PlayerIds.Count - 1;

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (playerId == NarratorId) return;
        switch (action.Type)
        {
            case Actions.PlaceBet when Phase == LiderAviPhases.Betting && action.Number is { } n && n >= 0 && n <= MaxBet(playerId):
                _bets[playerId] = n;
                if (_bets.Count == ListenerCount) EndPhaseNow();
                break;
            case Actions.Believe when Phase == LiderAviPhases.Voting && action.Flag is { } flag:
                _votes[playerId] = flag;
                if (_votes.Count == ListenerCount) EndPhaseNow();
                break;
        }
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case LiderAviPhases.Betting:
                EnterPhase(LiderAviPhases.Story, StorySeconds);
                break;
            case LiderAviPhases.Story:
                EnterPhase(LiderAviPhases.Voting, VotingSeconds);
                break;
            case LiderAviPhases.Voting:
                Resolve();
                EnterPhase(LiderAviPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case LiderAviPhases.Reveal when NarratorIndex + 1 < _narrators.Count:
                StartNarration(NarratorIndex + 1);
                break;
            case LiderAviPhases.Reveal:
                Finish();
                break;
        }
    }

    private void Resolve()
    {
        var round = PlayerIds.ToDictionary(id => id, _ => 0);
        int right = 0, wrong = 0;
        foreach (var id in OthersThan(NarratorId))
        {
            var bet = _bets.GetValueOrDefault(id);
            var correct = _votes.TryGetValue(id, out var v) && v == CommandIsTruth;
            if (correct) { round[id] += bet; right++; }
            else { round[id] -= bet; round[NarratorId] += bet; wrong++; }
        }
        foreach (var (id, d) in round) Deltas[id] += d;
        _revealedDeltas = round;

        var kind = CommandIsTruth ? "GERÇEK bir anı anlattı" : "anıyı UYDURDU";
        Summary.Add($"{Name(NarratorId)} {kind}. {right} kişi bildi, {wrong} kişi yanıldı. Lider {Signed(round[NarratorId])} kazandı.");
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var reveal = Phase == LiderAviPhases.Reveal;
        return new LiderAviView
        {
            Phase = Phase,
            NarratorId = NarratorId,
            NarratorIndex = NarratorIndex + 1,
            NarratorCount = _narrators.Count,
            YourCommandIsTruth = playerId == NarratorId ? CommandIsTruth : null,
            YourMaxBet = playerId == NarratorId ? 0 : MaxBet(playerId),
            YourBet = _bets.TryGetValue(playerId, out var b) ? b : null,
            YourVote = _votes.TryGetValue(playerId, out var v) ? v : null,
            BetCount = _bets.Count,
            VotedCount = _votes.Count,
            RevealedTruth = reveal ? CommandIsTruth : null,
            RevealedDeltas = reveal ? new Dictionary<string, int>(_revealedDeltas!) : null,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (botId == NarratorId || !Rng.Chance(0.5)) return;
        if (Phase == LiderAviPhases.Betting && !_bets.ContainsKey(botId))
            HandleAction(botId, new GameActionDto(Actions.PlaceBet, Number: Rng.Next(MaxBet(botId) + 1)));
        else if (Phase == LiderAviPhases.Voting && !_votes.ContainsKey(botId))
            HandleAction(botId, new GameActionDto(Actions.Believe, Flag: Rng.Chance(0.5)));
    }
}

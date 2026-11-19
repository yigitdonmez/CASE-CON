using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class SahteDedektorGame : MiniGameBase
{
    public const double PrepareSeconds = 10, StorySeconds = 45, VotingSeconds = 15, RevealSeconds = 5;

    private readonly HashSet<string> _pastNarrators = [];
    private readonly Dictionary<string, bool> _votes = [];

    public override GameKind Kind => GameKind.SahteDedektor;
    public int Round { get; private set; }
    public int TotalRounds { get; private set; }
    public string NarratorId { get; private set; } = "";
    public bool CommandIsTruth { get; private set; }
    public IReadOnlyCollection<string> PastNarrators => _pastNarrators;

    /// <summary>ceil(log2(n)): 4 → 2, 5..8 → 3.</summary>
    public static int RoundsFor(int playerCount) => (int)Math.Ceiling(Math.Log2(Math.Max(2, playerCount)));

    protected override void OnStart()
    {
        TotalRounds = RoundsFor(PlayerIds.Count);
        StartRound(1);
    }

    private void StartRound(int round)
    {
        Round = round;
        NarratorId = Rng.Pick(PlayerIds.Where(id => !_pastNarrators.Contains(id)).ToList());
        _pastNarrators.Add(NarratorId);
        CommandIsTruth = Rng.Chance(0.5);
        _votes.Clear();
        EnterPhase(SahteDedektorPhases.Prepare, PrepareSeconds);
    }

    private int ListenerCount => PlayerIds.Count - 1;

    protected override void OnAction(string playerId, GameActionDto action)
    {
        switch (action.Type)
        {
            case Actions.NarratorReady when Phase == SahteDedektorPhases.Prepare && playerId == NarratorId:
                EndPhaseNow();
                break;
            case Actions.Believe when Phase == SahteDedektorPhases.Voting && playerId != NarratorId && action.Flag is { } flag:
                _votes[playerId] = flag;
                if (_votes.Count == ListenerCount) EndPhaseNow();
                break;
        }
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case SahteDedektorPhases.Prepare:
                EnterPhase(SahteDedektorPhases.Story, StorySeconds);
                break;
            case SahteDedektorPhases.Story:
                EnterPhase(SahteDedektorPhases.Voting, VotingSeconds);
                break;
            case SahteDedektorPhases.Voting:
                ScoreRound();
                EnterPhase(SahteDedektorPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case SahteDedektorPhases.Reveal when Round < TotalRounds:
                StartRound(Round + 1);
                break;
            case SahteDedektorPhases.Reveal:
                Finish();
                break;
        }
    }

    private void ScoreRound()
    {
        var right = _votes.Where(kv => kv.Value == CommandIsTruth).Select(kv => kv.Key).ToList();
        var fooled = _votes.Count - right.Count;
        foreach (var id in right) Deltas[id] += 1;
        Deltas[NarratorId] += fooled;
        var kind = CommandIsTruth ? "GERÇEK bir anı anlattı" : "anıyı UYDURDU";
        Summary.Add($"{Round}. tur: {Name(NarratorId)} {kind}. {right.Count} kişi bildi, {fooled} kişi kandırıldı.");
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var reveal = Phase == SahteDedektorPhases.Reveal;
        return new SahteDedektorView
        {
            Phase = Phase,
            Round = Round,
            TotalRounds = TotalRounds,
            NarratorId = NarratorId,
            YourCommandIsTruth = playerId == NarratorId ? CommandIsTruth : null,
            YourVote = _votes.TryGetValue(playerId, out var v) ? v : null,
            VotedCount = _votes.Count,
            RevealedTruth = reveal ? CommandIsTruth : null,
            RevealedVotes = reveal ? new Dictionary<string, bool>(_votes) : null,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == SahteDedektorPhases.Prepare && botId == NarratorId && Rng.Chance(0.5))
            HandleAction(botId, new GameActionDto(Actions.NarratorReady));
        else if (Phase == SahteDedektorPhases.Voting && botId != NarratorId && !_votes.ContainsKey(botId) && Rng.Chance(0.5))
            HandleAction(botId, new GameActionDto(Actions.Believe, Flag: Rng.Chance(0.5)));
    }
}

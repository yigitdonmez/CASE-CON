using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class OrtaklikGame : MiniGameBase
{
    public const double TalkSeconds = 15, ChooseSeconds = 8, RevealSeconds = 4;
    public const int TotalRounds = 3;

    private List<string?> _circle = [];
    private List<PairDto> _pairs = [];
    private readonly Dictionary<string, string> _choices = [];
    private List<PairResultDto>? _roundResults;
    private readonly Dictionary<string, (int Share, int Steal)> _stats = [];

    public override GameKind Kind => GameKind.Ortaklik;
    public int Round { get; private set; }
    public IReadOnlyList<PairDto> CurrentPairs => _pairs;

    public static (int A, int B) Payoff(string a, string b) => (a, b) switch
    {
        (Choices.Paylas, Choices.Paylas) => (1, 1),
        (Choices.Cal, Choices.Paylas) => (2, -1),
        (Choices.Paylas, Choices.Cal) => (-1, 2),
        _ => (-2, -2),
    };

    protected override void OnStart()
    {
        _circle = Rng.Shuffled(PlayerIds).Cast<string?>().ToList();
        // A null "bye" seat is pinned so the sit-out rotates through everyone.
        if (_circle.Count % 2 == 1) _circle.Insert(0, null);
        foreach (var id in PlayerIds) _stats[id] = (0, 0);
        StartRound(1);
    }

    private void StartRound(int round)
    {
        Round = round;
        _pairs = BuildPairs(_circle, round - 1);
        _choices.Clear();
        _roundResults = null;
        EnterPhase(OrtaklikPhases.Talk, TalkSeconds);
    }

    /// <summary>Circle method: first seat fixed, others rotate. Unique pairings for (m-1) rounds, then repeats.</summary>
    public static List<PairDto> BuildPairs(IReadOnlyList<string?> circle, int roundIndex)
    {
        var m = circle.Count;
        var rest = circle.Skip(1).ToList();
        var shift = roundIndex % (m - 1);
        var rotated = rest.Skip(rest.Count - shift).Concat(rest.Take(rest.Count - shift)).ToList();
        var seats = new List<string?> { circle[0] };
        seats.AddRange(rotated);

        var pairs = new List<PairDto>();
        for (var i = 0; i < m / 2; i++)
        {
            var a = seats[i];
            var b = seats[m - 1 - i];
            if (a is not null && b is not null) pairs.Add(new PairDto(a, b));
        }
        return pairs;
    }

    private string? PartnerOf(string id) =>
        _pairs.FirstOrDefault(p => p.PlayerAId == id)?.PlayerBId ?? _pairs.FirstOrDefault(p => p.PlayerBId == id)?.PlayerAId;

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Choose || Phase != OrtaklikPhases.Choose) return;
        if (action.Choice is not (Choices.Paylas or Choices.Cal) || PartnerOf(playerId) is null) return;
        _choices[playerId] = action.Choice;
        if (_choices.Count == _pairs.Count * 2) EndPhaseNow();
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case OrtaklikPhases.Talk:
                EnterPhase(OrtaklikPhases.Choose, ChooseSeconds);
                break;
            case OrtaklikPhases.Choose:
                ResolveRound();
                EnterPhase(OrtaklikPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case OrtaklikPhases.Reveal when Round < TotalRounds:
                StartRound(Round + 1);
                break;
            case OrtaklikPhases.Reveal:
                WriteSummary();
                Finish();
                break;
        }
    }

    private void ResolveRound()
    {
        _roundResults = [];
        foreach (var pair in _pairs)
        {
            var ca = _choices.GetValueOrDefault(pair.PlayerAId, Choices.Paylas);
            var cb = _choices.GetValueOrDefault(pair.PlayerBId, Choices.Paylas);
            var (da, db) = Payoff(ca, cb);
            Deltas[pair.PlayerAId] += da;
            Deltas[pair.PlayerBId] += db;
            Count(pair.PlayerAId, ca);
            Count(pair.PlayerBId, cb);
            _roundResults.Add(new PairResultDto(pair.PlayerAId, ca, da, pair.PlayerBId, cb, db));
        }
    }

    private void Count(string id, string choice)
    {
        var (share, steal) = _stats[id];
        _stats[id] = choice == Choices.Cal ? (share, steal + 1) : (share + 1, steal);
    }

    private void WriteSummary()
    {
        Summary.Add($"{TotalRounds} eşleşme oynandı.");
        foreach (var id in PlayerIds.OrderByDescending(id => Deltas[id]))
        {
            var (share, steal) = _stats[id];
            Summary.Add($"{Name(id)}: {share} Paylaş, {steal} Çal → {Signed(Deltas[id])}");
        }
    }

    protected override GameViewDto CreateView(string playerId) => new OrtaklikView
    {
        Phase = Phase,
        Round = Round,
        TotalRounds = TotalRounds,
        Pairs = _pairs.ToList(),
        YourPartnerId = PartnerOf(playerId),
        YourChoice = _choices.GetValueOrDefault(playerId),
        RoundResults = Phase == OrtaklikPhases.Reveal ? _roundResults?.ToList() : null,
        YourTotal = Deltas.GetValueOrDefault(playerId),
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == OrtaklikPhases.Choose && !_choices.ContainsKey(botId) && Rng.Chance(0.6))
            HandleAction(botId, new GameActionDto(Actions.Choose, Choice: Rng.Chance(0.3) ? Choices.Cal : Choices.Paylas));
    }
}

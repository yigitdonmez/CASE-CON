using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Finals;

/// <summary>Russian roulette with 10 chambers and no re-spin: round r fires with chance 1/(11-r).</summary>
public sealed class SonTetikGame : MiniGameBase
{
    public const double DecideSeconds = 15, TriggerSeconds = 3, EndedSeconds = 5;
    public const int Chambers = 10;

    private readonly Dictionary<string, string> _status = [];
    private readonly Dictionary<string, int> _banks = [];
    private readonly Dictionary<string, string> _choices = [];
    private bool? _lastBanged;

    public override GameKind Kind => GameKind.SonTetik;
    public int Round { get; private set; }
    public int ChambersLeft => Chambers + 1 - Round;
    public IReadOnlyDictionary<string, string> Statuses => _status;
    public IReadOnlyDictionary<string, int> Banks => _banks;

    /// <summary>Test hook: decides whether the trigger fires. Default rolls 1/ChambersLeft.</summary>
    public Func<int, bool>? BangOverride { get; set; }

    protected override void OnStart()
    {
        foreach (var id in PlayerIds)
        {
            _status[id] = SonTetikStatus.Active;
            _banks[id] = 0;
        }
        StartRound(1);
    }

    private IEnumerable<string> Active => PlayerIds.Where(id => _status[id] == SonTetikStatus.Active);

    private void StartRound(int round)
    {
        Round = round;
        _choices.Clear();
        EnterPhase(SonTetikPhases.Decide, DecideSeconds);
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Choose || Phase != SonTetikPhases.Decide) return;
        if (_status[playerId] != SonTetikStatus.Active || action.Choice is not (Choices.Devam or Choices.Dur)) return;
        _choices[playerId] = action.Choice;
        if (Active.All(_choices.ContainsKey)) EndPhaseNow();
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case SonTetikPhases.Decide:
                PullTrigger();
                break;
            case SonTetikPhases.Trigger when _lastBanged == false && Active.Any():
                StartRound(Round + 1);
                break;
            case SonTetikPhases.Trigger:
                EndGame();
                break;
            case SonTetikPhases.Ended:
                Finish();
                break;
        }
    }

    private void PullTrigger()
    {
        // Default for no choice: Dur.
        var goers = Active.Where(id => _choices.GetValueOrDefault(id, Choices.Dur) == Choices.Devam).ToList();
        foreach (var id in Active.Except(goers).ToList()) _status[id] = SonTetikStatus.Stopped;

        if (goers.Count == 0)
        {
            EndGame();
            return;
        }

        var bang = BangOverride?.Invoke(Round) ?? Rng.Next(ChambersLeft) == 0;
        _lastBanged = bang;
        foreach (var id in goers)
        {
            if (bang)
            {
                _status[id] = SonTetikStatus.Dead;
                _banks[id] = 0;
            }
            else _banks[id] += 1;
        }
        EnterPhase(SonTetikPhases.Trigger, TriggerSeconds);
        Ctx.Emit(bang ? EventKinds.TriggerBang : EventKinds.TriggerClick, new() { ["round"] = Round.ToString() });
        if (bang) Summary.Add($"{Round}. turda silah patladı! Devam edenler her şeyini kaybetti: {string.Join(", ", goers.Select(Name))}");
    }

    private void EndGame()
    {
        if (_lastBanged != true) Summary.Add($"Silah patlamadı; son tur: {Round}.");
        foreach (var id in PlayerIds)
        {
            Deltas[id] = _banks[id];
            var label = _status[id] == SonTetikStatus.Dead ? "vuruldu" : "durdu";
            Summary.Add($"{Name(id)} {label}: {Signed(_banks[id])}");
        }
        EnterPhase(SonTetikPhases.Ended, EndedSeconds);
        EmitReveal();
    }

    protected override GameViewDto CreateView(string playerId) => new SonTetikView
    {
        Phase = Phase,
        Round = Round,
        ChambersLeft = ChambersLeft,
        Statuses = new Dictionary<string, string>(_status),
        Banks = new Dictionary<string, int>(_banks),
        YourChoice = _choices.GetValueOrDefault(playerId),
        LastTriggerBanged = _lastBanged,
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase != SonTetikPhases.Decide || _status[botId] != SonTetikStatus.Active || _choices.ContainsKey(botId) || !Rng.Chance(0.6)) return;
        var keepGoing = Rng.Chance(Math.Max(0.1, 0.85 - 0.1 * Round));
        HandleAction(botId, new GameActionDto(Actions.Choose, Choice: keepGoing ? Choices.Devam : Choices.Dur));
    }
}

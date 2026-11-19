using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

/// <summary>
/// Parmak İzi: the interrogation lamp lights up at a random moment; the fastest tap wins the round (+1), anyone
/// who taps before the lamp leaves a fingerprint (−1). A few rounds, points add up.
///
/// Fairness on a shared table: the lamp time is sent ahead as server time and each phone lights it on its own
/// synced clock; the phone measures the reaction (ms since its lamp lit). The server only rejects presses that
/// arrive clearly before the lamp, or faster than a human can react.
/// </summary>
public sealed class ParmakIziGame : MiniGameBase
{
    public const int Rounds = 3;
    public const double MinDarkSeconds = 2, MaxDarkSeconds = 6, WindowSeconds = 3, RevealSeconds = 4;
    /// <summary>Reactions faster than this are anticipation, not reaction: counted as a false start.</summary>
    public const int MinHumanMs = 90;
    /// <summary>Clock-sync slack: a "not early" press arriving more than this before the lamp is still early.</summary>
    public static readonly TimeSpan EarlySlack = TimeSpan.FromMilliseconds(400);
    public const int MaxMs = 5000;

    private int _round;
    private DateTimeOffset _lightAt, _roundEnd;
    private readonly Dictionary<string, PressDto> _presses = [];
    private readonly Dictionary<string, double> _botDelay = [];
    private List<RoundPressDto> _lastRound = [];

    public override GameKind Kind => GameKind.ParmakIzi;
    public int Round => _round;
    public DateTimeOffset LightAt => _lightAt;

    protected override void OnStart() => StartRound();

    private void StartRound()
    {
        _round++;
        _presses.Clear();
        _lightAt = Now + TimeSpan.FromSeconds(Rng.Between(MinDarkSeconds, MaxDarkSeconds));
        _roundEnd = _lightAt + TimeSpan.FromSeconds(WindowSeconds);
        foreach (var id in PlayerIds)
            _botDelay[id] = Rng.Chance(0.06) ? -Rng.Between(0.3, 1.2) : Rng.Between(0.25, 0.7);
        // Untimed on purpose: a visible countdown would give away when the lamp lights. OnTick ends the round.
        EnterPhase(ParmakIziPhases.Armed, null);
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Press || Phase != ParmakIziPhases.Armed || _presses.ContainsKey(playerId)) return;

        var early = action.Flag == false || Now < _lightAt - EarlySlack;
        int? ms = null;
        if (!early)
        {
            ms = Math.Clamp(action.Number ?? (int)(Now - _lightAt).TotalMilliseconds, 0, MaxMs);
            if (ms < MinHumanMs) { early = true; ms = null; }
        }
        _presses[playerId] = new PressDto(ms, early);
        Ctx.Emit(EventKinds.Pressed, new() { ["playerId"] = playerId });
        if (_presses.Count == PlayerIds.Count) EndRound();
    }

    protected override void OnTick(DateTimeOffset now)
    {
        if (Phase == ParmakIziPhases.Armed && now >= _roundEnd) EndRound();
    }

    private void EndRound()
    {
        var valid = _presses.Where(p => !p.Value.Early).OrderBy(p => p.Value.Ms).ToList();
        var fastest = valid.Count == 0 ? [] : valid.TakeWhile(p => p.Value.Ms == valid[0].Value.Ms).Select(p => p.Key).ToList();
        foreach (var id in fastest) Deltas[id] += 1;
        var early = _presses.Where(p => p.Value.Early).Select(p => p.Key).ToList();
        foreach (var id in early) Deltas[id] -= 1;

        _lastRound =
        [
            .. valid.Select(p => new RoundPressDto(p.Key, p.Value.Ms, false, fastest.Contains(p.Key))),
            .. early.Select(id => new RoundPressDto(id, null, true, false)),
            .. PlayerIds.Where(id => !_presses.ContainsKey(id)).Select(id => new RoundPressDto(id, null, false, false)),
        ];

        var line = fastest.Count == 0
            ? $"{_round}. tur: kimse zamanında basmadı."
            : $"{_round}. tur: en hızlı {string.Join(", ", fastest.Select(Name))} ({valid[0].Value.Ms} ms, +1)";
        if (early.Count > 0) line += $" · erken basan: {string.Join(", ", early.Select(Name))} (−1)";
        Summary.Add(line);

        EnterPhase(ParmakIziPhases.Reveal, RevealSeconds);
        EmitReveal();
    }

    protected override void OnPhaseEnd()
    {
        if (Phase != ParmakIziPhases.Reveal) return;
        if (_round < Rounds) StartRound();
        else Finish();
    }

    protected override GameViewDto CreateView(string playerId) => new ParmakIziView
    {
        Phase = Phase,
        Round = _round,
        TotalRounds = Rounds,
        LightAt = Phase == ParmakIziPhases.Armed ? _lightAt : null,
        YourPress = _presses.GetValueOrDefault(playerId),
        PressedCount = _presses.Count,
        Presses = Phase == ParmakIziPhases.Reveal ? _lastRound.ToList() : [],
        Tally = new Dictionary<string, int>(Deltas),
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase != ParmakIziPhases.Armed || _presses.ContainsKey(botId)) return;
        var delay = _botDelay.GetValueOrDefault(botId, 0.4);
        if (now < _lightAt + TimeSpan.FromSeconds(delay)) return;
        var early = now < _lightAt;
        HandleAction(botId, new GameActionDto(Actions.Press, Flag: !early,
            Number: early ? null : (int)(now - _lightAt).TotalMilliseconds));
    }
}

using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class AzinlikGame : MiniGameBase
{
    public const double TalkSeconds = 20, ChooseSeconds = 10, FlipSeconds = 4, RevealSeconds = 6;
    public const int WinPoints = 2;
    public static readonly string[] Options = [Choices.A, Choices.B, Choices.C];

    private readonly Dictionary<string, string> _choices = [];
    private List<string>? _winning;

    public override GameKind Kind => GameKind.Azinlik;

    /// <summary>Options picked at least once that share the minimum count.</summary>
    public static List<string> WinningOptions(IEnumerable<string> picks)
    {
        var counts = picks.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        if (counts.Count == 0) return [];
        var min = counts.Values.Min();
        return Options.Where(o => counts.GetValueOrDefault(o) == min).ToList();
    }

    protected override void OnStart() => EnterPhase(AzinlikPhases.Talk, TalkSeconds);

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Choose || Phase != AzinlikPhases.Choose || !Options.Contains(action.Choice)) return;
        _choices[playerId] = action.Choice!;
        if (_choices.Count == PlayerIds.Count) EndPhaseNow();
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case AzinlikPhases.Talk:
                EnterPhase(AzinlikPhases.Choose, ChooseSeconds);
                break;
            case AzinlikPhases.Choose:
                EnterPhase(AzinlikPhases.Flip, FlipSeconds);
                break;
            case AzinlikPhases.Flip:
                Score();
                EnterPhase(AzinlikPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case AzinlikPhases.Reveal:
                Finish();
                break;
        }
    }

    private void Score()
    {
        _winning = WinningOptions(_choices.Values);
        foreach (var (id, choice) in _choices)
            if (_winning.Contains(choice)) Deltas[id] += WinPoints;

        foreach (var option in Options)
        {
            var who = _choices.Where(kv => kv.Value == option).Select(kv => Name(kv.Key)).ToList();
            Summary.Add($"{option}: {(who.Count == 0 ? "kimse" : string.Join(", ", who))}");
        }
        var silent = PlayerIds.Where(id => !_choices.ContainsKey(id)).Select(Name).ToList();
        if (silent.Count > 0) Summary.Add($"Seçim yapmayanlar: {string.Join(", ", silent)}");
        Summary.Add(_winning.Count == 0
            ? "Kimse seçim yapmadı, kimse puan almadı."
            : $"Azınlıkta kalan: {string.Join(", ", _winning)} → seçenler +{WinPoints}");
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var reveal = Phase == AzinlikPhases.Reveal;
        return new AzinlikView
        {
            Phase = Phase,
            YourChoice = _choices.GetValueOrDefault(playerId),
            ChosenCount = _choices.Count,
            RevealedChoices = reveal ? new Dictionary<string, string>(_choices) : null,
            WinningOptions = reveal ? _winning?.ToList() : null,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == AzinlikPhases.Choose && !_choices.ContainsKey(botId) && Rng.Chance(0.6))
            HandleAction(botId, new GameActionDto(Actions.Choose, Choice: Rng.Pick(Options)));
    }
}

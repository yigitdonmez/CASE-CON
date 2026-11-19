using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class SoygunGame : MiniGameBase
{
    public const double TalkSeconds = 60, ChooseSeconds = 10, RevealSeconds = 6;

    private readonly Dictionary<string, string> _choices = [];
    private Dictionary<string, string>? _final;

    public override GameKind Kind => GameKind.Soygun;

    protected override void OnStart() => EnterPhase(SoygunPhases.Talk, TalkSeconds);

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Choose || Phase != SoygunPhases.Choose) return;
        if (action.Choice is not (Choices.Katil or Choices.Sabote)) return;
        _choices[playerId] = action.Choice;
        if (_choices.Count == PlayerIds.Count) EndPhaseNow();
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case SoygunPhases.Talk:
                EnterPhase(SoygunPhases.Choose, ChooseSeconds);
                break;
            case SoygunPhases.Choose:
                Score();
                EnterPhase(SoygunPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case SoygunPhases.Reveal:
                Finish();
                break;
        }
    }

    private void Score()
    {
        // Default for players who did not choose: Katıl.
        _final = PlayerIds.ToDictionary(id => id, id => _choices.GetValueOrDefault(id, Choices.Katil));
        var saboteurs = _final.Where(kv => kv.Value == Choices.Sabote).Select(kv => kv.Key).ToList();
        switch (saboteurs.Count)
        {
            case 0:
                foreach (var id in PlayerIds) Deltas[id] += 1;
                Summary.Add("Herkes soyguna katıldı! Herkes +1.");
                break;
            case 1:
                Deltas[saboteurs[0]] += 3;
                Summary.Add($"Tek sabotajcı: {Name(saboteurs[0])} (+3). Diğerleri eli boş döndü.");
                break;
            default:
                foreach (var id in saboteurs) Deltas[id] -= 1;
                Summary.Add($"Birden fazla sabotajcı vardı: {string.Join(", ", saboteurs.Select(Name))}. Soygun battı, sabote edenler -1.");
                break;
        }
    }

    protected override GameViewDto CreateView(string playerId) => new SoygunView
    {
        Phase = Phase,
        YourChoice = _choices.GetValueOrDefault(playerId),
        ChosenCount = _choices.Count,
        RevealedChoices = Phase == SoygunPhases.Reveal ? new Dictionary<string, string>(_final!) : null,
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == SoygunPhases.Choose && !_choices.ContainsKey(botId) && Rng.Chance(0.6))
            HandleAction(botId, new GameActionDto(Actions.Choose, Choice: Rng.Chance(0.2) ? Choices.Sabote : Choices.Katil));
    }
}

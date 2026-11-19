using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Finals;

public sealed class SonKasaGame : MiniGameBase
{
    public const double DepositSeconds = 20, TalkSeconds = 60, ChooseSeconds = 10, RevealSeconds = 6;

    private readonly Dictionary<string, int> _deposits = [];
    private readonly Dictionary<string, string> _choices = [];
    private Dictionary<string, string>? _finalChoices;

    public override GameKind Kind => GameKind.SonKasa;
    public int VaultTotal => _deposits.Values.Sum();
    public int MaxDeposit(string playerId) => Math.Max(0, Ctx.ScoreOf(playerId));

    protected override void OnStart() => EnterPhase(SonKasaPhases.Deposit, DepositSeconds);

    protected override void OnAction(string playerId, GameActionDto action)
    {
        switch (action.Type)
        {
            case Actions.PlaceBet when Phase == SonKasaPhases.Deposit && action.Number is { } n && n >= 0 && n <= MaxDeposit(playerId):
                _deposits[playerId] = n;
                if (_deposits.Count == PlayerIds.Count) EndPhaseNow();
                break;
            case Actions.Choose when Phase == SonKasaPhases.Choose && action.Choice is Choices.Paylas or Choices.Kac:
                _choices[playerId] = action.Choice;
                if (_choices.Count == PlayerIds.Count) EndPhaseNow();
                break;
        }
    }

    protected override void OnPhaseEnd()
    {
        switch (Phase)
        {
            case SonKasaPhases.Deposit:
                EnterPhase(SonKasaPhases.Talk, TalkSeconds);
                break;
            case SonKasaPhases.Talk:
                EnterPhase(SonKasaPhases.Choose, ChooseSeconds);
                break;
            case SonKasaPhases.Choose:
                Resolve();
                EnterPhase(SonKasaPhases.Reveal, RevealSeconds);
                EmitReveal();
                break;
            case SonKasaPhases.Reveal:
                Finish();
                break;
        }
    }

    private int DepositOf(string id) => _deposits.GetValueOrDefault(id);

    private void Resolve()
    {
        _finalChoices = PlayerIds.ToDictionary(id => id, id => _choices.GetValueOrDefault(id, Choices.Paylas));
        var runners = _finalChoices.Where(kv => kv.Value == Choices.Kac).Select(kv => kv.Key).ToList();
        var vault = VaultTotal;
        Summary.Add($"Kasada toplam {vault} puan vardı.");
        switch (runners.Count)
        {
            case 0:
                foreach (var id in PlayerIds) Deltas[id] += DepositOf(id);
                Summary.Add("Herkes paylaştı! Herkes koyduğunun 2 katını geri aldı.");
                break;
            case 1:
                var runner = runners[0];
                foreach (var id in PlayerIds) Deltas[id] -= DepositOf(id);
                Deltas[runner] += vault;
                Summary.Add($"{Name(runner)} kasayla kaçtı ve {vault} puanın hepsini aldı!");
                break;
            default:
                foreach (var id in PlayerIds) Deltas[id] -= DepositOf(id);
                Summary.Add($"Birden fazla kişi kaçtı ({string.Join(", ", runners.Select(Name))}). Kasa yandı, herkes koyduğunu kaybetti.");
                break;
        }
        foreach (var id in PlayerIds)
            Summary.Add($"{Name(id)}: {DepositOf(id)} koydu, {(_finalChoices[id] == Choices.Kac ? "Kaç" : "Paylaş")} dedi.");
    }

    protected override GameViewDto CreateView(string playerId)
    {
        var reveal = Phase == SonKasaPhases.Reveal;
        return new SonKasaView
        {
            Phase = Phase,
            YourMaxDeposit = MaxDeposit(playerId),
            YourDeposit = _deposits.TryGetValue(playerId, out var d) ? d : null,
            // The live total would reveal individual deposits as they happen, so it is shown after Deposit.
            VaultTotal = Phase == SonKasaPhases.Deposit ? 0 : VaultTotal,
            DepositedCount = _deposits.Count,
            YourChoice = _choices.GetValueOrDefault(playerId),
            ChosenCount = _choices.Count,
            RevealedChoices = reveal ? new Dictionary<string, string>(_finalChoices!) : null,
            RevealedDeltas = reveal ? new Dictionary<string, int>(Deltas) : null,
        };
    }

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (!Rng.Chance(0.5)) return;
        if (Phase == SonKasaPhases.Deposit && !_deposits.ContainsKey(botId))
            HandleAction(botId, new GameActionDto(Actions.PlaceBet, Number: Rng.Next(MaxDeposit(botId) + 1)));
        else if (Phase == SonKasaPhases.Choose && !_choices.ContainsKey(botId))
            HandleAction(botId, new GameActionDto(Actions.Choose, Choice: Rng.Chance(0.25) ? Choices.Kac : Choices.Paylas));
    }
}

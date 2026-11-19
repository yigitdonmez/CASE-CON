using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Data;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class AcikArtirmaGame(AuctionItem? fixedItem = null) : MiniGameBase
{
    public const double FirstWindowSeconds = 30, AfterBidSeconds = 15;
    public const int Step = 10, BuyerPoints = 3;
    /// <summary>True value = estimate × random factor in this range (rounded to 10).</summary>
    public const double MinFactor = 0.6, MaxFactor = 1.4;

    private readonly List<BidDto> _bids = [];
    private readonly Dictionary<string, int> _botLimits = [];

    public override GameKind Kind => GameKind.AcikArtirma;
    public AuctionItem Item { get; private set; } = null!;
    /// <summary>Hidden true value. Item.Value is only the public estimate.</summary>
    public int TrueValue { get; private set; }
    public string HintedPlayerId { get; private set; } = "";
    public int HintLow { get; private set; }
    public int HintHigh { get; private set; }
    public int CurrentBid => _bids.Count == 0 ? 0 : _bids[^1].Amount;
    public string? CurrentBidderId => _bids.Count == 0 ? null : _bids[^1].PlayerId;

    protected override void OnStart()
    {
        Item = fixedItem ?? Rng.Pick(GamePools.AuctionItems);
        // A fixed item (tests) keeps its value exactly; otherwise the value drifts around the estimate.
        TrueValue = fixedItem is not null ? Item.Value : MakeTrueValue(Item.Value, Rng);
        HintedPlayerId = Rng.Pick(PlayerIds);
        (HintLow, HintHigh) = MakeHint(TrueValue, Rng);
        EnterPhase(AcikArtirmaPhases.Bidding, FirstWindowSeconds);
    }

    /// <summary>A range ~30-50% of the value wide that contains the value, positioned off-center at random.</summary>
    public static (int Low, int High) MakeHint(int value, Random rng)
    {
        var width = Math.Max(20, RoundTo10(value * rng.Between(0.3, 0.5)));
        var position = rng.Between(0.15, 0.85);
        var low = Math.Max(0, (int)Math.Floor((value - width * position) / 10.0) * 10);
        var high = Math.Max(low + width, value + 10);
        return (low, high);
    }

    public static int MakeTrueValue(int estimate, Random rng) =>
        Math.Max(10, RoundTo10(estimate * rng.Between(MinFactor, MaxFactor)));

    private static int RoundTo10(double x) => (int)Math.Round(x / 10.0) * 10;

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Bid || Phase != AcikArtirmaPhases.Bidding || playerId == CurrentBidderId) return;
        var amount = CurrentBid + Step;
        _bids.Add(new BidDto(playerId, amount, Now));
        PhaseEndsAt = Now + TimeSpan.FromSeconds(Scaled(AfterBidSeconds));
        PhaseSeconds = Scaled(AfterBidSeconds);
        Ctx.Emit(EventKinds.BidPlaced, new() { ["playerId"] = playerId, ["amount"] = amount.ToString() });
    }

    protected override void OnPhaseEnd()
    {
        Score();
        EmitReveal();
        Finish();
    }

    private void Score()
    {
        var value = TrueValue;
        Summary.Add($"Eşya: {Item.Emoji} {Item.Name} (tahmini değer {Item.Value})");
        Summary.Add($"Gerçek değer {value} idi.");
        Summary.Add($"İpucu {Name(HintedPlayerId)} adlı oyuncudaydı: {HintLow} - {HintHigh} arası.");

        if (_bids.Count == 0)
        {
            Summary.Add("Kimse teklif vermedi, kimse puan almadı.");
            return;
        }

        var winner = CurrentBidderId!;
        var top = CurrentBid;
        if (top < value)
        {
            Deltas[winner] += BuyerPoints;
            Summary.Add($"{Name(winner)} {top} teklifle aldı: değerinin altında! (+{BuyerPoints})");
        }
        else if (top > value)
        {
            Deltas[winner] -= BuyerPoints;
            Summary.Add($"{Name(winner)} {top} teklifle aldı: değerinin üstünde! (-{BuyerPoints})");
            var bestBelow = _bids.Where(b => b.Amount <= value).MaxBy(b => b.Amount);
            if (bestBelow is not null)
            {
                Deltas[bestBelow.PlayerId] += 1;
                Summary.Add($"Değeri aşmayan en yüksek teklif: {Name(bestBelow.PlayerId)}, {bestBelow.Amount} (+1)");
            }
        }
        else
        {
            Summary.Add($"{Name(winner)} tam {top} teklif verdi: değere eşit, kimse puan almadı.");
        }
    }

    protected override GameViewDto CreateView(string playerId) => new AcikArtirmaView
    {
        Phase = Phase,
        ItemName = Item.Name,
        ItemEmoji = Item.Emoji,
        EstimatedPrice = Item.Value,
        YourHint = playerId == HintedPlayerId ? $"{HintLow} - {HintHigh} arası" : null,
        CurrentBid = CurrentBid,
        CurrentBidderId = CurrentBidderId,
        Bids = _bids.ToList(),
        BidStep = Step,
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (!_botLimits.TryGetValue(botId, out var limit))
        {
            // Bots only "feel" the value: the hinted bot guesses inside its range, others guess loosely.
            limit = botId == HintedPlayerId
                ? RoundTo10(Rng.Between(HintLow, HintHigh))
                : RoundTo10(Item.Value * Rng.Between(0.5, 1.3));
            _botLimits[botId] = limit;
        }
        if (botId != CurrentBidderId && CurrentBid + Step <= limit && Rng.Chance(0.4))
            HandleAction(botId, new GameActionDto(Actions.Bid));
    }
}

using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Data;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games.Middle;

public sealed class FarkliEmojiGame : MiniGameBase
{
    public const double DiscussSeconds = 120, VotingSeconds = 20;

    private readonly Dictionary<string, string> _votes = [];

    public override GameKind Kind => GameKind.FarkliEmoji;
    public string OddPlayerId { get; private set; } = "";
    public string CommonEmoji { get; private set; } = "";
    public string OddEmoji { get; private set; } = "";

    protected override void OnStart()
    {
        var pair = Rng.Pick(GamePools.EmojiPairs);
        (CommonEmoji, OddEmoji) = Rng.Chance(0.5) ? (pair.Common, pair.Odd) : (pair.Odd, pair.Common);
        OddPlayerId = Rng.Pick(PlayerIds);
        EnterPhase(FarkliEmojiPhases.Discuss, DiscussSeconds);
    }

    protected override void OnAction(string playerId, GameActionDto action)
    {
        if (action.Type != Actions.Vote || Phase != FarkliEmojiPhases.Voting) return;
        if (!Ctx.IsPlayer(action.TargetPlayerId) || action.TargetPlayerId == playerId) return;
        _votes[playerId] = action.TargetPlayerId!;
        if (_votes.Count == PlayerIds.Count) EndPhaseNow();
    }

    protected override void OnPhaseEnd()
    {
        if (Phase == FarkliEmojiPhases.Discuss)
        {
            EnterPhase(FarkliEmojiPhases.Voting, VotingSeconds);
            return;
        }
        Score();
        EmitReveal();
        Finish();
    }

    private void Score()
    {
        var counts = _votes.Values.GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
        var oddVotes = counts.GetValueOrDefault(OddPlayerId);
        var found = oddVotes > 0 && counts.Where(kv => kv.Key != OddPlayerId).All(kv => kv.Value < oddVotes);

        Summary.Add($"Herkeste {CommonEmoji} vardı.");
        Summary.Add($"Farklı emojiyi ({OddEmoji}) gören: {Name(OddPlayerId)} ({oddVotes} oy aldı)");
        if (found)
        {
            var finders = _votes.Where(kv => kv.Value == OddPlayerId).Select(kv => kv.Key).ToList();
            foreach (var id in finders) Deltas[id] += 1;
            Summary.Add($"Farklı olan bulundu! Doğru oy verenler +1: {string.Join(", ", finders.Select(Name))}");
        }
        else
        {
            Deltas[OddPlayerId] += 2;
            Summary.Add($"Farklı olan bulunamadı, {Name(OddPlayerId)} +2 aldı.");
        }
    }

    protected override GameViewDto CreateView(string playerId) => new FarkliEmojiView
    {
        Phase = Phase,
        YourEmoji = playerId == OddPlayerId ? OddEmoji : CommonEmoji,
        YourVoteTargetId = _votes.GetValueOrDefault(playerId),
        VotedCount = _votes.Count,
    };

    protected override void OnBotAct(string botId, DateTimeOffset now)
    {
        if (Phase == FarkliEmojiPhases.Voting && !_votes.ContainsKey(botId) && Rng.Chance(0.5))
            HandleAction(botId, new GameActionDto(Actions.Vote, TargetPlayerId: Rng.Pick(OthersThan(botId).ToList())));
    }
}

using ProjectTrust.Server.Games.Data;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.FarkliEmojiGame>;

namespace ProjectTrust.Server.Tests.Games;

public class FarkliEmojiTests
{
    private static (H h, string odd, List<string> normal) Setup(int players = 5, int seed = 3)
    {
        var h = new H(new FarkliEmojiGame(), players, seed);
        var odd = h.Game.OddPlayerId;
        return (h, odd, h.Ids.Where(id => id != odd).ToList());
    }

    private static GameActionDto Vote(string target) => H.A(Actions.Vote, target: target);

    [Fact]
    public void Emojis_differ_only_for_odd_player()
    {
        var (h, odd, normal) = Setup();
        Assert.NotEqual(h.Game.CommonEmoji, h.Game.OddEmoji);
        Assert.Equal(h.Game.OddEmoji, h.View<FarkliEmojiView>(odd).YourEmoji);
        Assert.All(normal, id => Assert.Equal(h.Game.CommonEmoji, h.View<FarkliEmojiView>(id).YourEmoji));
        Assert.True(GamePools.EmojiPairs.Count >= 25);
    }

    [Fact]
    public void Odd_player_choice_is_spread_over_players()
    {
        var picked = Enumerable.Range(0, 200).Select(seed => new H(new FarkliEmojiGame(), 4, seed).Game.OddPlayerId).ToHashSet();
        Assert.Equal(4, picked.Count);
    }

    [Fact]
    public void Plurality_on_odd_player_rewards_its_voters()
    {
        var (h, odd, n) = Setup();
        h.SkipTo(FarkliEmojiPhases.Voting);
        Assert.Equal(h.Now.AddSeconds(20), h.Game.PhaseEndsAt);
        h.Act(n[0], Vote(odd));
        h.Act(n[1], Vote(odd));
        h.Act(n[2], Vote(n[0]));
        h.Act(odd, Vote(n[1]));
        h.RunToEnd(); // n[3] never votes
        Assert.Equal(1, h.Delta(n[0]));
        Assert.Equal(1, h.Delta(n[1]));
        Assert.Equal(0, h.Delta(n[2]));
        Assert.Equal(0, h.Delta(odd));
    }

    [Fact]
    public void Tie_counts_as_not_found()
    {
        var (h, odd, n) = Setup();
        h.SkipTo(FarkliEmojiPhases.Voting);
        h.Act(n[0], Vote(odd));
        h.Act(n[1], Vote(odd));
        h.Act(n[2], Vote(n[0]));
        h.Act(n[3], Vote(n[0]));
        h.RunToEnd();
        Assert.Equal(2, h.Delta(odd));
        Assert.All(n, id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void No_votes_means_odd_player_wins()
    {
        var (h, odd, _) = Setup();
        h.RunToEnd();
        Assert.Equal(2, h.Delta(odd));
    }

    [Fact]
    public void Self_votes_and_discussion_votes_are_ignored_and_voting_ends_early()
    {
        var (h, odd, n) = Setup(players: 4);
        h.Act(n[0], Vote(odd)); // still Discuss
        h.SkipTo(FarkliEmojiPhases.Voting);
        Assert.Null(h.View<FarkliEmojiView>(n[0]).YourVoteTargetId);
        h.Act(n[0], Vote(n[0]));
        Assert.Equal(0, h.View<FarkliEmojiView>(n[0]).VotedCount);
        foreach (var id in n) h.Act(id, Vote(odd));
        h.Act(odd, Vote(n[0]));
        Assert.True(h.Game.IsFinished);
        Assert.All(n, id => Assert.Equal(1, h.Delta(id)));
    }
}

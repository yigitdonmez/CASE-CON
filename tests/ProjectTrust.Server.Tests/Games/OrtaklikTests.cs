using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.OrtaklikGame>;

namespace ProjectTrust.Server.Tests.Games;

public class OrtaklikTests
{
    [Theory]
    [InlineData(Choices.Paylas, Choices.Paylas, 1, 1)]
    [InlineData(Choices.Cal, Choices.Paylas, 2, -1)]
    [InlineData(Choices.Paylas, Choices.Cal, -1, 2)]
    [InlineData(Choices.Cal, Choices.Cal, -2, -2)]
    public void Payoff_table(string a, string b, int da, int db) =>
        Assert.Equal((da, db), OrtaklikGame.Payoff(a, b));

    private static List<List<PairDto>> PlayAllRounds(H h)
    {
        var rounds = new List<List<PairDto>>();
        while (!h.Game.IsFinished)
        {
            if (h.Phase == OrtaklikPhases.Talk) rounds.Add(h.Game.CurrentPairs.ToList());
            h.SkipPhase();
        }
        return rounds;
    }

    private static string Key(PairDto p) => string.Join("|", new[] { p.PlayerAId, p.PlayerBId }.Order());

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Rounds_without_repeat_partners_when_possible(int n)
    {
        var h = new H(new OrtaklikGame(), n);
        var rounds = PlayAllRounds(h);
        Assert.Equal(OrtaklikGame.TotalRounds, rounds.Count);
        var all = rounds.SelectMany(r => r).Select(Key).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.All(rounds, r => Assert.Equal(n / 2, r.Count));
    }

    [Fact]
    public void Four_players_get_all_three_distinct_pairings_first()
    {
        var rounds = PlayAllRounds(new H(new OrtaklikGame(), 4));
        Assert.Equal(6, rounds.Take(3).SelectMany(r => r).Select(Key).Distinct().Count());
    }

    [Fact]
    public void Odd_count_sit_out_rotates()
    {
        var h = new H(new OrtaklikGame(), 5);
        var sitters = PlayAllRounds(h).Select(r => h.Ids.Single(id => r.All(p => p.PlayerAId != id && p.PlayerBId != id))).ToList();
        Assert.Equal(OrtaklikGame.TotalRounds, sitters.Distinct().Count()); // a different player sits out each round
    }

    [Fact]
    public void Default_choice_is_share()
    {
        var h = new H(new OrtaklikGame(), 4);
        h.RunToEnd();
        Assert.All(h.Ids, id => Assert.Equal(OrtaklikGame.TotalRounds, h.Delta(id)));
    }

    [Fact]
    public void Choices_resolve_per_pair_and_choose_ends_early()
    {
        var h = new H(new OrtaklikGame(), 4);
        h.SkipTo(OrtaklikPhases.Choose);
        var pair = h.Game.CurrentPairs[0];
        h.Act(pair.PlayerAId, H.A(Actions.Choose, choice: Choices.Cal));
        h.Act(pair.PlayerBId, H.A(Actions.Choose, choice: "Nope"));
        Assert.Equal(Choices.Cal, h.View<OrtaklikView>(pair.PlayerAId).YourChoice);
        Assert.Null(h.View<OrtaklikView>(pair.PlayerBId).YourChoice);
        foreach (var id in h.Ids.Where(id => id != pair.PlayerAId)) h.Act(id, H.A(Actions.Choose, choice: Choices.Paylas));
        Assert.Equal(OrtaklikPhases.Reveal, h.Phase);
        var view = h.View<OrtaklikView>(pair.PlayerAId);
        Assert.Equal(2, view.YourTotal);
        Assert.Contains(view.RoundResults!, r => r.PlayerAId == pair.PlayerAId && r.DeltaA == 2 && r.DeltaB == -1);
        Assert.Equal(-1, h.View<OrtaklikView>(pair.PlayerBId).YourTotal);
    }
}

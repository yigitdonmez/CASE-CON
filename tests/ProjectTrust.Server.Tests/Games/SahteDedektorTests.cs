using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.SahteDedektorGame>;

namespace ProjectTrust.Server.Tests.Games;

public class SahteDedektorTests
{
    [Theory]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(6, 3)]
    [InlineData(7, 3)]
    [InlineData(8, 3)]
    public void Rounds_are_ceil_log2(int players, int rounds)
    {
        Assert.Equal(rounds, SahteDedektorGame.RoundsFor(players));
        var h = new H(new SahteDedektorGame(), players);
        Assert.Equal(rounds, h.View<SahteDedektorView>("p1").TotalRounds);
    }

    [Fact]
    public void Narrators_never_repeat()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var h = new H(new SahteDedektorGame(), 5, seed);
            var narrators = new List<string>();
            while (!h.Game.IsFinished)
            {
                if (narrators.Count < h.Game.Round)
                    narrators.Add(h.Game.NarratorId);
                h.SkipPhase();
            }
            Assert.Equal(3, narrators.Count);
            Assert.Equal(3, narrators.Distinct().Count());
        }
    }

    [Fact]
    public void Command_is_random_both_ways()
    {
        var values = Enumerable.Range(0, 50).Select(s => new H(new SahteDedektorGame(), 4, s).Game.CommandIsTruth).ToHashSet();
        Assert.Equal(2, values.Count);
    }

    [Fact]
    public void Narrator_ready_skips_prepare_only_for_narrator()
    {
        var h = new H(new SahteDedektorGame());
        var listener = h.Ids.First(id => id != h.Game.NarratorId);
        h.Act(listener, H.A(Actions.NarratorReady));
        Assert.Equal(SahteDedektorPhases.Prepare, h.Phase);
        h.Act(h.Game.NarratorId, H.A(Actions.NarratorReady));
        Assert.Equal(SahteDedektorPhases.Story, h.Phase);
        Assert.Equal(h.Now.AddSeconds(45), h.Game.PhaseEndsAt);
    }

    [Fact]
    public void Correct_listeners_score_and_narrator_gets_fooled_count()
    {
        var h = new H(new SahteDedektorGame(), 5);
        h.SkipTo(SahteDedektorPhases.Voting);
        var narrator = h.Game.NarratorId;
        var truth = h.Game.CommandIsTruth;
        var l = h.Ids.Where(id => id != narrator).ToList();
        h.Act(narrator, H.A(Actions.Believe, flag: true)); // narrator cannot vote
        h.Act(l[0], H.A(Actions.Believe, flag: truth));
        h.Act(l[1], H.A(Actions.Believe, flag: !truth));
        h.Act(l[2], H.A(Actions.Believe, flag: !truth));
        // l[3] does not vote
        h.SkipPhase();
        Assert.Equal(SahteDedektorPhases.Reveal, h.Phase);
        var view = h.View<SahteDedektorView>(l[3]);
        Assert.Equal(truth, view.RevealedTruth);
        Assert.Equal(3, view.RevealedVotes!.Count);
        var outcome = h.Game.GetOutcome().Deltas;
        Assert.Equal(1, outcome[l[0]]);
        Assert.Equal(0, outcome[l[1]]);
        Assert.Equal(0, outcome[l[3]]);
        Assert.Equal(2, outcome[narrator]);
    }

    [Fact]
    public void Voting_ends_early_when_all_listeners_voted()
    {
        var h = new H(new SahteDedektorGame());
        h.SkipTo(SahteDedektorPhases.Voting);
        foreach (var id in h.Ids.Where(id => id != h.Game.NarratorId)) h.Act(id, H.A(Actions.Believe, flag: true));
        Assert.Equal(SahteDedektorPhases.Reveal, h.Phase);
    }
}

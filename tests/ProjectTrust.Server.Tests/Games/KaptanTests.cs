using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.KaptanGame>;

namespace ProjectTrust.Server.Tests.Games;

public class KaptanTests
{
    private static GameActionDto Vote(string id) => H.A(Actions.Vote, target: id);
    private static GameActionDto Alloc(string id, int n) => H.A(Actions.SetAllocation, target: id, number: n);
    private static GameActionDto Approve(bool yes) => H.A(Actions.Approve, flag: yes);
    private static readonly GameActionDto Submit = H.A(Actions.SubmitDistribution);

    private static H ElectP1(int players = 5)
    {
        var h = new H(new KaptanGame(), players);
        foreach (var id in h.Ids) h.Act(id, Vote(id == "p1" ? "p2" : "p1"));
        Assert.Equal(KaptanPhases.Distribute, h.Phase);
        Assert.Equal("p1", h.Game.CaptainId);
        return h;
    }

    [Fact]
    public void Nobody_can_vote_for_themselves()
    {
        var h = new H(new KaptanGame());
        h.Act("p1", Vote("p1"));
        Assert.Null(h.View<KaptanView>("p1").YourVoteTargetId);
        Assert.Equal(0, h.View<KaptanView>("p2").VotedCount);
        h.Act("p1", Vote("p3"));
        Assert.Equal("p3", h.View<KaptanView>("p1").YourVoteTargetId);
    }

    [Fact]
    public void Tie_picks_randomly_among_tied()
    {
        var captains = new HashSet<string>();
        for (var seed = 0; seed < 40; seed++)
        {
            var h = new H(new KaptanGame(), 4, seed);
            h.Act("p1", Vote("p2"));
            h.Act("p2", Vote("p3"));
            h.SkipPhase();
            captains.Add(h.Game.CaptainId!);
        }
        Assert.Equal(new HashSet<string> { "p2", "p3" }, captains);
    }

    [Fact]
    public void No_votes_still_elects_a_captain()
    {
        var h = new H(new KaptanGame());
        h.SkipPhase();
        Assert.Contains(h.Game.CaptainId, h.Ids);
    }

    [Fact]
    public void Allocation_rules_and_submit_requires_full_pool()
    {
        var h = ElectP1(5);
        Assert.Equal(5, h.Game.Pool);
        h.Act("p2", Alloc("p2", 3));       // not captain
        h.Act("p1", Alloc("p2", -1));      // negative
        h.Act("p1", Alloc("p2", 6));       // over pool
        Assert.Equal(5, h.Game.Unallocated);
        h.Act("p1", Alloc("p1", 3));
        h.Act("p1", Alloc("p2", 1));
        h.Act("p1", Alloc("p3", 2));       // would exceed
        Assert.Equal(1, h.Game.Unallocated);
        h.Act("p1", Submit);
        Assert.Equal(KaptanPhases.Distribute, h.Phase);
        h.Act("p1", Alloc("p1", 4));
        h.Act("p1", Submit);
        Assert.Equal(KaptanPhases.Approval, h.Phase);
        Assert.Equal(1, h.View<KaptanView>("p4").Allocation["p2"]); // public
    }

    [Fact]
    public void Timeout_gives_remainder_to_captain()
    {
        var h = ElectP1(4);
        h.Act("p1", Alloc("p2", 1));
        h.SkipPhase();
        Assert.Equal(KaptanPhases.Approval, h.Phase);
        Assert.Equal(3, h.Game.Allocation["p1"]);
    }

    [Fact]
    public void Tie_in_approval_passes_and_everyone_gets_share()
    {
        var h = ElectP1(5);
        h.Act("p1", Alloc("p1", 2));
        h.Act("p1", Alloc("p2", 3));
        h.Act("p1", Submit);
        h.Act("p1", Approve(false)); // captain cannot vote
        h.Act("p2", Approve(true));
        h.Act("p3", Approve(false));
        h.SkipPhase();
        Assert.Equal(KaptanPhases.Reveal, h.Phase);
        Assert.True(h.View<KaptanView>("p3").Accepted);
        h.RunToEnd();
        Assert.Equal(2, h.Delta("p1"));
        Assert.Equal(3, h.Delta("p2"));
        Assert.Equal(0, h.Delta("p3"));
    }

    [Fact]
    public void Nobody_votes_counts_as_tie_and_passes()
    {
        var h = ElectP1(4);
        h.SkipPhase(); // all to captain
        h.RunToEnd();
        Assert.Equal(4, h.Delta("p1"));
    }

    [Fact]
    public void Rejection_gives_nothing_and_captain_minus_two()
    {
        var h = ElectP1(4);
        h.Act("p1", Alloc("p1", 4));
        h.Act("p1", Submit);
        h.Act("p2", Approve(false));
        h.Act("p3", Approve(false));
        h.Act("p4", Approve(true));
        Assert.Equal(KaptanPhases.Reveal, h.Phase); // all voters done → early
        var v = h.View<KaptanView>("p2");
        Assert.Equal(1, v.AcceptCount);
        Assert.Equal(2, v.RejectCount);
        Assert.False(v.Accepted);
        h.RunToEnd();
        Assert.Equal(-2, h.Delta("p1"));
        Assert.All(h.Ids.Skip(1), id => Assert.Equal(0, h.Delta(id)));
    }
}

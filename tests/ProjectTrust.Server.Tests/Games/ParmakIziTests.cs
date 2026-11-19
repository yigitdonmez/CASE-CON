using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Server.Tests.Infrastructure;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.ParmakIziGame>;

namespace ProjectTrust.Server.Tests.Games;

public class ParmakIziTests
{
    private static GameActionDto Lit(int ms) => H.A(Actions.Press, flag: true, number: ms);
    private static GameActionDto Dark() => H.A(Actions.Press, flag: false);

    private static void ToLamp(H h) => h.Time.Advance(h.Game.LightAt - h.Now + TimeSpan.FromMilliseconds(50));

    [Fact]
    public void Armed_phase_hides_the_timer_but_tells_phones_when_the_lamp_lights()
    {
        var h = new H(new ParmakIziGame());
        Assert.Equal(ParmakIziPhases.Armed, h.Phase);
        Assert.Null(h.Game.PhaseEndsAt); // no countdown that would give the lamp time away
        var v = h.View<ParmakIziView>("p1");
        Assert.Null(v.PhaseEndsAt);
        Assert.Equal(h.Game.LightAt, v.LightAt);
        var dark = (h.Game.LightAt - h.Now).TotalSeconds;
        Assert.InRange(dark, ParmakIziGame.MinDarkSeconds, ParmakIziGame.MaxDarkSeconds);
        Assert.Equal(1, v.Round);
    }

    [Fact]
    public void Fastest_gets_one_and_early_tap_costs_one()
    {
        var h = new H(new ParmakIziGame());
        h.Act("p4", Dark());
        ToLamp(h);
        h.Act("p2", Lit(410));
        h.Act("p1", Lit(260));
        h.Act("p3", Lit(330));
        Assert.Equal(ParmakIziPhases.Reveal, h.Phase); // everyone tapped -> round ends at once
        Assert.Equal(1, h.Delta("p1"));
        Assert.Equal(-1, h.Delta("p4"));
        Assert.Equal(0, h.Delta("p2"));

        var presses = h.View<ParmakIziView>("p2").Presses;
        Assert.Equal(["p1", "p3", "p2", "p4"], presses.Select(p => p.PlayerId));
        Assert.True(presses[0].Fastest);
        Assert.True(presses[3].Early);
    }

    [Fact]
    public void A_lit_claim_that_arrives_well_before_the_lamp_is_early()
    {
        var h = new H(new ParmakIziGame());
        h.Act("p1", Lit(200)); // the lamp is seconds away: can't have seen it
        Assert.True(h.View<ParmakIziView>("p1").YourPress!.Early);
    }

    [Fact]
    public void Superhuman_reaction_counts_as_early()
    {
        var h = new H(new ParmakIziGame());
        ToLamp(h);
        h.Act("p1", Lit(ParmakIziGame.MinHumanMs - 10));
        Assert.True(h.View<ParmakIziView>("p1").YourPress!.Early);
    }

    [Fact]
    public void Only_the_first_tap_counts()
    {
        var h = new H(new ParmakIziGame());
        ToLamp(h);
        h.Act("p1", Lit(300));
        h.Act("p1", Lit(150));
        Assert.Equal(300, h.View<ParmakIziView>("p1").YourPress!.Ms);
        Assert.Equal(1, h.View<ParmakIziView>("p2").PressedCount);
    }

    [Fact]
    public void Round_ends_after_the_window_and_three_rounds_finish_the_game()
    {
        var h = new H(new ParmakIziGame());
        for (var round = 1; round <= ParmakIziGame.Rounds; round++)
        {
            Assert.Equal(round, h.Game.Round);
            Assert.Equal(ParmakIziPhases.Armed, h.Phase);
            ToLamp(h);
            h.Act("p2", Lit(250));
            h.Advance(ParmakIziGame.WindowSeconds + 0.4);
            Assert.Equal(ParmakIziPhases.Reveal, h.Phase);
            h.SkipPhase();
        }
        Assert.True(h.Game.IsFinished);
        Assert.Equal(3, h.Delta("p2"));
        Assert.Equal(3, h.Game.GetOutcome().Summary.Count);
    }

    [Fact]
    public void Ties_for_fastest_all_score()
    {
        var h = new H(new ParmakIziGame());
        ToLamp(h);
        h.Act("p1", Lit(240));
        h.Act("p2", Lit(240));
        h.Act("p3", Lit(500));
        h.Act("p4", Lit(600));
        Assert.Equal(1, h.Delta("p1"));
        Assert.Equal(1, h.Delta("p2"));
    }
}

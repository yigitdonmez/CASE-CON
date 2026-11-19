using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using AzH = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.AzinlikGame>;
using SoH = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.SoygunGame>;

namespace ProjectTrust.Server.Tests.Games;

public class AzinlikTests
{
    [Theory]
    [InlineData("AABC", "BC")]
    [InlineData("AAAA", "A")]
    [InlineData("ABB", "A")]
    [InlineData("AABB", "AB")]
    [InlineData("ABC", "ABC")]
    [InlineData("AAABBC", "C")]
    [InlineData("", "")]
    public void Winning_options(string picks, string expected) =>
        Assert.Equal(expected.Select(c => c.ToString()), AzinlikGame.WinningOptions(picks.Select(c => c.ToString())));

    [Fact]
    public void Flow_scoring_and_unchosen_get_nothing()
    {
        var h = new AzH(new AzinlikGame(), 5);
        Assert.Equal(AzinlikPhases.Talk, h.Phase);
        h.Act("p1", AzH.A(Actions.Choose, choice: Choices.A)); // too early
        h.SkipTo(AzinlikPhases.Choose);
        Assert.Null(h.View<AzinlikView>("p1").YourChoice);
        h.Act("p1", AzH.A(Actions.Choose, choice: Choices.A));
        h.Act("p2", AzH.A(Actions.Choose, choice: Choices.A));
        h.Act("p3", AzH.A(Actions.Choose, choice: Choices.B));
        h.Act("p4", AzH.A(Actions.Choose, choice: "D"));
        Assert.Null(h.View<AzinlikView>("p2").RevealedChoices);
        h.SkipTo(AzinlikPhases.Reveal);
        Assert.Equal(new[] { Choices.B }, h.View<AzinlikView>("p5").WinningOptions);
        h.RunToEnd();
        Assert.Equal(AzinlikGame.WinPoints, h.Delta("p3"));
        Assert.Equal(0, h.Delta("p1"));
        Assert.Equal(0, h.Delta("p4"));
        Assert.Equal(0, h.Delta("p5"));
    }

    [Fact]
    public void Choose_ends_early_into_flip()
    {
        var h = new AzH(new AzinlikGame());
        h.SkipTo(AzinlikPhases.Choose);
        foreach (var id in h.Ids) h.Act(id, AzH.A(Actions.Choose, choice: Choices.C));
        Assert.Equal(AzinlikPhases.Flip, h.Phase);
        h.RunToEnd();
        Assert.All(h.Ids, id => Assert.Equal(AzinlikGame.WinPoints, h.Delta(id)));
    }
}

public class SoygunTests
{
    private static SoH Play(params string?[] choices)
    {
        var h = new SoH(new SoygunGame(), choices.Length);
        h.SkipTo(SoygunPhases.Choose);
        for (var i = 0; i < choices.Length; i++)
            if (choices[i] is { } c) h.Act(h.Ids[i], SoH.A(Actions.Choose, choice: c));
        h.RunToEnd();
        return h;
    }

    [Fact]
    public void Everyone_joins_by_default()
    {
        var h = Play(null, null, Choices.Katil, null);
        Assert.All(h.Ids, id => Assert.Equal(1, h.Delta(id)));
    }

    [Fact]
    public void Single_saboteur_takes_three()
    {
        var h = Play(Choices.Sabote, Choices.Katil, null, Choices.Katil);
        Assert.Equal(3, h.Delta("p1"));
        Assert.All(h.Ids.Skip(1), id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Two_saboteurs_only_saboteurs_lose_one()
    {
        var h = Play(Choices.Sabote, Choices.Sabote, Choices.Katil, Choices.Katil, null);
        Assert.Equal(-1, h.Delta(h.Ids[0]));
        Assert.Equal(-1, h.Delta(h.Ids[1]));
        Assert.All(h.Ids.Skip(2), id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Choices_hidden_until_reveal()
    {
        var h = new SoH(new SoygunGame());
        h.SkipTo(SoygunPhases.Choose);
        h.Act("p1", SoH.A(Actions.Choose, choice: Choices.Sabote));
        Assert.Null(h.View<SoygunView>("p2").YourChoice);
        Assert.Null(h.View<SoygunView>("p2").RevealedChoices);
        Assert.Equal(1, h.View<SoygunView>("p2").ChosenCount);
        h.SkipPhase();
        Assert.Equal(Choices.Katil, h.View<SoygunView>("p2").RevealedChoices!["p3"]);
    }
}

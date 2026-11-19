using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Server.Tests.Infrastructure;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.TakmaAdGame>;

namespace ProjectTrust.Server.Tests.Games;

public class TakmaAdTests
{
    private static Dictionary<string, string> CorrectGuess(H h, string guesser) =>
        h.Ids.Where(id => id != guesser).ToDictionary(id => h.Game.NicknameOf(id), id => id);

    private static Dictionary<string, string> WrongGuess(H h, string guesser)
    {
        var others = h.Ids.Where(id => id != guesser).ToList();
        // rotate owners by one so every entry is wrong
        return others.Select((id, i) => (h.Game.NicknameOf(id), others[(i + 1) % others.Count])).ToDictionary(x => x.Item1, x => x.Item2);
    }

    [Fact]
    public void Phases_follow_rules_and_durations()
    {
        var h = new H(new TakmaAdGame());
        Assert.Equal(TakmaAdPhases.Write, h.Phase);
        Assert.Equal(h.Now.AddSeconds(30), h.Game.PhaseEndsAt);
        h.SkipPhase();
        Assert.Equal(TakmaAdPhases.Discuss, h.Phase);
        Assert.Equal(h.Now.AddSeconds(60), h.Game.PhaseEndsAt);
        h.SkipPhase();
        Assert.Equal(TakmaAdPhases.Guessing, h.Phase);
        Assert.Equal(h.Now.AddSeconds(60), h.Game.PhaseEndsAt);
    }

    private static GameActionDto Write(string text) => H.A(Actions.SubmitNickname, text: text);

    [Fact]
    public void Writing_sets_your_alias_privately_and_you_can_change_it()
    {
        var h = new H(new TakmaAdGame());
        h.Act("p1", Write("  Gece   Kuşu "));
        var v = h.View<TakmaAdView>("p1");
        Assert.True(v.YouSubmitted);
        Assert.Equal("Gece Kuşu", v.YourNickname);
        Assert.Equal(1, v.SubmittedCount);
        Assert.Empty(v.Nicknames);                          // nothing is public while people write
        Assert.Equal("", h.View<TakmaAdView>("p2").YourNickname);

        h.Act("p1", Write("Kuzgun"));
        Assert.Equal("Kuzgun", h.Game.NicknameOf("p1"));
        Assert.Equal(1, h.View<TakmaAdView>("p1").SubmittedCount);
    }

    [Theory]
    [InlineData("K", NicknameErrors.Length)]
    [InlineData("Bu takma ad çok uzun", NicknameErrors.Length)]
    [InlineData("oyuncu3", NicknameErrors.RealName)]  // harness players are named Oyuncu1..n
    [InlineData("kuzgun", NicknameErrors.Taken)]      // case-insensitive; p2 wrote "KUZGUN"
    public void Bad_aliases_are_refused_with_a_reason(string alias, string error)
    {
        var h = new H(new TakmaAdGame());
        h.Act("p2", Write("KUZGUN"));
        h.Act("p1", Write(alias));
        var v = h.View<TakmaAdView>("p1");
        Assert.False(v.YouSubmitted);
        Assert.Equal(error, v.NicknameError);

        h.Act("p1", Write("Samur"));
        v = h.View<TakmaAdView>("p1");
        Assert.Null(v.NicknameError);
        Assert.Equal("Samur", v.YourNickname);
        Assert.Null(h.View<TakmaAdView>("p2").NicknameError);
    }

    [Fact]
    public void Turkish_case_counts_as_the_same_alias()
    {
        var h = new H(new TakmaAdGame());
        h.Act("p2", Write("İnci"));
        h.Act("p1", Write("inci"));
        Assert.Equal(NicknameErrors.Taken, h.View<TakmaAdView>("p1").NicknameError);
    }

    [Fact]
    public void Write_ends_early_when_everyone_wrote_and_aliases_go_public()
    {
        var h = new H(new TakmaAdGame());
        foreach (var id in h.Ids) h.Act(id, Write("Ajan " + id));
        Assert.Equal(TakmaAdPhases.Discuss, h.Phase);
        var v = h.View<TakmaAdView>("p2");
        Assert.Equal(h.Ids.Select(id => "Ajan " + id).OrderBy(x => x), v.Nicknames.OrderBy(x => x));
        Assert.Null(v.NicknameError);
    }

    [Fact]
    public void Players_who_dont_write_get_a_free_random_alias()
    {
        var h = new H(new TakmaAdGame(), players: 5);
        h.Act("p1", Write("Kartal")); // also in the random pool: must not be handed out twice
        h.SkipPhase();
        Assert.Equal("Kartal", h.Game.NicknameOf("p1"));
        Assert.All(h.Ids, id => Assert.False(string.IsNullOrEmpty(h.Game.NicknameOf(id))));
        Assert.Equal(5, h.Ids.Select(h.Game.NicknameOf).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Single_perfect_guesser_gets_three()
    {
        var h = new H(new TakmaAdGame());
        h.SkipTo(TakmaAdPhases.Guessing);
        h.Act("p1", H.A(Actions.SubmitGuess, map: CorrectGuess(h, "p1")));
        h.Act("p2", H.A(Actions.SubmitGuess, map: WrongGuess(h, "p2")));
        h.RunToEnd();
        Assert.Equal(3 + 1, h.Delta("p1"));   // sole perfect + nobody found p1 (p2 got everything wrong)
        Assert.Equal(0, h.Delta("p2"));       // p1 found p2
        Assert.Equal(0, h.Delta("p3"));
    }

    [Fact]
    public void Multiple_perfect_guessers_get_two_each_and_game_ends_when_all_guessed()
    {
        var h = new H(new TakmaAdGame());
        h.SkipTo(TakmaAdPhases.Guessing);
        h.Act("p1", H.A(Actions.SubmitGuess, map: CorrectGuess(h, "p1")));
        h.Act("p2", H.A(Actions.SubmitGuess, map: CorrectGuess(h, "p2")));
        h.Act("p3", H.A(Actions.SubmitGuess, map: WrongGuess(h, "p3")));
        h.Act("p4", H.A(Actions.SubmitGuess, map: WrongGuess(h, "p4")));
        Assert.True(h.Game.IsFinished);
        Assert.Equal(2, h.Delta("p1"));
        Assert.Equal(2, h.Delta("p2"));
        Assert.Equal(0, h.Delta("p3"));       // found by p1 and p2
        Assert.Contains(h.Game.GetOutcome().Summary, s => s.Contains("→"));
    }

    [Fact]
    public void Partial_guess_is_not_perfect_and_invalid_guess_is_ignored()
    {
        var h = new H(new TakmaAdGame());
        h.SkipTo(TakmaAdPhases.Guessing);
        var partial = CorrectGuess(h, "p1");
        var skipped = partial.First();
        partial.Remove(skipped.Key);
        h.Act("p1", H.A(Actions.SubmitGuess, map: partial));
        var withOwn = CorrectGuess(h, "p2");
        withOwn[h.Game.NicknameOf("p2")] = "p1";
        h.Act("p2", H.A(Actions.SubmitGuess, map: withOwn));
        Assert.True(h.View<TakmaAdView>("p1").YouSubmitted);
        Assert.False(h.View<TakmaAdView>("p2").YouSubmitted);
        h.RunToEnd();
        // nobody is perfect; the only valid guess (p1's) skipped one alias, so its owner and p1 stayed hidden
        Assert.All(h.Ids, id => Assert.Equal(id == "p1" || id == skipped.Value ? 1 : 0, h.Delta(id)));
    }

    [Fact]
    public void Nobody_guessing_you_is_worth_one()
    {
        var h = new H(new TakmaAdGame());
        h.SkipTo(TakmaAdPhases.Guessing);
        // everyone points p2's alias at the wrong person; all other aliases are found
        foreach (var id in h.Ids)
        {
            var map = CorrectGuess(h, id);
            if (id != "p2") map[h.Game.NicknameOf("p2")] = h.Ids.First(o => o != id && o != "p2");
            if (id != "p2" && map.Values.Distinct().Count() < map.Count) map.Remove(map.First(kv => kv.Value == map[h.Game.NicknameOf("p2")] && kv.Key != h.Game.NicknameOf("p2")).Key);
            h.Act(id, H.A(Actions.SubmitGuess, map: map));
        }
        h.RunToEnd();
        Assert.Equal(TakmaAdGame.SolePerfectPoints + TakmaAdGame.HiddenPoints, h.Delta("p2")); // only p2 got all, and stayed hidden
        Assert.All(h.Ids.Where(id => id != "p2"), id => Assert.Equal(0, h.Delta(id)));
        Assert.Contains(h.Game.GetOutcome().Summary, s => s.StartsWith("Kimsenin bulamadığı"));
    }
}

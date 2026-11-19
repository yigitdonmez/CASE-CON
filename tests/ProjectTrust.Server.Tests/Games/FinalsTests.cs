using ProjectTrust.Server.Games.Finals;
using ProjectTrust.Shared;
using KasaH = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Finals.SonKasaGame>;
using LiderH = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Finals.LiderAviGame>;
using TetikH = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Finals.SonTetikGame>;

namespace ProjectTrust.Server.Tests.Games;

public class LiderAviTests
{
    private static GameActionDto Bet(int n) => LiderH.A(Actions.PlaceBet, number: n);
    private static GameActionDto Believe(bool b) => LiderH.A(Actions.Believe, flag: b);

    [Fact]
    public void Single_leader_narrates_and_bets_resolve_net()
    {
        var h = new LiderH(new LiderAviGame(), 4, scores: [6, 3, 2, 0]);
        Assert.Equal(new[] { "p1" }, h.Game.Narrators);
        var truth = h.Game.CommandIsTruth;
        Assert.Equal(truth, h.View<LiderAviView>("p1").YourCommandIsTruth);
        Assert.Null(h.View<LiderAviView>("p2").YourCommandIsTruth);
        Assert.Equal(3, h.View<LiderAviView>("p2").YourMaxBet);

        h.Act("p2", Bet(4));           // over score → ignored
        Assert.Null(h.View<LiderAviView>("p2").YourBet);
        h.Act("p2", Bet(3));
        h.Act("p3", Bet(2));
        h.Act("p1", Bet(1));           // narrator cannot bet
        Assert.Equal(LiderAviPhases.Betting, h.Phase);
        h.Act("p4", Bet(0));
        Assert.Equal(LiderAviPhases.Story, h.Phase);
        Assert.Equal(h.Now.AddSeconds(60), h.Game.PhaseEndsAt);

        h.SkipTo(LiderAviPhases.Voting);
        h.Act("p2", Believe(truth));   // right: +3
        h.Act("p3", Believe(!truth));  // wrong: -2 → narrator
        // p4 bet 0 and does not vote
        h.SkipPhase();
        Assert.Equal(LiderAviPhases.Reveal, h.Phase);
        Assert.Equal(-2, h.View<LiderAviView>("p4").RevealedDeltas!["p3"]);
        h.RunToEnd();
        Assert.Equal(2, h.Delta("p1"));
        Assert.Equal(3, h.Delta("p2"));
        Assert.Equal(-2, h.Delta("p3"));
        Assert.Equal(0, h.Delta("p4"));
    }

    [Fact]
    public void Non_voter_with_bet_loses_it()
    {
        var h = new LiderH(new LiderAviGame(), 4, scores: [5, 4, 0, 0]);
        h.Act("p2", Bet(4));
        h.RunToEnd();
        Assert.Equal(-4, h.Delta("p2"));
        Assert.Equal(4, h.Delta("p1"));
    }

    [Fact]
    public void Tied_leaders_each_narrate_and_bet_cap_uses_live_score()
    {
        var h = new LiderH(new LiderAviGame(), 4, scores: [5, 5, 1, 0]);
        Assert.Equal(2, h.Game.Narrators.Count);
        var first = h.Game.NarratorId;
        var second = h.Game.Narrators[1];
        Assert.Equal(1, h.View<LiderAviView>(first).NarratorIndex);
        Assert.Equal(5, h.View<LiderAviView>(second).YourMaxBet); // other leader is a listener
        h.Act(second, Bet(5));
        h.SkipTo(LiderAviPhases.Voting);
        h.Act(second, Believe(!h.Game.CommandIsTruth));
        h.SkipTo(LiderAviPhases.Reveal);
        h.SkipPhase();
        Assert.Equal(second, h.Game.NarratorId);
        Assert.Equal(2, h.View<LiderAviView>(first).NarratorIndex);
        Assert.Equal(10, h.View<LiderAviView>(first).YourMaxBet);
        Assert.Equal(0, h.View<LiderAviView>("p4").YourMaxBet);
        h.RunToEnd();
        Assert.Equal(5, h.Delta(first));
        Assert.Equal(-5, h.Delta(second));
    }

    [Fact]
    public void Negative_score_means_zero_max_bet()
    {
        var h = new LiderH(new LiderAviGame(), 4, scores: [3, -2, 0, 0]);
        Assert.Equal(0, h.View<LiderAviView>("p2").YourMaxBet);
        h.Act("p2", Bet(1));
        Assert.Null(h.View<LiderAviView>("p2").YourBet);
    }
}

public class SonKasaTests
{
    private static KasaH Play(int[] scores, int[] deposits, string?[] choices)
    {
        var h = new KasaH(new SonKasaGame(), scores.Length, scores: scores);
        for (var i = 0; i < deposits.Length; i++) h.Act(h.Ids[i], KasaH.A(Actions.PlaceBet, number: deposits[i]));
        h.SkipTo(SonKasaPhases.Choose);
        for (var i = 0; i < choices.Length; i++)
            if (choices[i] is { } c) h.Act(h.Ids[i], KasaH.A(Actions.Choose, choice: c));
        h.RunToEnd();
        return h;
    }

    [Fact]
    public void Everyone_shares_doubles_deposits()
    {
        var h = Play([5, 5, 5, 5], [2, 3, 0, 5], [null, Choices.Paylas, null, null]);
        Assert.Equal(new[] { 2, 3, 0, 5 }, h.Ids.Select(h.Delta));
    }

    [Fact]
    public void Single_runner_takes_vault()
    {
        var h = Play([5, 5, 5, 5], [2, 3, 0, 5], [null, null, Choices.Kac, null]);
        Assert.Equal(new[] { -2, -3, 10, -5 }, h.Ids.Select(h.Delta));
    }

    [Fact]
    public void Runner_with_deposit_nets_vault_minus_own()
    {
        var h = Play([5, 5, 5, 5], [2, 3, 1, 5], [Choices.Kac, null, null, null]);
        Assert.Equal(new[] { 9, -3, -1, -5 }, h.Ids.Select(h.Delta));
    }

    [Fact]
    public void Two_runners_burn_the_vault()
    {
        var h = Play([5, 5, 5, 5], [2, 3, 0, 5], [Choices.Kac, null, Choices.Kac, null]);
        Assert.Equal(new[] { -2, -3, 0, -5 }, h.Ids.Select(h.Delta));
    }

    [Fact]
    public void Deposit_limited_by_score_and_vault_hidden_during_deposit()
    {
        var h = new KasaH(new SonKasaGame(), 4, scores: [3, -1, 0, 4]);
        h.Act("p1", KasaH.A(Actions.PlaceBet, number: 4)); // over score
        h.Act("p2", KasaH.A(Actions.PlaceBet, number: 1)); // negative score → max 0
        Assert.Equal(0, h.View<SonKasaView>("p1").DepositedCount);
        Assert.Equal(0, h.View<SonKasaView>("p2").YourMaxDeposit);
        h.Act("p1", KasaH.A(Actions.PlaceBet, number: 3));
        h.Act("p4", KasaH.A(Actions.PlaceBet, number: 4));
        var other = h.View<SonKasaView>("p3");
        Assert.Equal(0, other.VaultTotal);
        Assert.Null(other.YourDeposit);
        Assert.Equal(2, other.DepositedCount);
        Assert.Equal(3, h.View<SonKasaView>("p1").YourDeposit);
        h.SkipPhase();
        Assert.Equal(SonKasaPhases.Talk, h.Phase);
        Assert.Equal(7, h.View<SonKasaView>("p3").VaultTotal);
    }
}

public class SonTetikTests
{
    private static GameActionDto Choose(string c) => TetikH.A(Actions.Choose, choice: c);

    [Fact]
    public void Click_banks_stop_secures_and_bang_kills_goers()
    {
        var game = new SonTetikGame { BangOverride = round => round == 3 };
        var h = new TetikH(game, 4);
        Assert.Equal(10, game.ChambersLeft);

        // Round 1: everyone continues, click.
        foreach (var id in h.Ids) h.Act(id, Choose(Choices.Devam));
        Assert.Equal(SonTetikPhases.Trigger, h.Phase);
        Assert.Contains(h.Events, e => e.Kind == EventKinds.TriggerClick && e.Data["round"] == "1");
        h.SkipPhase();
        Assert.Equal(2, game.Round);
        Assert.Equal(9, game.ChambersLeft);

        // Round 2: p1 stops, p2 does not choose (default Dur), others continue.
        h.Act("p1", Choose(Choices.Dur));
        h.Act("p3", Choose(Choices.Devam));
        h.Act("p4", Choose(Choices.Devam));
        h.SkipPhase();
        Assert.Equal(SonTetikStatus.Stopped, game.Statuses["p1"]);
        Assert.Equal(SonTetikStatus.Stopped, game.Statuses["p2"]);
        h.SkipPhase();

        // Round 3: bang.
        h.Act("p1", Choose(Choices.Devam)); // stopped players cannot act
        h.Act("p3", Choose(Choices.Devam));
        h.Act("p4", Choose(Choices.Dur));
        Assert.Equal(SonTetikPhases.Trigger, h.Phase);
        Assert.True(h.View<SonTetikView>("p1").LastTriggerBanged);
        Assert.Contains(h.Events, e => e.Kind == EventKinds.TriggerBang && e.Data["round"] == "3");
        Assert.Equal(SonTetikStatus.Dead, game.Statuses["p3"]);
        h.SkipPhase();
        Assert.Equal(SonTetikPhases.Ended, h.Phase);
        h.RunToEnd();
        Assert.Equal(new[] { 1, 1, 0, 2 }, h.Ids.Select(h.Delta));
    }

    [Fact]
    public void Everyone_stopping_ends_without_trigger()
    {
        var h = new TetikH(new SonTetikGame { BangOverride = _ => throw new InvalidOperationException() }, 4);
        h.SkipPhase(); // nobody chose → all Dur
        Assert.Equal(SonTetikPhases.Ended, h.Phase);
        h.RunToEnd();
        Assert.All(h.Ids, id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Gun_always_fires_by_round_ten()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var game = new SonTetikGame();
            var h = new TetikH(game, 4, seed);
            while (!game.IsFinished)
            {
                if (h.Phase == SonTetikPhases.Decide)
                    foreach (var id in h.Ids) h.Act(id, Choose(Choices.Devam));
                else h.SkipPhase();
            }
            Assert.InRange(game.Round, 1, 10);
            Assert.All(h.Ids, id => Assert.Equal(SonTetikStatus.Dead, game.Statuses[id]));
            Assert.All(h.Ids, id => Assert.Equal(0, h.Delta(id)));
        }
    }
}

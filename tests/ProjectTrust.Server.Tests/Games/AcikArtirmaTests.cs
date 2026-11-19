using ProjectTrust.Server.Games.Data;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.AcikArtirmaGame>;

namespace ProjectTrust.Server.Tests.Games;

public class AcikArtirmaTests
{
    private static readonly AuctionItem Item = new("⌚", "Saat", 450);
    private static readonly GameActionDto Bid = H.A(Actions.Bid);

    /// <summary>p1 and p2 alternate until the bid reaches <paramref name="amount"/>.</summary>
    private static void BidUpTo(H h, int amount)
    {
        while (h.Game.CurrentBid < amount)
            h.Act(h.Game.CurrentBidderId == "p1" ? "p2" : "p1", Bid);
    }

    [Fact]
    public void No_bids_nobody_scores_after_first_window()
    {
        var h = new H(new AcikArtirmaGame(Item));
        h.Advance(29.8);
        Assert.False(h.Game.IsFinished);
        h.Advance(0.4);
        Assert.True(h.Game.IsFinished);
        Assert.All(h.Ids, id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Bid_extends_window_by_15s_and_cannot_outbid_yourself()
    {
        var h = new H(new AcikArtirmaGame(Item));
        h.Advance(20);
        h.Act("p1", Bid);
        h.Act("p1", Bid);
        Assert.Equal(10, h.Game.CurrentBid);
        Assert.Equal(h.Now.AddSeconds(15), h.Game.PhaseEndsAt);
        Assert.Contains(h.Events, e => e.Kind == EventKinds.BidPlaced && e.Data["amount"] == "10" && e.Data["playerId"] == "p1");
        h.Advance(14.8);
        Assert.False(h.Game.IsFinished);
        h.Advance(0.4);
        Assert.True(h.Game.IsFinished);
    }

    [Fact]
    public void Winner_below_value_gets_three()
    {
        var h = new H(new AcikArtirmaGame(Item));
        BidUpTo(h, 440);
        h.RunToEnd();
        Assert.Equal(3, h.Delta(h.Game.CurrentBidderId!));
        Assert.Equal(3, h.Game.GetOutcome().Deltas.Values.Sum());
    }

    [Fact]
    public void Winner_above_value_loses_two_and_best_bid_not_over_value_gets_one()
    {
        var h = new H(new AcikArtirmaGame(Item));
        BidUpTo(h, 430);
        h.Act("p3", Bid); // 440 – below 450
        h.Act("p1", Bid); // 450 – exactly the value
        h.Act("p4", Bid); // 460
        h.RunToEnd();
        Assert.Equal(-3, h.Delta("p4"));
        Assert.Equal(1, h.Delta("p1"));
        Assert.Equal(0, h.Delta("p3"));
        h.RunToEnd();
        Assert.Contains("Gerçek değer 450 idi.", h.Game.GetOutcome().Summary);
    }

    [Fact]
    public void Winning_bid_equal_to_value_scores_nobody()
    {
        var h = new H(new AcikArtirmaGame(Item));
        BidUpTo(h, 450);
        h.RunToEnd();
        Assert.All(h.Ids, id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Hint_only_for_hinted_player()
    {
        var h = new H(new AcikArtirmaGame(Item));
        foreach (var id in h.Ids)
        {
            var hint = h.View<AcikArtirmaView>(id).YourHint;
            if (id == h.Game.HintedPlayerId) Assert.Equal($"{h.Game.HintLow} - {h.Game.HintHigh} arası", hint);
            else Assert.Null(hint);
        }
    }

    [Fact]
    public void True_value_varies_around_estimate_and_hint_contains_true_value()
    {
        var rng = new Random(11);
        foreach (var item in GamePools.AuctionItems)
        {
            var seen = new HashSet<int>();
            for (var i = 0; i < 200; i++)
            {
                var v = AcikArtirmaGame.MakeTrueValue(item.Value, rng);
                seen.Add(v);
                Assert.Equal(0, v % 10);
                Assert.InRange(v, Math.Max(10, item.Value * AcikArtirmaGame.MinFactor - 5), item.Value * AcikArtirmaGame.MaxFactor + 5);
                var (lo, hi) = AcikArtirmaGame.MakeHint(v, rng);
                Assert.InRange(v, lo, hi);
            }
            Assert.True(seen.Count > 3, $"{item.Name}: true value should actually vary");
        }
    }

    [Fact]
    public void View_shows_estimate_but_not_true_value()
    {
        var h = new H(new AcikArtirmaGame());
        var view = h.View<AcikArtirmaView>(h.Ids[0]);
        Assert.Equal(h.Game.Item.Value, view.EstimatedPrice);
        Assert.InRange(h.Game.TrueValue, 10, h.Game.Item.Value * AcikArtirmaGame.MaxFactor + 5);
    }

    [Fact]
    public void Hints_always_contain_value_with_sane_width()
    {
        var rng = new Random(7);
        foreach (var item in GamePools.AuctionItems)
        {
            Assert.Equal(0, item.Value % 10);
            for (var i = 0; i < 200; i++)
            {
                var (lo, hi) = AcikArtirmaGame.MakeHint(item.Value, rng);
                Assert.InRange(item.Value, lo, hi);
                Assert.True(lo < item.Value && item.Value < hi, $"{lo}-{hi} for {item.Value}");
                Assert.Equal(0, lo % 10);
                Assert.Equal(0, hi % 10);
                Assert.InRange(hi - lo, Math.Max(20, item.Value * 0.25), item.Value * 0.6 + 20);
            }
        }
        Assert.InRange(GamePools.AuctionItems.Count, 25, 40);
    }
}

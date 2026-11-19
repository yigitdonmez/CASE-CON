using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.SicakPaketGame>;

namespace ProjectTrust.Server.Tests.Games;

public class SicakPaketTests
{
    private static GameActionDto Send(string color, string to) => H.A(Actions.Send, target: to, choice: color);
    private static GameActionDto Steal(string color) => H.A(Actions.Steal, choice: color);

    private static string Other(H h, params string[] not) => h.Ids.First(id => !not.Contains(id));

    [Fact]
    public void Three_packages_to_three_distinct_players_with_shuffled_values()
    {
        var h = new H(new SicakPaketGame(), 5);
        Assert.Equal(3, h.Game.Packages.Select(p => p.HolderId).Distinct().Count());
        Assert.Equal(new[] { -2, -1, 2 }, h.Game.Packages.Select(p => p.Value).Order());
        Assert.Equal(h.Now.AddSeconds(120), h.Game.PhaseEndsAt);
        Assert.All(h.Game.Packages, p => Assert.True(p.MustBeSent));
    }

    [Fact]
    public void First_receiver_must_send_and_is_auto_passed_after_15s()
    {
        var h = new H(new SicakPaketGame());
        var pkg = h.Game.Get(PackageColors.Mavi);
        var first = pkg.HolderId;
        h.Advance(14.8);
        Assert.Equal(first, pkg.HolderId);
        h.Advance(0.4);
        Assert.NotEqual(first, pkg.HolderId);
        Assert.False(pkg.MustBeSent);
        Assert.Contains(h.Events, e => e.Kind == EventKinds.PackageReceived && e.Data["fromId"] == first && e.ToPlayerId is null);
    }

    [Fact]
    public void Only_holder_can_send_not_to_self_and_back_to_sender_is_allowed()
    {
        var h = new H(new SicakPaketGame());
        var pkg = h.Game.Get(PackageColors.Sari);
        var a = pkg.HolderId;
        var b = Other(h, a);
        h.Advance(5);
        h.Act(b, Send(pkg.Color, a));     // not holder
        h.Act(a, Send(pkg.Color, a));     // to self
        Assert.Equal(a, pkg.HolderId);
        h.Act(a, Send(pkg.Color, b));
        Assert.Equal(b, pkg.HolderId);
        h.Advance(5);
        h.Act(b, Send(pkg.Color, a));     // back to sender
        Assert.Equal(a, pkg.HolderId);
        Assert.False(pkg.MustBeSent);     // first receiver got it back: may hold now
    }

    [Fact]
    public void Steal_only_after_30s_first_wins_and_timer_resets()
    {
        var h = new H(new SicakPaketGame(), 5);
        var pkg = h.Game.Get(PackageColors.Kirmizi);
        var holder = Other(h, pkg.HolderId);
        h.Advance(5);
        h.Act(pkg.HolderId, Send(pkg.Color, holder));
        var thief1 = Other(h, holder);
        var thief2 = Other(h, holder, thief1);

        h.Advance(29.8);
        h.Act(thief1, Steal(pkg.Color));
        Assert.Equal(holder, pkg.HolderId);
        h.Advance(0.4);
        h.Act(thief1, Steal(pkg.Color));
        h.Act(thief2, Steal(pkg.Color));
        Assert.Equal(thief1, pkg.HolderId);
        Assert.Equal(h.Now, pkg.HeldSince);
        Assert.Contains(h.Events, e => e.Kind == EventKinds.PackageStolen && e.Data["toId"] == thief1 && e.Data["fromId"] == holder);
        h.Advance(29.8);
        h.Act(thief2, Steal(pkg.Color));
        Assert.Equal(thief1, pkg.HolderId);
    }

    [Fact]
    public void Received_package_cannot_be_sent_for_5s()
    {
        var h = new H(new SicakPaketGame(), 5);
        var pkg = h.Game.Get(PackageColors.Mavi);
        var a = pkg.HolderId;
        var b = Other(h, a);
        var c = Other(h, a, b);
        h.Advance(4.8);
        h.Act(a, Send(pkg.Color, b));
        Assert.Equal(a, pkg.HolderId);
        h.Advance(0.4);
        h.Act(a, Send(pkg.Color, b));
        Assert.Equal(b, pkg.HolderId);
        h.Advance(4.8);
        h.Act(b, Send(pkg.Color, c));     // cooldown restarts for every new holder
        Assert.Equal(b, pkg.HolderId);
        h.Advance(0.4);
        h.Act(b, Send(pkg.Color, c));
        Assert.Equal(c, pkg.HolderId);
    }

    [Fact]
    public void Holders_at_end_get_values_and_can_hold_several()
    {
        var h = new H(new SicakPaketGame());
        var target = h.Ids[0];
        h.Advance(5);
        foreach (var pkg in h.Game.Packages.Where(p => p.HolderId != target))
            h.Act(pkg.HolderId, Send(pkg.Color, target));
        var own = h.Game.Packages.FirstOrDefault(p => p.HolderId == target && p.MustBeSent);
        if (own is not null)
        {
            h.Act(target, Send(own.Color, h.Ids[1]));
            h.Advance(5);
            h.Act(h.Ids[1], Send(own.Color, target));
        }
        Assert.All(h.Game.Packages, p => Assert.Equal(target, p.HolderId));
        h.RunToEnd();
        Assert.Equal(-1, h.Delta(target));
        Assert.All(h.Ids.Skip(1), id => Assert.Equal(0, h.Delta(id)));
    }

    [Fact]
    public void Value_visible_only_to_first_receiver_and_initial_events_private()
    {
        var h = new H(new SicakPaketGame(), 6);
        foreach (var pkg in h.Game.Packages)
        {
            foreach (var id in h.Ids)
            {
                var dto = h.View<SicakPaketView>(id).Packages.Single(p => p.Color == pkg.Color);
                Assert.Equal(id == pkg.FirstReceiverId ? pkg.Value : null, dto.YourKnownValue);
                Assert.Equal(id == pkg.HolderId, dto.MustBeSent);
            }
            Assert.Contains(h.Events, e => e.Kind == EventKinds.PackageReceived && e.ToPlayerId == pkg.FirstReceiverId && e.Data["color"] == pkg.Color);
        }
    }
}

using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;
using H = ProjectTrust.Server.Tests.Infrastructure.GameHarness<ProjectTrust.Server.Games.Middle.ElBombasiGame>;

namespace ProjectTrust.Server.Tests.Games;

public class ElBombasiTests
{
    private static GameActionDto Send(string to) => H.A(Actions.Send, target: to);

    [Fact]
    public void Explodes_between_60_and_120_seconds_and_victim_loses_two()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var h = new H(new ElBombasiGame(), 4, seed);
            var start = h.Now;
            Assert.InRange((h.Game.ExplodesAt - start).TotalSeconds, 60, 120);
            Assert.Null(h.Game.PhaseEndsAt); // fuse is secret
            var holder = h.Game.HolderId;
            while (h.Phase == ElBombasiPhases.Playing) h.Advance(0.2);
            Assert.Equal(ElBombasiPhases.Exploded, h.Phase);
            Assert.Equal(holder, h.Game.VictimId);
            Assert.All(h.Ids, id => Assert.Equal(holder, h.View<ElBombasiView>(id).VictimId));
            Assert.Contains(h.Events, e => e.Kind == EventKinds.BombExploded && e.Data["victimId"] == holder);
            h.RunToEnd();
            Assert.Equal(-2, h.Delta(holder));
            Assert.Equal(-2, h.Game.GetOutcome().Deltas.Values.Sum()); // never passed: no sender bonus
            Assert.Null(h.Game.LastSenderId);
        }
    }

    [Fact]
    public void Whoever_passed_it_last_gets_one_when_it_explodes()
    {
        var h = new H(new ElBombasiGame());
        var a = h.Game.HolderId;
        var b = h.Ids.First(id => id != a);
        var c = h.Ids.First(id => id != a && id != b);
        h.Advance(ElBombasiGame.SendCooldownSeconds);
        h.Act(a, Send(b));
        h.Advance(ElBombasiGame.SendCooldownSeconds);
        h.Act(b, Send(c));
        while (h.Phase == ElBombasiPhases.Playing) h.Advance(0.5);
        h.RunToEnd();
        Assert.Equal(c, h.Game.VictimId);
        Assert.Equal(b, h.Game.LastSenderId);
        Assert.Equal(-2, h.Delta(c));
        Assert.Equal(1, h.Delta(b));
        Assert.Equal(0, h.Delta(a));
        Assert.Equal(b, h.View<ElBombasiView>(a).LastSenderId);
    }

    [Fact]
    public void Send_only_after_cooldown_and_back_to_sender_allowed()
    {
        var h = new H(new ElBombasiGame());
        var a = h.Game.HolderId;
        var b = h.Ids.First(id => id != a);
        h.Act(a, Send(b));
        Assert.Equal(a, h.Game.HolderId);
        h.Advance(10);
        h.Act(a, Send(a)); // self
        h.Act(b, Send(a)); // not holder
        Assert.Equal(a, h.Game.HolderId);
        h.Act(a, Send(b));
        Assert.Equal(b, h.Game.HolderId);
        h.Act(b, Send(a));
        Assert.Equal(b, h.Game.HolderId);
        h.Advance(10);
        h.Act(b, Send(a));
        Assert.Equal(a, h.Game.HolderId);
    }

    [Fact]
    public void Only_holder_knows_and_only_receiver_gets_event()
    {
        var h = new H(new ElBombasiGame(), 5);
        var holder = h.Game.HolderId;
        foreach (var id in h.Ids)
        {
            var v = h.View<ElBombasiView>(id);
            Assert.Equal(id == holder, v.YouHaveBomb);
            Assert.Equal(id == holder, v.CanSendAt is not null);
        }
        var received = Assert.Single(h.Events, e => e.Kind == EventKinds.BombReceived);
        Assert.Equal(holder, received.ToPlayerId);
    }
}

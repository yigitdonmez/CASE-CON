using ProjectTrust.Server.Rooms;
using ProjectTrust.Server.Series;
using ProjectTrust.Server.Tests.Infrastructure;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Rooms;

/// <summary>Full series driven only by bots, default actions and fake time.</summary>
public class SeriesSimulationTests
{
    public static TheoryData<GameKind, int, bool> Configs()
    {
        var data = new TheoryData<GameKind, int, bool>();
        foreach (var final in GameCatalog.Finals)
        {
            data.Add(final, 7, true);   // 1 connected (idle) human + 7 bots
            data.Add(final, 4, true);   // 1 human + 4 bots
            data.Add(final, 3, false);  // 4 players: human drops right after start, 3 bots
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Configs))]
    public async Task Series_with_every_game_reaches_series_end(GameKind final, int bots, bool humanStays)
    {
        var f = new RoomFixture(seed: (int)final * 10 + bots);
        var (room, host) = await f.CreateAsync();
        await f.AddBotsAsync("c1", bots);
        List<GameKind> plan = [GameKind.TakmaAd, .. GameCatalog.MiddleGames, final];
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id, plan));
        Assert.Equal(RoomStage.Intro, room.Stage);
        if (!humanStays) await f.Manager.DisconnectedAsync("c1");

        var seen = new List<GameKind>();
        for (var i = 0; i < 60_000 && room.Stage != RoomStage.SeriesEnd; i++)
        {
            // Tick the room directly: a bots-only room would otherwise expire (no connected humans for 10 min).
            f.Time.Advance(TimeSpan.FromSeconds(0.2));
            lock (room.Gate)
            {
                room.Tick();
                if (room.Stage == RoomStage.Playing && (seen.Count == 0 || seen[^1] != room.Series!.CurrentKind))
                    seen.Add(room.Series!.CurrentKind);
                foreach (var p in room.Players) RoomStateBuilder.Build(room, p.Id); // every view must build
            }
            await f.Manager.FlushAsync(room);
        }

        Assert.Equal(RoomStage.SeriesEnd, room.Stage);
        Assert.Equal(plan, seen);
        if (humanStays)
        {
            var end = f.Sender.LastState("c1");
            Assert.Equal(RoomStage.SeriesEnd, end.Stage);
            Assert.Equal(bots + 1, end.Results!.Rows.Count);
            Assert.Contains("🏆", end.Results.Summary[0]);
        }
    }

    [Fact]
    public async Task Random_plan_series_with_ready_presses_finishes()
    {
        var f = new RoomFixture(seed: 99);
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 4);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        for (var i = 0; i < 60_000 && room.Stage != RoomStage.SeriesEnd; i++)
        {
            if (room.Stage is RoomStage.Intro or RoomStage.RoundResults)
                await f.Manager.ExecuteAsync("c1", (r, id) => r.SetReady(id));
            await f.AdvanceAsync(0.2);
        }
        Assert.Equal(RoomStage.SeriesEnd, room.Stage);
        Assert.Equal(7, room.Series!.Plan.Count);
    }
}

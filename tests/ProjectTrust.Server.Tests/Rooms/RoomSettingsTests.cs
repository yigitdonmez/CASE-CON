using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Server.Series;
using ProjectTrust.Server.Tests.Infrastructure;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Rooms;

/// <summary>Host settings: game pool, tempo, late join.</summary>
public class RoomSettingsTests
{
    private static readonly RoomSettingsDto Defaults = new();

    [Fact]
    public async Task Disabled_games_never_get_planned_and_the_count_follows_the_pool()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        var off = GameLists.Middle.Take(7).ToList();
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, Defaults with { MiddleGameCount = 10, DisabledGames = off }));

        Assert.Equal(off, room.Settings.DisabledGames);
        Assert.Equal(3, room.Settings.MiddleGameCount); // only 3 games left in the pool
        for (var seed = 0; seed < 30; seed++)
        {
            var plan = SeriesPlanner.Plan(room.Settings, new Random(seed));
            Assert.Equal(5, plan.Count);
            Assert.DoesNotContain(plan, off.Contains);
        }
    }

    [Fact]
    public async Task The_pool_can_not_be_emptied_and_finals_are_ignored()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, Defaults with { DisabledGames = [GameKind.Soygun, GameKind.SonTetik] }));
        Assert.Equal([GameKind.Soygun], room.Settings.DisabledGames);

        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, Defaults with { DisabledGames = GameLists.Middle }));
        Assert.Equal([GameKind.Soygun], room.Settings.DisabledGames); // refused: keeps the previous pool
    }

    [Fact]
    public async Task Only_the_host_changes_settings()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        var guest = await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.Manager.ExecuteAsync("c2", (r, id) => r.UpdateSettings(id, Defaults with { Tempo = GameTempo.Fast }));
        Assert.Equal(GameTempo.Normal, room.Settings.Tempo);
        Assert.Equal(GameTempo.Normal, f.Sender.LastState("c2").Settings.Tempo);
        Assert.True(guest.Ok);
    }

    [Theory]
    [InlineData(GameTempo.Fast, 0.75)]
    [InlineData(GameTempo.Normal, 1.0)]
    [InlineData(GameTempo.Relaxed, 1.5)]
    public void Tempo_scales_every_timed_phase(GameTempo tempo, double factor)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var players = Enumerable.Range(1, 4).Select(i => new GamePlayer($"p{i}", $"P{i}", false, 0)).ToList();
        var game = new TakmaAdGame();
        game.Start(new GameContext(players, time, new Random(1), null, RoomSettingsDto.TempoFactor(tempo)));
        var view = game.BuildView("p1");
        Assert.Equal(TakmaAdGame.WriteSeconds * factor, view.PhaseSeconds!.Value, 3);
        Assert.Equal(TakmaAdGame.WriteSeconds * factor, (view.PhaseEndsAt!.Value - time.GetUtcNow()).TotalSeconds, 3);
    }

    [Fact]
    public async Task Tempo_reaches_the_games_and_the_rules_mention_it()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, Defaults with { Tempo = GameTempo.Relaxed }));
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));

        var intro = f.Sender.LastState("c1").Intro!;
        Assert.Contains(intro.Rules, l => l.Contains("1,5 katına"));

        await f.Manager.ExecuteAsync("c1", (r, id) => r.SetReady(id));
        await f.AdvanceAsync(0.4);
        var game = f.Sender.LastState("c1").Game!;
        Assert.Equal(TakmaAdGame.WriteSeconds * 1.5, game.PhaseSeconds!.Value, 3);
    }

    [Fact]
    public async Task Locked_room_refuses_newcomers_once_started()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        var late = await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        Assert.False(late.Ok);
        Assert.Contains("kilitli", late.Error);
    }

    [Fact]
    public async Task Late_joiner_waits_out_the_running_game_then_plays_from_last_place()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, Defaults with { LateJoin = true }));
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        await f.Manager.ExecuteAsync("c1", (r, id) => r.SetReady(id));
        await f.AdvanceAsync(0.4);
        Assert.Equal(RoomStage.Playing, room.Stage);

        foreach (var p in room.Players) p.Score = p.IsBot ? 3 : 2;
        var late = await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        Assert.True(late.Ok);
        var newcomer = room.Find(late.PlayerId)!;
        Assert.Equal(2, newcomer.Score);                       // level with last place

        var state = f.Sender.LastState("c2");
        Assert.Equal(RoomStage.Playing, state.Stage);
        Assert.Null(state.Game);                               // not in this game: waiting screen
        Assert.NotNull(f.Sender.LastState("c1").Game);

        // finish the opener, then the next game includes the newcomer
        while (room.Stage == RoomStage.Playing) await f.AdvanceAsync(5, 0.5);
        while (room.Stage != RoomStage.Playing) await f.AdvanceAsync(5, 0.5);
        Assert.True(room.Series!.IsInGame(newcomer.Id));
        Assert.NotNull(f.Sender.LastState("c2").Game);
    }
}

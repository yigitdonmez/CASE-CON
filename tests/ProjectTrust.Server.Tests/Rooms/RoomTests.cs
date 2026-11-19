using ProjectTrust.Server.Rooms;
using ProjectTrust.Server.Series;
using ProjectTrust.Server.Tests.Infrastructure;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Rooms;

public class RoomTests
{
    [Fact]
    public async Task Create_room_gives_code_token_and_state()
    {
        var f = new RoomFixture();
        var (room, host) = await f.CreateAsync("  Ayşe  ");
        Assert.Matches("^[A-HJ-NP-Z]{4}$", host.RoomCode);
        Assert.False(string.IsNullOrEmpty(host.Token));
        var state = f.Sender.LastState("c1");
        Assert.Equal(RoomStage.Lobby, state.Stage);
        Assert.Equal(host.PlayerId, state.YouId);
        Assert.Equal(host.PlayerId, state.HostId);
        Assert.Equal("Ayşe", state.Players.Single().Name);
        Assert.Equal((4, 8), (state.MinPlayers, state.MaxPlayers));
    }

    [Fact]
    public void Room_codes_avoid_ambiguous_characters()
    {
        var rng = new Random(5);
        for (var i = 0; i < 500; i++)
        {
            var code = RoomCodeGenerator.Next(rng, _ => false);
            Assert.Equal(4, code.Length);
            Assert.DoesNotContain(code, c => c is 'I' or 'O' or '0' or '1' || !char.IsUpper(c));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ÇokUzunBirİsim12345")]
    public async Task Invalid_names_are_rejected_in_turkish(string name)
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        var r = await f.Manager.JoinRoomAsync("c2", room.Code, name);
        Assert.False(r.Ok);
        Assert.Contains("İsim", r.Error);
    }

    [Fact]
    public async Task Join_errors_unknown_room_full_and_in_progress()
    {
        var f = new RoomFixture();
        Assert.Equal("Oda bulunamadı.", (await f.Manager.JoinRoomAsync("x", "ZZZZ", "Ali")).Error);

        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 7);
        Assert.Equal("Oda dolu.", (await f.Manager.JoinRoomAsync("c9", room.Code, "Ali")).Error);

        var f2 = new RoomFixture();
        var (room2, _) = await f2.CreateAsync();
        await f2.AddBotsAsync("c1", 3);
        await f2.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        var late = await f2.Manager.JoinRoomAsync("c2", room2.Code.ToLowerInvariant(), "Ali");
        Assert.False(late.Ok);
        Assert.StartsWith("Oyun devam ediyor", late.Error);
    }

    [Fact]
    public async Task Duplicate_names_get_a_number()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync("Ali");
        await f.Manager.JoinRoomAsync("c2", room.Code, "ali");
        await f.Manager.JoinRoomAsync("c3", room.Code, "Ali");
        Assert.Equal(new[] { "Ali", "ali 2", "Ali 3" }, room.Players.Select(p => p.Name));
    }

    [Fact]
    public async Task Bots_are_named_and_host_only()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.AddBotsAsync("c2", 1); // not host
        await f.AddBotsAsync("c1", 2);
        Assert.Equal(new[] { "Bot 1", "Bot 2" }, room.Players.Where(p => p.IsBot).Select(p => p.Name));
        Assert.Equal(room.Players.Count, room.Players.Select(p => p.ColorIndex).Distinct().Count());
    }

    [Fact]
    public async Task Host_transfers_to_next_connected_human()
    {
        var f = new RoomFixture();
        var (room, host) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 1);
        var b = await f.Manager.JoinRoomAsync("c2", room.Code, "Bora");
        var c = await f.Manager.JoinRoomAsync("c3", room.Code, "Cem");
        await f.Manager.DisconnectedAsync("c2");
        await f.Manager.LeaveAsync("c1");
        Assert.Equal(c.PlayerId, room.HostId);
        Assert.DoesNotContain(room.Players, p => p.Id == host.PlayerId); // lobby leave removes
        Assert.Equal(c.PlayerId, f.Sender.LastState("c3").HostId);
        Assert.False(f.Sender.LastState("c3").Players.Single(p => p.Id == b.PlayerId).IsConnected);
    }

    [Fact]
    public async Task Rejoin_requires_valid_token_and_works_mid_series()
    {
        var f = new RoomFixture();
        var (room, host) = await f.CreateAsync();
        var ali = await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.AddBotsAsync("c1", 2);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        await f.Manager.DisconnectedAsync("c2");
        Assert.False(room.Find(ali.PlayerId)!.IsConnected);
        Assert.Equal(4, room.Players.Count); // stays in the game

        Assert.False((await f.Manager.RejoinAsync("c3", room.Code, ali.PlayerId, "bad")).Ok);
        var again = await f.Manager.RejoinAsync("c3", room.Code, ali.PlayerId, ali.Token);
        Assert.True(again.Ok);
        Assert.Equal(ali.PlayerId, again.PlayerId);
        var state = f.Sender.LastState("c3");
        Assert.Equal(RoomStage.Intro, state.Stage);
        Assert.Equal(GameKind.TakmaAd, state.Intro!.Game);
        Assert.True(state.Players.Single(p => p.Id == ali.PlayerId).IsConnected);
    }

    [Fact]
    public async Task Old_connection_dropping_after_rejoin_does_not_disconnect()
    {
        var f = new RoomFixture();
        var (room, host) = await f.CreateAsync();
        await f.Manager.RejoinAsync("c1b", room.Code, host.PlayerId, host.Token);
        await f.Manager.DisconnectedAsync("c1");
        Assert.True(room.Find(host.PlayerId)!.IsConnected);
    }

    [Fact]
    public async Task Start_requires_host_and_min_players()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 2);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        Assert.Equal(RoomStage.Lobby, room.Stage);
        await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.Manager.ExecuteAsync("c2", (r, id) => r.StartSeries(id));
        Assert.Equal(RoomStage.Lobby, room.Stage);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        Assert.Equal(RoomStage.Intro, room.Stage);
    }

    [Fact]
    public async Task Settings_are_clamped_and_host_only()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.Manager.ExecuteAsync("c2", (r, id) => r.UpdateSettings(id, new RoomSettingsDto(3)));
        Assert.Equal(5, room.Settings.MiddleGameCount);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, new RoomSettingsDto(42)));
        Assert.Equal(SeriesLimits.MaxMiddleGames, room.Settings.MiddleGameCount);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.UpdateSettings(id, new RoomSettingsDto(0)));
        Assert.Equal(1, room.Settings.MiddleGameCount);
    }

    [Fact]
    public void Series_plan_takma_ad_first_final_last_distinct_middle()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var count = seed % 12;
            var plan = SeriesPlanner.Plan(count, new Random(seed));
            var middle = plan.Skip(1).SkipLast(1).ToList();
            Assert.Equal(GameKind.TakmaAd, plan[0]);
            Assert.Contains(plan[^1], GameCatalog.Finals);
            Assert.Equal(Math.Clamp(count, 1, SeriesLimits.MaxMiddleGames), middle.Count);
            Assert.Equal(middle.Count, middle.Distinct().Count());
            Assert.All(middle, g => Assert.Contains(g, GameCatalog.MiddleGames));
        }
        var finals = Enumerable.Range(0, 100).Select(s => SeriesPlanner.Plan(5, new Random(s))[^1]).ToHashSet();
        Assert.Equal(3, finals.Count);
    }

    [Fact]
    public async Task Start_resets_scores_and_intro_skips_when_all_humans_ready()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.AddBotsAsync("c1", 2);
        room.Players[0].Score = 7;
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        Assert.All(room.Players, p => Assert.Equal(0, p.Score));
        var intro = f.Sender.LastState("c1").Intro!;
        Assert.Equal("Takma Ad", intro.Title);
        Assert.Equal(2, intro.ReadyPlayerIds.Count); // bots

        await f.Manager.ExecuteAsync("c1", (r, id) => r.SetReady(id));
        await f.AdvanceAsync(0.2);
        Assert.Equal(RoomStage.Intro, room.Stage);
        await f.Manager.ExecuteAsync("c2", (r, id) => r.SetReady(id));
        await f.AdvanceAsync(0.2);
        Assert.Equal(RoomStage.Playing, room.Stage);
        Assert.IsType<TakmaAdView>(f.Sender.LastState("c2").Game);
    }

    [Fact]
    public async Task Intro_times_out_without_ready()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id));
        await f.AdvanceAsync(GameCatalog.Get(GameKind.TakmaAd).ReadSeconds - 1);
        Assert.Equal(RoomStage.Intro, room.Stage);
        await f.AdvanceAsync(1.2);
        Assert.Equal(RoomStage.Playing, room.Stage);
    }

    [Fact]
    public async Task Empty_room_is_cleaned_up_after_ten_minutes()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.DisconnectedAsync("c1");
        await f.AdvanceAsync(9 * 60, step: 5);
        Assert.NotNull(f.Manager.GetRoom(room.Code));
        await f.AdvanceAsync(61, step: 5);
        Assert.Null(f.Manager.GetRoom(room.Code));
    }

    [Fact]
    public async Task Unchanged_state_is_not_resent()
    {
        var f = new RoomFixture();
        await f.CreateAsync();
        var before = f.Sender.StatesFor("c1").Count;
        await f.AdvanceAsync(2);
        Assert.Equal(before, f.Sender.StatesFor("c1").Count);
    }

    [Fact]
    public async Task Kick_in_lobby_removes_and_notifies()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        var ali = await f.Manager.JoinRoomAsync("c2", room.Code, "Ali");
        await f.Manager.KickAsync("c1", ali.PlayerId);
        Assert.Null(room.Find(ali.PlayerId));
        Assert.Contains(f.Sender.Messages, m => m.ConnectionId == "c2" && m.Method == ClientMethods.Kicked);
    }

    [Fact]
    public async Task Results_have_ranks_and_return_to_lobby_after_series_end()
    {
        var f = new RoomFixture();
        var (room, _) = await f.CreateAsync();
        await f.AddBotsAsync("c1", 3);
        await f.Manager.ExecuteAsync("c1", (r, id) => r.StartSeries(id, [GameKind.TakmaAd, GameKind.Soygun, GameKind.SonTetik]));
        RoomStateDto? results = null;
        for (var i = 0; i < 20000 && room.Stage != RoomStage.SeriesEnd; i++)
        {
            await f.AdvanceAsync(0.2);
            if (room.Stage == RoomStage.RoundResults) results ??= f.Sender.LastState("c1");
        }
        Assert.Equal(RoomStage.SeriesEnd, room.Stage);
        Assert.NotNull(results);
        var rows = results!.Results!.Rows;
        Assert.Equal(4, rows.Count);
        Assert.All(rows, r => Assert.Equal(r.Before + r.Delta, r.After));
        Assert.Equal(rows.OrderBy(r => r.RankAfter).Select(r => r.PlayerId), rows.Select(r => r.PlayerId));
        Assert.Equal(GameKind.TakmaAd, results.Results.Game);
        Assert.NotEmpty(results.Results.Summary);

        var end = f.Sender.LastState("c1");
        Assert.True(end.Results!.IsLastGame);
        Assert.Equal(room.Players.Max(p => p.Score), end.Results.Rows[0].After);

        await f.Manager.ExecuteAsync("c1", (r, id) => r.ReturnToLobby(id));
        Assert.Equal(RoomStage.Lobby, room.Stage);
        Assert.Equal(4, room.Players.Count);
    }

    [Fact]
    public void Ranks_share_ties()
    {
        var ranks = Ranking.Ranks(new Dictionary<string, int> { ["a"] = 5, ["b"] = 5, ["c"] = 3, ["d"] = 1 });
        Assert.Equal(new[] { 1, 1, 3, 4 }, new[] { ranks["a"], ranks["b"], ranks["c"], ranks["d"] });
    }
}

using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Games;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests;

public class JsonRoundTripTests
{
    // SignalR's default JSON hub protocol uses System.Text.Json with web defaults.
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static TheoryData<GameKind> AllGames()
    {
        var data = new TheoryData<GameKind>();
        foreach (var k in Enum.GetValues<GameKind>()) data.Add(k);
        return data;
    }

    private static GameViewDto RealView(GameKind kind)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var players = Enumerable.Range(1, 5).Select(i => new GamePlayer($"p{i}", $"P{i}", false, i)).ToList();
        var game = GameFactory.Create(kind);
        game.Start(new GameContext(players, time, new Random(2)));
        return game.BuildView("p1");
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void Room_state_with_each_view_type_round_trips(GameKind kind)
    {
        var view = RealView(kind);
        var state = new RoomStateDto("ABCD", RoomStage.Playing, "p1", "p1",
            [new PlayerDto("p1", "Ayşe", 3, 0, true, false, true)],
            new RoomSettingsDto(5), DateTimeOffset.UnixEpoch,
            new SeriesInfoDto(2, 7, kind, false), null, view,
            new RoundResultsDto(kind, "T", ["özet"], [new ScoreRowDto("p1", "Ayşe", 0, 1, 2, 3, 2, 1)], false, DateTimeOffset.UnixEpoch, ["p1"]),
            4, 8);

        var json = JsonSerializer.Serialize(state, Web);
        Assert.Contains($"\"$view\":\"{kind}\"", json);
        var back = JsonSerializer.Deserialize<RoomStateDto>(json, Web)!;

        Assert.IsType(view.GetType(), back.Game);
        // Records with collections don't compare structurally; compare re-serialized JSON instead.
        Assert.Equal(json, JsonSerializer.Serialize(back, Web));
    }

    [Fact]
    public void Game_event_and_action_round_trip()
    {
        var e = new GameEventDto(EventKinds.BidPlaced, new() { ["playerId"] = "p1", ["amount"] = "10" });
        var e2 = JsonSerializer.Deserialize<GameEventDto>(JsonSerializer.Serialize(e, Web), Web)!;
        Assert.Equal("10", e2.Data["amount"]);
        var a = new GameActionDto(Actions.SubmitGuess, Map: new() { ["Kartal"] = "p2" });
        var a2 = JsonSerializer.Deserialize<GameActionDto>(JsonSerializer.Serialize(a, Web), Web)!;
        Assert.Equal("p2", a2.Map!["Kartal"]);
    }
}

using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Games;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Series;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests;

/// <summary>
/// "Is every game registered everywhere?" Adding a new GameKind without wiring it up fails here
/// (server side) or at compile time (switches over GameKind are exhaustive: CS8509 is an error).
/// </summary>
public class GameRegistrationTests
{
    public static TheoryData<GameKind> AllGames()
    {
        var data = new TheoryData<GameKind>();
        foreach (var k in Enum.GetValues<GameKind>()) data.Add(k);
        return data;
    }

    private static (IMiniGame Game, FakeTimeProvider Time) Started(GameKind kind)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var players = Enumerable.Range(1, 5).Select(i => new GamePlayer($"p{i}", $"P{i}", false, i)).ToList();
        var game = GameFactory.Create(kind);
        game.Start(new GameContext(players, time, new Random(3)));
        return (game, time);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void Factory_creates_the_matching_game(GameKind kind)
    {
        Assert.Equal(kind, GameFactory.Create(kind).Kind);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void View_reports_its_game_and_is_a_registered_json_subtype(GameKind kind)
    {
        var (game, _) = Started(kind);
        var view = game.BuildView("p1");
        Assert.Equal(kind, view.Kind);
        Assert.EndsWith("View", view.GetType().Name);

        var derived = typeof(GameViewDto).GetCustomAttributes<JsonDerivedTypeAttribute>().ToList();
        var entry = Assert.Single(derived, d => d.DerivedType == view.GetType());
        Assert.Equal(kind.ToString(), entry.TypeDiscriminator);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void Catalog_has_rules_and_the_game_can_be_planned(GameKind kind)
    {
        var info = GameCatalog.Get(kind);
        Assert.Equal(kind, info.Kind);
        Assert.False(string.IsNullOrWhiteSpace(info.Title));
        Assert.NotEmpty(info.Rules);
        Assert.True(info.ReadSeconds > 0);

        // TakmaAd always opens a series; every other game must be in exactly one of the pools.
        var pools = (GameCatalog.MiddleGames.Contains(kind) ? 1 : 0) + (GameCatalog.Finals.Contains(kind) ? 1 : 0);
        Assert.Equal(kind == GameKind.TakmaAd ? 0 : 1, pools);
    }

    [Fact]
    public void Lobby_limit_lets_the_host_pick_every_middle_game()
    {
        Assert.Equal(SeriesLimits.MaxMiddleGames, GameCatalog.MiddleGames.Count);
        Assert.Equal(GameCatalog.MiddleGames.Count, GameCatalog.MiddleGames.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void Timed_phases_send_their_full_length(GameKind kind)
    {
        var (game, _) = Started(kind);
        var view = game.BuildView("p1");
        if (view.PhaseEndsAt is { } end)
        {
            Assert.NotNull(view.PhaseSeconds);
            Assert.Equal(view.PhaseSeconds!.Value, (end - DateTimeOffset.UnixEpoch).TotalSeconds, 3);
        }
        else
        {
            Assert.Null(view.PhaseSeconds);
        }
    }
}

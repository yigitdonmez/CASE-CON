using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Games;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Finals;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Server.Series;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Games;

/// <summary>Plays every game with bots and checks at every tick that no view leaks another player's secret.</summary>
public class PrivacyTests
{
    public static TheoryData<GameKind> AllGames()
    {
        var data = new TheoryData<GameKind>();
        foreach (var k in Enum.GetValues<GameKind>()) data.Add(k);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void Views_never_leak_secrets(GameKind kind)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var ids = Enumerable.Range(1, 5).Select(i => $"p{i}").ToList();
        var players = ids.Select((id, i) => new GamePlayer(id, $"P{i}", true, 3 - i)).ToList();
        var game = (MiniGameBase)GameFactory.Create(kind);
        game.Start(new GameContext(players, time, new Random(4), _ => { }));

        for (var step = 0; step < 20_000 && !game.IsFinished; step++)
        {
            time.Advance(TimeSpan.FromSeconds(0.2));
            game.Tick(time.GetUtcNow());
            if (step % 7 == 0) foreach (var id in ids) game.BotAct(id, time.GetUtcNow());
            if (game.IsFinished) break;
            foreach (var id in ids) Check(game, id, game.BuildView(id), ids);
        }
        Assert.True(game.IsFinished);
    }

    private static void Check(MiniGameBase game, string viewer, GameViewDto view, List<string> ids)
    {
        Assert.Equal(game.Phase, view.Phase);
        switch (game, view)
        {
            case (TakmaAdGame g, TakmaAdView v):
                Assert.Equal(g.NicknameOf(viewer), v.YourNickname);
                var json = JsonSerializer.Serialize(v);
                Assert.All(ids, id => Assert.DoesNotContain($"\"{id}\"", json)); // no nickname → player link
                break;
            case (AcikArtirmaGame g, AcikArtirmaView v):
                Assert.Equal(viewer == g.HintedPlayerId, v.YourHint is not null);
                break;
            case (FarkliEmojiGame g, FarkliEmojiView v):
                Assert.Equal(viewer == g.OddPlayerId ? g.OddEmoji : g.CommonEmoji, v.YourEmoji);
                break;
            case (SicakPaketGame g, SicakPaketView v):
                foreach (var p in v.Packages)
                {
                    var real = g.Get(p.Color);
                    Assert.Equal(viewer == real.FirstReceiverId, p.YourKnownValue is not null);
                    if (p.MustBeSent) Assert.Equal(viewer, real.HolderId);
                }
                break;
            case (ElBombasiGame g, ElBombasiView v):
                Assert.Equal(g.Phase == ElBombasiPhases.Playing && viewer == g.HolderId, v.YouHaveBomb);
                if (!v.YouHaveBomb) Assert.Null(v.ReceivedAt);
                if (g.Phase == ElBombasiPhases.Playing) Assert.Null(v.PhaseEndsAt); // the fuse is secret
                break;
            case (KaptanGame g, KaptanView v):
                var reveal = g.Phase == KaptanPhases.Reveal;
                Assert.Equal(reveal, v.AcceptCount is not null);
                Assert.Equal(reveal, v.Accepted is not null);
                break;
            case (SahteDedektorGame g, SahteDedektorView v):
                Assert.Equal(viewer == g.NarratorId, v.YourCommandIsTruth is not null);
                Assert.Equal(g.Phase == SahteDedektorPhases.Reveal, v.RevealedTruth is not null);
                Assert.Equal(g.Phase == SahteDedektorPhases.Reveal, v.RevealedVotes is not null);
                break;
            case (AzinlikGame g, AzinlikView v):
                Assert.Equal(g.Phase == AzinlikPhases.Reveal, v.RevealedChoices is not null);
                break;
            case (SoygunGame g, SoygunView v):
                Assert.Equal(g.Phase == SoygunPhases.Reveal, v.RevealedChoices is not null);
                break;
            case (OrtaklikGame g, OrtaklikView v):
                Assert.Equal(g.Phase == OrtaklikPhases.Reveal, v.RoundResults is not null);
                break;
            case (LiderAviGame g, LiderAviView v):
                Assert.Equal(viewer == g.NarratorId, v.YourCommandIsTruth is not null);
                Assert.Equal(g.Phase == LiderAviPhases.Reveal, v.RevealedTruth is not null);
                Assert.Equal(g.Phase == LiderAviPhases.Reveal, v.RevealedDeltas is not null);
                break;
            case (SonKasaGame g, SonKasaView v):
                if (g.Phase == SonKasaPhases.Deposit) Assert.Equal(0, v.VaultTotal);
                Assert.Equal(g.Phase == SonKasaPhases.Reveal, v.RevealedChoices is not null);
                break;
            case (SonTetikGame, SonTetikView):
                break;
            case (ParmakIziGame g, ParmakIziView v):
                // other players' reaction times stay hidden until the round's reveal
                Assert.Equal(g.Phase == ParmakIziPhases.Reveal, v.Presses.Count > 0);
                Assert.Equal(g.Phase == ParmakIziPhases.Armed, v.LightAt is not null);
                break;
            default:
                Assert.Fail($"Unexpected view {view.GetType().Name} for {game.Kind}");
                break;
        }
    }

    /// <summary>A player's own secret choice must never appear in another player's view before reveal.</summary>
    [Theory]
    [InlineData(GameKind.Azinlik, AzinlikPhases.Choose, Actions.Choose, "A", null, "YourChoice")]
    [InlineData(GameKind.Soygun, SoygunPhases.Choose, Actions.Choose, "Sabote", null, "YourChoice")]
    [InlineData(GameKind.SonTetik, SonTetikPhases.Decide, Actions.Choose, "Devam", null, "YourChoice")]
    [InlineData(GameKind.FarkliEmoji, FarkliEmojiPhases.Voting, Actions.Vote, null, null, "YourVoteTargetId")]
    [InlineData(GameKind.SonKasa, SonKasaPhases.Deposit, Actions.PlaceBet, null, 2, "YourDeposit")]
    public void Own_choice_is_not_visible_to_others(GameKind kind, string phase, string type, string? choice, int? number, string field)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var ids = Enumerable.Range(1, 4).Select(i => $"p{i}").ToList();
        var game = (MiniGameBase)GameFactory.Create(kind);
        game.Start(new GameContext(ids.Select(id => new GamePlayer(id, id, false, 5)).ToList(), time, new Random(1)));
        for (var guard = 0; game.Phase != phase && guard < 20; guard++)
        {
            time.Advance(game.PhaseEndsAt!.Value - time.GetUtcNow());
            game.Tick(time.GetUtcNow());
        }
        Assert.Equal(phase, game.Phase);

        game.HandleAction("p1", new GameActionDto(type, TargetPlayerId: "p3", Choice: choice, Number: number));

        object? Field(string id) { var v = game.BuildView(id); return v.GetType().GetProperty(field)!.GetValue(v); }
        Assert.NotNull(Field("p1"));
        Assert.All(ids.Skip(1), id => Assert.Null(Field(id)));
    }

    [Fact]
    public void Catalog_covers_all_games_with_rules()
    {
        foreach (var kind in Enum.GetValues<GameKind>())
        {
            var info = GameCatalog.Get(kind);
            Assert.InRange(info.Rules.Count, 3, 6);
            Assert.InRange(info.ReadSeconds, 15, 35);
            Assert.False(string.IsNullOrWhiteSpace(info.Tagline));
        }
        Assert.Equal("Final: Lider Avı", GameCatalog.Get(GameKind.LiderAvi).Title);
        Assert.Contains(GameCatalog.Get(GameKind.LiderAvi).Rules, r => r.Contains("Doğru bilirsen koyduğun kadar kazanırsın"));
    }
}

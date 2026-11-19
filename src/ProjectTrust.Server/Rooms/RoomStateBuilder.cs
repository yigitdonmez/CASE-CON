using ProjectTrust.Server.Series;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Rooms;

/// <summary>Builds the personalized <see cref="RoomStateDto"/> for one player.</summary>
public static class RoomStateBuilder
{
    public static RoomStateDto Build(Room room, string playerId)
    {
        var series = room.Series;
        var players = room.Players
            .Select(p => new PlayerDto(p.Id, p.Name, p.Score, p.ColorIndex, p.Id == room.HostId, p.IsBot, p.IsConnected))
            .ToList();

        return new RoomStateDto(
            Code: room.Code,
            Stage: room.Stage,
            YouId: playerId,
            HostId: room.HostId,
            Players: players,
            Settings: room.Settings,
            ServerNow: room.Time.GetUtcNow(),
            Series: series is null ? null : SeriesInfo(series, room.Settings),
            Intro: series?.Stage == RoomStage.Intro ? Intro(series, room.Settings) : null,
            // a late joiner has no view until the next game starts (the client shows a waiting screen)
            Game: series is { Stage: RoomStage.Playing, Game: { } game } && series.IsInGame(playerId) ? game.BuildView(playerId) : null,
            Results: series is { Stage: RoomStage.RoundResults or RoomStage.SeriesEnd, Results: { } r }
                ? r with { ReadyPlayerIds = series.ReadyPlayerIds }
                : null,
            MinPlayers: Room.MinPlayers,
            MaxPlayers: Room.MaxPlayers);
    }

    private static SeriesInfoDto SeriesInfo(SeriesRunner s, RoomSettingsDto settings) =>
        new(s.Index + 1, s.Plan.Count, s.CurrentKind, GameCatalog.IsFinal(s.CurrentKind))
        {
            Rules = Rules(s.CurrentKind, settings),
        };

    private static IntroDto Intro(SeriesRunner s, RoomSettingsDto settings)
    {
        var info = GameCatalog.Get(s.CurrentKind);
        return new IntroDto(info.Kind, info.Title, info.Tagline, Rules(info.Kind, settings), info.ReadSeconds, s.StageEndsAt, s.ReadyPlayerIds);
    }

    /// <summary>The catalog rules; the times in them are for normal tempo, so a different tempo adds a note.</summary>
    public static IReadOnlyList<string> Rules(GameKind kind, RoomSettingsDto settings)
    {
        var rules = GameCatalog.Get(kind).Rules;
        return settings.Tempo switch
        {
            GameTempo.Fast => [.. rules, "Tempo hızlı: yukarıdaki süreler dörtte üçüne iner."],
            GameTempo.Relaxed => [.. rules, "Tempo rahat: yukarıdaki süreler 1,5 katına çıkar."],
            _ => rules,
        };
    }
}

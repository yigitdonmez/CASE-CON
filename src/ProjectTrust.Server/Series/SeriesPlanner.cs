using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Series;

public static class SeriesPlanner
{
    public const int MinMiddle = SeriesLimits.MinMiddleGames, MaxMiddle = SeriesLimits.MaxMiddleGames,
        DefaultMiddle = SeriesLimits.DefaultMiddleGames;

    public static int ClampMiddleCount(int count) => Math.Clamp(count, MinMiddle, MaxMiddle);

    public static List<GameKind> Plan(int middleCount, Random rng) => Plan(new RoomSettingsDto(middleCount), rng);

    /// <summary>TakmaAd first, N distinct random middle games from the enabled pool, one random final.</summary>
    public static List<GameKind> Plan(RoomSettingsDto settings, Random rng)
    {
        var pool = settings.EnabledMiddleGames.Count > 0 ? settings.EnabledMiddleGames : GameCatalog.MiddleGames;
        var plan = new List<GameKind> { GameKind.TakmaAd };
        plan.AddRange(rng.Shuffled(pool).Take(Math.Min(ClampMiddleCount(settings.MiddleGameCount), pool.Count)));
        plan.Add(rng.Pick(GameCatalog.Finals));
        return plan;
    }
}

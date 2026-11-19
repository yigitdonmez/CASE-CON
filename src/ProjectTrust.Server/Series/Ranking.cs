namespace ProjectTrust.Server.Series;

public static class Ranking
{
    /// <summary>Competition ranking ("1, 1, 3"): tied scores share the rank.</summary>
    public static Dictionary<string, int> Ranks(IReadOnlyDictionary<string, int> scores) =>
        scores.ToDictionary(kv => kv.Key, kv => 1 + scores.Values.Count(s => s > kv.Value));
}

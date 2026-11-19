namespace ProjectTrust.Server.Rooms;

public static class RoomCodeGenerator
{
    /// <summary>Uppercase letters without the ambiguous I and O (digits are never used).</summary>
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const int Length = 4;

    public static string Next(Random rng, Func<string, bool> isTaken)
    {
        while (true)
        {
            var code = new string(Enumerable.Range(0, Length).Select(_ => Alphabet[rng.Next(Alphabet.Length)]).ToArray());
            if (!isTaken(code)) return code;
        }
    }

    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant();
}

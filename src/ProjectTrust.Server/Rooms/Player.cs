namespace ProjectTrust.Server.Rooms;

public sealed class Player
{
    public required string Id { get; init; }
    public required string Token { get; set; }
    public required string Name { get; init; }
    public required int ColorIndex { get; init; }
    public bool IsBot { get; init; }
    public string? ConnectionId { get; set; }
    public int Score { get; set; }
    public DateTimeOffset NextBotActionAt { get; set; }

    public bool IsConnected => IsBot || ConnectionId is not null;
    public bool IsConnectedHuman => !IsBot && ConnectionId is not null;
}

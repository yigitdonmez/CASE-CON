namespace ProjectTrust.Server.Rooms;

/// <summary>Delivers outgoing messages to connections (SignalR in production, a recorder in tests).</summary>
public interface IRoomSender
{
    Task SendAsync(IReadOnlyList<OutgoingMessage> messages);
}

public sealed class NullRoomSender : IRoomSender
{
    public Task SendAsync(IReadOnlyList<OutgoingMessage> messages) => Task.CompletedTask;
}

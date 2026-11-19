using Microsoft.Extensions.Time.Testing;
using ProjectTrust.Server.Rooms;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests.Infrastructure;

public sealed class RecordingSender : IRoomSender
{
    public List<OutgoingMessage> Messages { get; } = [];

    public Task SendAsync(IReadOnlyList<OutgoingMessage> messages)
    {
        lock (Messages) Messages.AddRange(messages);
        return Task.CompletedTask;
    }

    public List<RoomStateDto> StatesFor(string connectionId) =>
        Messages.Where(m => m.ConnectionId == connectionId && m.Method == ClientMethods.RoomState)
            .Select(m => (RoomStateDto)m.Payload!).ToList();

    public RoomStateDto LastState(string connectionId) => StatesFor(connectionId).Last();
}

/// <summary>A RoomManager with fake time, a seeded RNG and a recording sender.</summary>
public sealed class RoomFixture
{
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    public RecordingSender Sender { get; } = new();
    public RoomManager Manager { get; }

    public RoomFixture(int seed = 1) => Manager = new RoomManager(Time, Sender, new Random(seed));

    public async Task<(Room Room, JoinResultDto Host)> CreateAsync(string name = "Ayşe", string connection = "c1")
    {
        var result = await Manager.CreateRoomAsync(connection, name);
        Assert.True(result.Ok, result.Error);
        return (Manager.GetRoom(result.RoomCode)!, result);
    }

    public async Task AddBotsAsync(string hostConnection, int count)
    {
        for (var i = 0; i < count; i++) await Manager.ExecuteAsync(hostConnection, (room, id) => room.AddBot(id));
    }

    public async Task AdvanceAsync(double seconds, double step = 0.2)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += step)
        {
            Time.Advance(TimeSpan.FromSeconds(step));
            await Manager.TickAsync();
        }
    }
}

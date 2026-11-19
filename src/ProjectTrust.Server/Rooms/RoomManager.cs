using System.Collections.Concurrent;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Rooms;

/// <summary>
/// Owns all rooms and the connection → player map. Every mutation runs under the room lock and is
/// followed by a flush of that room's outbox.
/// </summary>
public sealed class RoomManager(TimeProvider time, IRoomSender sender, Random? random = null)
{
    private readonly ConcurrentDictionary<string, Room> _rooms = new();
    private readonly ConcurrentDictionary<string, (string Code, string PlayerId)> _connections = new();
    private readonly Random _random = random ?? new Random();
    private readonly Lock _createLock = new();

    public IReadOnlyCollection<Room> Rooms => _rooms.Values.ToList();
    public Room? GetRoom(string? code) => _rooms.GetValueOrDefault(RoomCodeGenerator.Normalize(code));

    private static JoinResultDto Fail(string error) => new(false, error, null, null, null);

    public async Task<JoinResultDto> CreateRoomAsync(string connectionId, string? playerName)
    {
        await LeaveAsync(connectionId);
        Room room;
        lock (_createLock)
        {
            var code = RoomCodeGenerator.Next(_random, _rooms.ContainsKey);
            room = new Room(code, time, new Random(_random.Next()));
            _rooms[code] = room;
        }
        var result = await AddHumanAsync(room, connectionId, playerName);
        if (!result.Ok) _rooms.TryRemove(room.Code, out _);
        return result;
    }

    public async Task<JoinResultDto> JoinRoomAsync(string connectionId, string? code, string? playerName)
    {
        await LeaveAsync(connectionId);
        var room = GetRoom(code);
        return room is null ? Fail("Oda bulunamadı.") : await AddHumanAsync(room, connectionId, playerName);
    }

    private async Task<JoinResultDto> AddHumanAsync(Room room, string connectionId, string? playerName)
    {
        JoinResultDto result;
        lock (room.Gate)
        {
            var (player, error) = room.AddHuman(playerName, connectionId);
            if (player is null) return Fail(error!);
            _connections[connectionId] = (room.Code, player.Id);
            result = new JoinResultDto(true, null, room.Code, player.Id, player.Token);
        }
        await FlushAsync(room);
        return result;
    }

    public async Task<JoinResultDto> RejoinAsync(string connectionId, string? code, string? playerId, string? token)
    {
        var room = GetRoom(code);
        if (room is null) return Fail("Oda bulunamadı.");
        if (_connections.TryGetValue(connectionId, out var current) && (current.Code != room.Code || current.PlayerId != playerId))
            await LeaveAsync(connectionId);

        JoinResultDto result;
        lock (room.Gate)
        {
            var player = room.Find(playerId);
            if (player is null || player.IsBot || string.IsNullOrEmpty(token) || player.Token != token)
                return Fail("Oturum bulunamadı. Lütfen odaya yeniden katıl.");
            if (player.ConnectionId is { } old && old != connectionId) _connections.TryRemove(old, out _);
            room.Attach(player, connectionId);
            _connections[connectionId] = (room.Code, player.Id);
            result = new JoinResultDto(true, null, room.Code, player.Id, player.Token);
        }
        await FlushAsync(room);
        return result;
    }

    public Task LeaveAsync(string connectionId) =>
        DetachConnectionAsync(connectionId, (room, id) => room.Leave(id));

    public Task DisconnectedAsync(string connectionId) =>
        DetachConnectionAsync(connectionId, (room, id) => room.Detach(id));

    private async Task DetachConnectionAsync(string connectionId, Action<Room, string> detach)
    {
        if (!_connections.TryRemove(connectionId, out var entry) || GetRoom(entry.Code) is not { } room) return;
        lock (room.Gate)
        {
            if (room.Find(entry.PlayerId)?.ConnectionId == connectionId) detach(room, entry.PlayerId);
        }
        await FlushAsync(room);
    }

    /// <summary>Runs a command for the player bound to this connection, under the room lock.</summary>
    public async Task ExecuteAsync(string connectionId, Action<Room, string> command)
    {
        if (!_connections.TryGetValue(connectionId, out var entry) || GetRoom(entry.Code) is not { } room) return;
        lock (room.Gate)
        {
            if (room.Find(entry.PlayerId)?.ConnectionId != connectionId) return;
            command(room, entry.PlayerId);
        }
        await FlushAsync(room);
    }

    public Task KickAsync(string connectionId, string? targetId) =>
        ExecuteAsync(connectionId, (room, id) =>
        {
            if (targetId is not null && room.Kick(id, targetId) is { } kicked) _connections.TryRemove(kicked, out _);
        });

    /// <summary>Advances every room's timers, flushes changes, removes long-empty rooms.</summary>
    public async Task TickAsync()
    {
        var now = time.GetUtcNow();
        List<Exception>? errors = null;
        foreach (var room in _rooms.Values)
        {
            try
            {
                bool expired;
                lock (room.Gate)
                {
                    room.Tick();
                    expired = room.IsExpired(now);
                }
                if (expired) _rooms.TryRemove(room.Code, out _);
                else await FlushAsync(room);
            }
            catch (Exception ex)
            {
                (errors ??= []).Add(ex); // one broken room must not stall the others
            }
        }
        if (errors is not null) throw new AggregateException(errors);
    }

    public async Task FlushAsync(Room room)
    {
        await room.SendGate.WaitAsync();
        try
        {
            List<OutgoingMessage> messages;
            lock (room.Gate) messages = room.Outbox.Drain();
            if (messages.Count > 0) await sender.SendAsync(messages);
        }
        finally
        {
            room.SendGate.Release();
        }
    }
}

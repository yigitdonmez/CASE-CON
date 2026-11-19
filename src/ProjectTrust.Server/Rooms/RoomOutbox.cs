using System.Text.Json;
using ProjectTrust.Server.Games.Core;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Rooms;

/// <summary>A message for one SignalR connection. Payload null = no arguments.</summary>
public sealed record OutgoingMessage(string ConnectionId, string Method, object? Payload);

/// <summary>
/// Collects what each connection must receive. States are only re-sent when the player's
/// personalized view actually changed (compared as JSON, ignoring ServerNow).
/// </summary>
public sealed class RoomOutbox(Room room)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly List<GameEvent> _events = [];
    private readonly List<string> _kicks = [];
    private readonly Dictionary<string, string> _lastState = [];

    public void Enqueue(GameEvent e) => _events.Add(e);
    public void EnqueueKick(string connectionId) => _kicks.Add(connectionId);
    public void ForgetLastState(string playerId) => _lastState.Remove(playerId);

    /// <summary>Must be called under the room lock. States first, then events, then kicks.</summary>
    public List<OutgoingMessage> Drain()
    {
        var messages = new List<OutgoingMessage>();
        var connected = room.Players.Where(p => p.IsConnectedHuman).ToList();

        foreach (var player in connected)
        {
            var state = RoomStateBuilder.Build(room, player.Id);
            var key = JsonSerializer.Serialize(state with { ServerNow = default }, Json);
            if (_lastState.TryGetValue(player.Id, out var last) && last == key) continue;
            _lastState[player.Id] = key;
            messages.Add(new OutgoingMessage(player.ConnectionId!, ClientMethods.RoomState, state));
        }

        foreach (var e in _events)
        {
            var dto = new GameEventDto(e.Kind, e.Data);
            foreach (var player in connected.Where(p => e.ToPlayerId is null || p.Id == e.ToPlayerId))
                messages.Add(new OutgoingMessage(player.ConnectionId!, ClientMethods.GameEvent, dto));
        }
        _events.Clear();

        messages.AddRange(_kicks.Select(c => new OutgoingMessage(c, ClientMethods.Kicked, null)));
        _kicks.Clear();
        return messages;
    }
}

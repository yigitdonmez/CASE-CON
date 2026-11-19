using Microsoft.AspNetCore.SignalR;
using ProjectTrust.Server.Rooms;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Hosting;

/// <summary>Thin SignalR facade; all rules live in <see cref="Room"/> and the games.</summary>
public sealed class GameHub(RoomManager rooms) : Hub
{
    private string Connection => Context.ConnectionId;

    public Task<JoinResultDto> CreateRoom(string playerName) => rooms.CreateRoomAsync(Connection, playerName);

    public Task<JoinResultDto> JoinRoom(string code, string playerName) => rooms.JoinRoomAsync(Connection, code, playerName);

    public Task<JoinResultDto> Rejoin(string code, string playerId, string token) => rooms.RejoinAsync(Connection, code, playerId, token);

    public Task LeaveRoom() => rooms.LeaveAsync(Connection);

    public Task UpdateSettings(RoomSettingsDto settings) => rooms.ExecuteAsync(Connection, (room, id) => room.UpdateSettings(id, settings));

    public Task KickPlayer(string playerId) => rooms.KickAsync(Connection, playerId);

    public Task AddBot() => rooms.ExecuteAsync(Connection, (room, id) => room.AddBot(id));

    public Task StartSeries() => rooms.ExecuteAsync(Connection, (room, id) => room.StartSeries(id));

    public Task SetReady() => rooms.ExecuteAsync(Connection, (room, id) => room.SetReady(id));

    public Task SendAction(GameActionDto action) => rooms.ExecuteAsync(Connection, (room, id) => room.HandleAction(id, action));

    public Task ReturnToLobby() => rooms.ExecuteAsync(Connection, (room, id) => room.ReturnToLobby(id));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await rooms.DisconnectedAsync(Connection);
        await base.OnDisconnectedAsync(exception);
    }
}

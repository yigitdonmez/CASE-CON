using Microsoft.AspNetCore.SignalR;
using ProjectTrust.Server.Rooms;

namespace ProjectTrust.Server.Hosting;

public sealed class HubRoomSender(IHubContext<GameHub> hub, ILogger<HubRoomSender> logger) : IRoomSender
{
    public async Task SendAsync(IReadOnlyList<OutgoingMessage> messages)
    {
        foreach (var m in messages)
        {
            try
            {
                var client = hub.Clients.Client(m.ConnectionId);
                if (m.Payload is null) await client.SendAsync(m.Method);
                else await client.SendAsync(m.Method, m.Payload);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Send {Method} to {Connection} failed", m.Method, m.ConnectionId);
            }
        }
    }
}

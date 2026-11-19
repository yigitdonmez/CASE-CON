using ProjectTrust.Server.Rooms;

namespace ProjectTrust.Server.Hosting;

/// <summary>Ticks every room about five times per second.</summary>
public sealed class RoomTicker(RoomManager rooms, ILogger<RoomTicker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(200);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await rooms.TickAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Room tick failed");
            }
        }
    }
}

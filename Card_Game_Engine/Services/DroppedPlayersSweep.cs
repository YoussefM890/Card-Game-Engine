
namespace Card_Game_Engine.Services;

/// <summary>
/// Every few seconds, removes people whose connection dropped longer ago than
/// <see cref="RoomsService.SeatKeptFor"/> and tells the rest of their room (or closes it, as when they leave).
/// </summary>
public class DroppedPlayersSweep : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(10);

    private readonly RoomsService _rooms;
    private readonly GameBroadcaster _broadcast;
    private readonly BotService _bots;

    public DroppedPlayersSweep(RoomsService rooms, GameBroadcaster broadcast, BotService bots)
    {
        _rooms = rooms;
        _broadcast = broadcast;
        _bots = bots;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await Sweep();
            }
            catch (Exception e)
            {
                _rooms.Report("Taking out people who are gone failed", e);
            }
        }
    }

    private async Task Sweep()
    {
        foreach (var (room, removed, closed) in _rooms.RemoveDroppedPlayers(DateTime.UtcNow))
        {
            if (closed)
            {
                var why = removed.Any(u => u.IsRoomOwner) ? "The host left, so the room closed." : "The room closed.";
                await _broadcast.RoomClosed(room.Users.Select(u => u.Id).ToList(), why);
                continue;
            }

            await _broadcast.RoomState(room);
            await room.Gate.WaitAsync();
            try
            {
                await _bots.Publish(room);
            }
            finally
            {
                room.Gate.Release();
            }
        }
    }
}

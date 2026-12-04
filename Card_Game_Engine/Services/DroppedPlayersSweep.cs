using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Microsoft.AspNetCore.SignalR;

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
    private readonly IHubContext<GameEngineController> _hub;

    public DroppedPlayersSweep(RoomsService rooms, GameBroadcaster broadcast, BotService bots,
        IHubContext<GameEngineController> hub)
    {
        _rooms = rooms;
        _broadcast = broadcast;
        _bots = bots;
        _hub = hub;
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
                Console.WriteLine("Dropped-players sweep failed: " + e);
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
                foreach (var user in room.Users)
                {
                    await _hub.Clients.User(user.Id).SendAsync("ReceiveAlert", new Alert(why, AlertTypeEnum.Warning));
                    await _hub.Clients.User(user.Id).SendAsync("ReceiveUserInfo", null);
                }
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

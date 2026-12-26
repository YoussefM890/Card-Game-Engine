using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.60: lets the time of each room pass or stand still, and tells its rules when a timer's time is over. Planned after
/// every change to a room (<see cref="BotService.Publish"/>), as the bots' turns are.
/// </summary>
public sealed class RoomClocks
{
    /// <summary>
    /// How long after a timer's end the rules hear of it: whatever a player did or chose in the last moment is still on its
    /// way (the browser sends an answer that was picked when its clock shows 0). A timer therefore always gives, never takes.
    /// </summary>
    public const double Grace = 750;

    private readonly RoomsService _rooms;
    private readonly Func<Room, Task> _publish;
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();

    /// <param name="publish">Tells everyone what a timer's end did (it plans the next one).</param>
    public RoomClocks(RoomsService rooms, Func<Room, Task> publish)
    {
        _rooms = rooms;
        _publish = publish;
        rooms.Closed += GiveUp;
    }

    /// <summary>
    /// The room's time passes, once the cards have moved, or stands still: before the start and after the end, in the
    /// debugger, when the bots were stopped, and while the game waits only for players who aren't here.
    /// </summary>
    /// <param name="acting">Who can do something now (GameBroadcaster.ActingPlayers).</param>
    public static void Pace(Room room, IReadOnlyCollection<int> acting)
    {
        if (Passes(room, acting)) room.Timers.Time.Go(room.AnimationBusyUntil);
        else room.Timers.Time.Stand();
    }

    private static bool Passes(Room room, IReadOnlyCollection<int> acting) =>
        room is { Started: true, Ended: false, IsPretend: false, IsDebugPaused: false, BotsStopped: false } &&
        (acting.Count == 0 || acting.Any(p => room.GetUserIdForPlayer(p) != null || room.GetBot(p) != null));

    /// <summary>Real milliseconds until the next timer's time is over, as players see it (null: none runs, or the time stands).</summary>
    /// <param name="seat">Only the timers this seat can tell the time of.</param>
    public static double? NextEnd(Room room, int? seat = null) =>
        room.Timers.NextOf(t => seat == null || Card_Game_Engine.Engine.Timers.ClockView.Knows(room, t, seat))?.EndsAt is { } end &&
        room.Timers.Time.StartsIn is { } startsIn ? startsIn + end - room.Timers.Time.Now : null;

    /// <summary>
    /// How long to wait until the next timer's end is told: its end and the grace, or until one comes to a moment a rule waits for. Of a time that is over already only what
    /// is left of the grace, so whoever goes on acting (bots, quick players) doesn't put the end off.
    /// </summary>
    public static TimeSpan? WaitTime(Room room) =>
        new[] { NextEnd(room) + Grace, NextMoment(room) }.Min() is { } next
            ? TimeSpan.FromMilliseconds(Math.Max(0, next) + 5) : null;

    /// <summary>
    /// Real milliseconds until a timer has as much time left as a rule waits for (null: none comes to that, or the time
    /// stands). No grace: a warning takes nothing from anyone, and it comes when players read that time on the clock.
    /// </summary>
    private static double? NextMoment(Room room) => room.Timers.Time.StartsIn + room.RuleService.NextMoment();

    /// <summary>Call after a change to the room, holding its gate: waits for the next timer's end, and for no other any more.</summary>
    public void Plan(Room room)
    {
        lock (_pending)
        {
            if (_pending.Remove(room.Id, out var old)) old.Cancel();
            if (WaitTime(room) is not { } time || _rooms.GetRoomById(room.Id) != room) return; // (it may have closed meanwhile)
            var cancel = _pending[room.Id] = new CancellationTokenSource();
            _ = WaitFor(room, time, cancel.Token);
        }
    }

    /// <summary>The room was closed: nobody waits for its timers any more.</summary>
    private void GiveUp(Room room)
    {
        lock (_pending)
            if (_pending.Remove(room.Id, out var old)) old.Cancel();
    }

    private async Task WaitFor(Room room, TimeSpan time, CancellationToken cancel)
    {
        try
        {
            await Task.Delay(time, cancel);
            await room.Gate.WaitAsync(cancel);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (cancel.IsCancellationRequested || _rooms.GetRoomById(room.Id) != room) return;
            await Due(room);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Room {room.Id}: a timer's end failed: {e}");
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>The wait is over: the timers that ended are told to the rules, and everyone hears what came of it.</summary>
    public async Task Due(Room room)
    {
        if (room.RuleService.EndTimers(Grace)) await _publish(room);
        else Plan(room); // (a clock that is a little ahead of the other)
    }
}

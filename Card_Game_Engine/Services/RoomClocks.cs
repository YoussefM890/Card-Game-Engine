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
    /// v0.61: only one that some player sees or hears (<see cref="GraceOf"/>).
    /// </summary>
    public const double Grace = 750;

    /// <summary>
    /// v0.61: after its clocks told a room something they leave it alone for so many times as long as that took (rules and
    /// tables), and at least <see cref="LeastRest"/> milliseconds. One room whose rules are heavy, or that has many short timers,
    /// gets slower itself instead of keeping the server from all others: it takes about a third of one core at most.
    /// </summary>
    private const double RestForWork = 2;

    public const double LeastRest = 50, MostRest = 1000;

    private readonly RoomsService _rooms;
    private readonly Func<Room, Task> _publish, _publishUnknown;
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();

    /// <summary>Until when each room's clocks leave it alone (of this computer's own running time).</summary>
    private readonly Dictionary<string, long> _rests = new();

    /// <param name="publish">Tells everyone what a timer's end did (it plans the next one).</param>
    /// <param name="publishUnknown">v0.61: the same when only timers no player knows of ended: whoever is about to do something isn't disturbed by it.</param>
    public RoomClocks(RoomsService rooms, Func<Room, Task> publish, Func<Room, Task>? publishUnknown = null)
    {
        _rooms = rooms;
        _publish = publish;
        _publishUnknown = publishUnknown ?? publish;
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
        new[] { NextTold(room), NextMoment(room) }.Min() is { } next
            ? TimeSpan.FromMilliseconds(Math.Max(0, next) + 5) : null;

    /// <summary>Real milliseconds until the rules hear of an end (null: no timer runs, or the time stands).</summary>
    private static double? NextTold(Room room) => room.Timers.Time.StartsIn +
        room.Timers.All.Where(t => t.Runs).Min(t => t.EndsAt + GraceOf(room, t)) - room.Timers.Time.Now;

    /// <summary>
    /// The grace of one timer. v0.61: one that no player sees or hears (shown nowhere, or a short one, the beat of a game) has none,
    /// for nobody can hurry to be in time for it: 0.3 seconds are 0.3 seconds, and 5 are 5. But when it limits a question an
    /// answer may be on its way.
    /// </summary>
    private static double GraceOf(Room room, Card_Game_Engine.Engine.Timers.RunningTimer timer) =>
        Card_Game_Engine.Engine.Timers.ClockView.IsKnown(room, timer) ? Grace : 0;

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
        {
            if (_pending.Remove(room.Id, out var old)) old.Cancel();
            _rests.Remove(room.Id);
        }
    }

    /// <summary>How long the clocks leave a room alone after telling it something that took so long.</summary>
    public static TimeSpan RestAfter(TimeSpan work) =>
        TimeSpan.FromMilliseconds(Math.Clamp(work.TotalMilliseconds * RestForWork, LeastRest, MostRest));

    /// <summary>What is left of a room's rest.</summary>
    private TimeSpan RestOf(Room room)
    {
        lock (_pending) return TimeSpan.FromMilliseconds(Math.Max(0, _rests.GetValueOrDefault(room.Id) - Environment.TickCount64));
    }

    private async Task WaitFor(Room room, TimeSpan time, CancellationToken cancel)
    {
        try
        {
            await Task.Delay(time, cancel);
            if (RestOf(room) is var rest && rest > TimeSpan.Zero) await Task.Delay(rest, cancel);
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
        var worked = System.Diagnostics.Stopwatch.StartNew();
        if (!room.RuleService.EndTimers(t => GraceOf(room, t)))
        {
            Plan(room); // (a clock that is a little ahead of the other)
            return;
        }

        var publishing = (room.RuleService.ToldOnlyUnknown != null ? _publishUnknown : _publish)(room);
        var rest = RestAfter(worked.Elapsed); // (the work itself: not how long a slow browser takes to get its table)
        lock (_pending)
            if (_rooms.GetRoomById(room.Id) == room) _rests[room.Id] = Environment.TickCount64 + (long)rest.TotalMilliseconds;
        await publishing;
    }
}

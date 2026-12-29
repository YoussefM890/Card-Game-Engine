using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Timers;

/// <summary>A timer as the play screen shows it: what the game says of it, and how long it runs in this room.</summary>
/// <param name="Seconds">How long it runs now: as the host set it, else as the game says (null: a formula says it; 0: no limit).</param>
/// <param name="GameSeconds">What the game says (null: a formula).</param>
/// <param name="HostSets">The host may change it in the lobby.</param>
/// <param name="OnlyOff">The steps that start it say how long it runs: the host can only choose no limit.</param>
public sealed record TimerView(TimerDefinition Timer, string Name, string Place, double? Seconds, double? GameSeconds, bool HostSets, bool OnlyOff)
{
    public static List<TimerView> Of(Room room) => room.TimerDefinitions.Select(t =>
    {
        var bySteps = room.StepsSayTheTime(t);
        var seconds = t.HostMaySet && room.TimerTimes.TryGetValue(t.Id, out var chosen) && (chosen == 0 || !bySteps) ? chosen : t.PlainSeconds;
        return new TimerView(t, t.Shown, TimerPlaces.Of(t), seconds, t.PlainSeconds, room.HostMaySet(t), bySteps);
    }).ToList();
}

/// <summary>A started timer at the moment it was sent; the browser counts on from there. Times in milliseconds.</summary>
/// <param name="Player">The player it runs for, or whose it is (null: nobody).</param>
/// <param name="Runs">False: paused.</param>
/// <param name="StartsIn">Until its time passes (cards still move); null: the game's time stands still for now.</param>
/// <param name="ForMe">This viewer is the one it runs for, or whom it limits: they hear and feel the last seconds.</param>
public sealed record ClockView(int Id, int? Player, double Left, double Length, bool Runs, double? StartsIn, bool ForMe)
{
    public static List<ClockView> Of(Room room, int? viewer)
    {
        var now = room.Timers.Time.Now;
        return room.Timers.All.Where(t => !t.Aside && Told(room, t, viewer)).Select(t => new ClockView(t.TimerId, t.Owner ?? t.For, Math.Round(t.LeftAt(now)), t.Length, t.Since != null,
            room.Timers.Time.StartsIn, IsFor(room, t, viewer))).ToList();
    }

    /// <summary>It runs for this player, is theirs, or limits a question they still have to answer.</summary>
    private static bool IsFor(Room room, RunningTimer timer, int? viewer) => viewer is { } me && ((timer.Owner ?? timer.For) == me || Limits(room, timer, me));

    private static bool Limits(Room room, RunningTimer timer, int me) =>
        room.RuleService.Asking is { TimerId: { } limit } question && limit == timer.TimerId && question.Waiting.Contains(me) && (timer.Owner == null || timer.Owner == me);

    private static TimerDefinition? Hidden(Room room, RunningTimer timer) =>
        room.TimerDefinitions.FirstOrDefault(t => t.Id == timer.TimerId) is { } definition && TimerPlaces.Of(definition) == TimerPlaces.Hidden ? definition : null;

    /// <summary>
    /// v0.61: a short timer is nobody's clock, whatever place the game gives it: tenths of a second would only flicker. Only on a
    /// question it limits it is one like any other.
    /// </summary>
    private static bool IsOnlyABeat(Room room, RunningTimer timer, int? viewer) => timer.IsShort && !(viewer is { } me && Limits(room, timer, me));

    /// <summary>Whether a bot on this seat acts before its end: one that is shown nowhere only counts for the player it is for.</summary>
    public static bool Knows(Room room, RunningTimer timer, int? viewer) => !IsOnlyABeat(room, timer, viewer) && (Hidden(room, timer) == null || IsFor(room, timer, viewer));

    /// <summary>
    /// v0.61: whether any player sees or hears it. Nobody can hurry for one that no player knows of: it ends exactly on time
    /// (RoomClocks.Grace), and its end is no reason for a bot to start over (BotService).
    /// </summary>
    public static bool IsKnown(Room room, RunningTimer timer) => room.Players.Any(p => Told(room, timer, p.Id));

    private static bool HasSound(TimerDefinition hidden) => !string.IsNullOrWhiteSpace(hidden.LastSound) &&
        !string.Equals(hidden.LastSound.Trim(), Card_Game_Engine.Engine.Appearance.SoundCatalog.None, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether this viewer's screen gets it. One that is shown nowhere is not seen and not heard, so nobody is told of it, but
    /// for who has it on the question they answer (there it is a clock like any other), and who hears the sound the game
    /// gives its last seconds.
    /// </summary>
    private static bool Told(Room room, RunningTimer timer, int? viewer) => !IsOnlyABeat(room, timer, viewer) && (Hidden(room, timer) is not { } hidden ||
        viewer is { } me && (Limits(room, timer, me) || HasSound(hidden) && IsFor(room, timer, me)));
}

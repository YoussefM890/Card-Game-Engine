namespace Card_Game_Engine.Engine.Timers;

/// <summary>One timer that was started and not stopped. All in milliseconds of the room's <see cref="GameTime"/>.</summary>
/// <param name="Owner">Whose it is, for a timer each player has (null: the game's).</param>
/// <param name="For">The player it runs for: me in its rules (null: nobody).</param>
/// <param name="Since">When <paramref name="Left"/> was true (null: paused); once it is over: when it ended.</param>
/// <param name="Aside">Over, and out of the way: a question had started it, so starting it again doesn't undo that it ended.</param>
/// <param name="Over">Its time is over and the rules haven't been told yet (they are waiting for an answer, or for the debugger).</param>
public sealed record RunningTimer(int TimerId, int? Owner, int? For, double Length, double Left, double? Since, bool Over = false,
    bool Aside = false)
{
    /// <summary>Down to this much time left the rules were told its moments ("10 seconds left"), or it never had more.</summary>
    public double Told { get; init; } = Length;

    /// <summary>The same for the rules that only show or play something: they hear of a moment also while a question is open.</summary>
    public double Heard { get; init; } = Length;

    public bool Runs => Since != null && !Over;

    /// <summary>v0.61: a beat of the game rather than a clock for players (<see cref="TimerDefinition.ShortUnder"/>).</summary>
    public bool IsShort => Length < TimerDefinition.ShortUnder * 1000;

    public double LeftAt(double now) => Over ? 0 : Since is { } since ? Math.Max(0, Left - (now - since)) : Left;

    /// <summary>The moment its time is over (null: it doesn't run).</summary>
    public double? EndsAt => Runs ? Since!.Value + Left : null;
}

/// <summary>
/// v0.60: the timers of a room that were started. A timer is there once for the game, or once for each player. Changed by
/// rules (Start Timer, Change Timer), by a question with a time limit, and by the time itself.
/// </summary>
public sealed class RunningTimers
{
    private List<RunningTimer> _all = new();

    public RunningTimers(GameTime time) => Time = time;

    public GameTime Time { get; }

    public IReadOnlyList<RunningTimer> All => _all;

    public RunningTimer? Of(int timerId, int? owner) => Of(_all, timerId, owner);

    public static RunningTimer? Of(IReadOnlyList<RunningTimer> timers, int timerId, int? owner) => timers.FirstOrDefault(t => Is(t, timerId, owner));

    private static bool Is(RunningTimer t, int timerId, int? owner) => t.TimerId == timerId && t.Owner == owner && !t.Aside;

    /// <summary>
    /// v0.61: when the end (or the moment) of a short timer came whose rules run right now (null: none do). A short timer they
    /// start goes on from there, not from now: the few milliseconds until the rules hear of an end don't add up, so one that
    /// starts itself again keeps an even pace. Set by who runs the rules.
    /// </summary>
    public double? Beat { get; set; }

    /// <summary>
    /// When one that is started now begins. After a hold-up (a busy server) at most half of a short one's time is over already:
    /// what was missed is left out, instead of made up for in a rush.
    /// </summary>
    private double Begins(double length)
    {
        var now = Time.Now;
        return Beat is { } beat && length < TimerDefinition.ShortUnder * 1000 ? Math.Clamp(beat, now - length / 2, now) : now;
    }

    /// <summary>Starts it, or starts it again from the beginning. No time to run: it goes away.</summary>
    /// <param name="left">Not all of it is left: this many milliseconds (null: all).</param>
    public void Start(TimerDefinition timer, int? owner, int? player, double seconds, double? left = null)
    {
        Stop(timer.Id, owner);
        if (seconds <= 0) return;
        var length = Math.Clamp(seconds, TimerDefinition.LeastSeconds, TimerDefinition.MostSeconds) * 1000;
        var rest = Math.Min(left ?? length, length);
        // (what it came to before is told already, or waits aside: a moment comes once, however often a player goes back)
        _all.Add(new RunningTimer(timer.Id, owner, player, length, rest, Begins(length)) { Told = rest, Heard = rest });
    }

    /// <summary>It goes away: nothing is told.</summary>
    public void Stop(int timerId, int? owner) => _all.RemoveAll(t => Is(t, timerId, owner));

    /// <summary>
    /// It goes out of the way, but what it came to stays to be told, whatever is done with the timer from now on: its end, or a
    /// moment the rules couldn't hear of while a question was open. <see cref="ForgetAside"/> takes away those with nothing to tell.
    /// </summary>
    public void SetAside(int timerId, int? owner) =>
        Change(timerId, owner, t => t.Over ? t with { Aside = true } : t with { Left = t.LeftAt(Time.Now), Since = null, Aside = true });

    /// <summary>Everything that waited is told: those that were only kept for it go away.</summary>
    public void ForgetAside() => _all.RemoveAll(t => t is { Aside: true, Over: false });

    /// <summary>The rules are told that a timer has so much left: all of them, or only those that change nothing.</summary>
    public void Tell(RunningTimer timer, double left, bool onlyHeard)
    {
        var at = _all.FindIndex(t => ReferenceEquals(t, timer));
        if (at >= 0) _all[at] = timer with { Heard = Math.Min(timer.Heard, left), Told = onlyHeard ? timer.Told : Math.Min(timer.Told, left) };
    }

    public void Pause(int timerId, int? owner) =>
        Change(timerId, owner, t => t.Runs ? t with { Left = t.LeftAt(Time.Now), Since = null } : t);

    public void Continue(int timerId, int? owner) =>
        Change(timerId, owner, t => t is { Since: null, Over: false } ? t with { Since = Time.Now } : t);

    /// <summary>
    /// More time, or less (never below 0). One whose time was over, and nobody was told, runs again. With more time than it was
    /// told, it comes down to those moments again.
    /// </summary>
    public void Add(int timerId, int? owner, double seconds) => Change(timerId, owner, t =>
    {
        var left = Math.Clamp(t.LeftAt(Time.Now) + seconds * 1000, 0, TimerDefinition.MostSeconds * 1000);
        if (left <= 0 && t.Over) return t;
        return t with
        {
            Left = left, Length = Math.Max(t.Length, left), Since = t.Since == null && !t.Over ? null : Time.Now, Over = false,
            Told = Math.Max(t.Told, left), Heard = Math.Max(t.Heard, left),
        };
    });

    private void Change(int timerId, int? owner, Func<RunningTimer, RunningTimer> change)
    {
        var at = _all.FindIndex(t => Is(t, timerId, owner));
        if (at >= 0) _all[at] = change(_all[at]);
    }

    /// <summary>The next one whose time is over, by its end; null: none runs.</summary>
    public RunningTimer? Next => NextOf(_ => true);

    public RunningTimer? NextOf(Func<RunningTimer, bool> counts) => _all.Where(t => t.Runs && counts(t)).MinBy(t => t.EndsAt);

    /// <summary>
    /// Those whose time has been over for so long, the first to end first. They stay here, marked as over, until the rules
    /// can be told (<see cref="TakeOver"/>).
    /// </summary>
    public List<RunningTimer> MarkOver(double grace) => MarkOver(_ => grace);

    /// <param name="grace">How long for each.</param>
    public List<RunningTimer> MarkOver(Func<RunningTimer, double> grace)
    {
        var now = Time.Now;
        var over = _all.Where(t => t.EndsAt <= now - grace(t)).OrderBy(t => t.EndsAt).ToList();
        _all.RemoveAll(over.Contains);
        _all.AddRange(over.Select(t => t with { Over = true, Left = 0, Since = t.EndsAt })); // (told in this order)
        return over;
    }

    /// <summary>The first one whose end nobody was told (null: none).</summary>
    public RunningTimer? FirstOver => _all.FirstOrDefault(t => t.Over);

    /// <summary>The first one whose end nobody was told: it goes away (null: none).</summary>
    public RunningTimer? TakeOver()
    {
        var at = _all.FindIndex(t => t.Over);
        if (at < 0) return null;
        var over = _all[at];
        _all.RemoveAt(at);
        return over;
    }

    public void Clear() => _all.Clear();

    // ---- saved with the game (Undo, Step back, pretend games)

    /// <summary>What there is now, to put back later: what is left counts, not the moment it would end.</summary>
    public List<RunningTimer> Saved()
    {
        var now = Time.Now;
        return _all.Select(t => t with { Left = t.LeftAt(now), Since = t.Since == null ? null : 0 }).ToList();
    }

    /// <summary>As saved; those that ran go on from now.</summary>
    public void PutBack(IEnumerable<RunningTimer> saved)
    {
        var now = Time.Now;
        _all = saved.Select(t => t with { Since = t.Since == null ? null : now }).ToList();
    }
}

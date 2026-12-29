using System.Globalization;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Engine.Triggers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.60: rules that start when a timer has so much time left (<see cref="TimeLeftTrigger"/>). A moment is reached whenever the
/// time left comes from above it down to it or below, by itself or because a step takes time away; each timer keeps how far
/// down it was told (<see cref="RunningTimer.Told"/>), and time given to it lifts that again. Every moment on the way is told, in
/// order, and then the end. While other rules wait, both wait too, and both are forgotten when those rules start or stop the timer.
/// </summary>
public partial class RuleService
{
    /// <summary>Most moments told one after the other: rules that keep turning a timer back would never come to an end.</summary>
    private const int MostMoments = 100;

    /// <summary>A rule that waits for a moment of a timer. <see cref="OnlyTells"/>: it changes nothing in the game.</summary>
    private sealed record TimeLeftRule(Rule Rule, Trigger Trigger, bool OnlyTells);

    /// <summary>A moment of a running timer, in milliseconds left, and the rule that waits for it.</summary>
    private sealed record Moment(RunningTimer Timer, double At, string Said, TimeLeftRule Starts)
    {
        /// <summary>It is still to come, or came and wasn't told.</summary>
        public bool IsOpen => At < (Starts.OnlyTells ? Timer.Heard : Timer.Told);

        /// <summary>When the timer came to it, on the game's time (one a step brought there: now).</summary>
        public double CameAt(double now) => Timer switch
        {
            { Over: true, Since: { } end } => end - At,
            { Since: not null } => now - (At - Timer.LeftAt(now)),
            _ => now,
        };
    }

    private (List<Rule> Of, List<TimeLeftRule> Rules)? _timeLeftRules;

    /// <summary>The rules of the game that wait for a moment of a timer (looked for once a game).</summary>
    private List<TimeLeftRule> TimeLeftRules
    {
        get
        {
            if (_timeLeftRules is not { } known || !ReferenceEquals(known.Of, _room.Rules))
                _timeLeftRules = known = (_room.Rules, _room.Rules.SelectMany(rule => rule.Triggers.Where(t => t.Id == (int)TriggerEnum.TimeLeft)
                    .Select(t => new TimeLeftRule(rule, t, OnlyTells(rule)))).ToList());
            return known.Rules;
        }
    }

    /// <summary>Every step of a rule only shows or plays something (Show Message, Play Sound, Show Animation).</summary>
    public static bool OnlyTells(Rule rule) => RuleItems.AllSteps(rule).All(step => EngineRegistry.GetAction(step.Id)?.Definition.OnlyTells == true);

    /// <summary>The open moments of the timers as they are now.</summary>
    private IEnumerable<Moment> OpenMoments()
    {
        if (_room.Timers.All.Count == 0 || TimeLeftRules.Count == 0) yield break;
        foreach (var running in _room.Timers.All.ToList())
        {
            if (_room.Timer(running.TimerId) is not { } timer) continue;
            foreach (var starts in TimeLeftRules.Where(r => TimeLeftTrigger.Fits(r.Trigger, timer)))
                if (MomentOf(starts, running, timer) is { IsOpen: true } moment) yield return moment;
        }
    }

    /// <summary>
    /// When it is, worked out as the game is now, for the player the timer runs for. Percent are those of the whole time as its
    /// ring shows it, which grows when the timer gets more time than it ever had. Null: at no moment (0, its end, is no moment).
    /// </summary>
    private Moment? MomentOf(TimeLeftRule starts, RunningTimer running, TimerDefinition timer)
    {
        double? given;
        try
        {
            given = TimeLeftTrigger.Amount(starts.Trigger, () => new ExpressionContext(_room, GameSnapshot.LiveOf(_room), running.For));
        }
        catch (Exception e) when (e is ExpressionException or ArgumentException)
        {
            _room.ReportRuleProblem($"{RuleName(starts.Rule)}: how much time {timer.Shown} has left", e.Message);
            return null;
        }

        if (given is not { } amount || double.IsNaN(amount) || amount <= 0) return null;
        var percent = TimeLeftTrigger.InPercent(starts.Trigger);
        var said = amount.ToString("0.##", CultureInfo.InvariantCulture) + (percent ? "% of its time" : amount == 1 ? " second" : " seconds");
        return new Moment(running, percent ? running.Length * amount / 100 : amount * 1000, $"{timer.Shown} has {said} left", starts);
    }

    /// <summary>
    /// So many milliseconds of the game's time until a running timer comes down to a moment a rule waits for (null: to none).
    /// v0.61: 0 when one came already and can be told now: time goes on while a table is sent, so a moment can pass after the
    /// rules were asked and before the room is told when to wake up.
    /// </summary>
    public double? NextMoment()
    {
        var now = _room.Timers.Time.Now;
        if (ToTell(now).Any()) return 0;
        double? next = null;
        foreach (var moment in OpenMoments().Where(m => m.Timer.Runs))
            if (moment.Timer.LeftAt(now) - moment.At is > 0 and var time && !(time >= next)) next = time;
        return next;
    }

    /// <summary>A timer came to something the rules couldn't be told while a question was open: its end, or a moment.</summary>
    private bool IsUntold(RunningTimer? timer) => timer != null &&
        (timer.Over || OpenMoments().Any(m => ReferenceEquals(m.Timer, timer) && timer.LeftAt(_room.Timers.Time.Now) <= m.At));

    /// <summary>
    /// The moments the timers came down to that the rules can be told now; not those that came after an end nobody was told yet.
    /// While a question is open only the rules that change nothing hear of it, at once: that is when a warning is needed most.
    /// The others wait for the answer, as with a timer's end. What is told and what the room wakes up for are asked here, both:
    /// else a moment is waited for that can't be told, or one that came is forgotten.
    /// </summary>
    private IEnumerable<Moment> ToTell(double now)
    {
        if (_room is not { Started: true, Ended: false } || Current is { Question: null }) return Array.Empty<Moment>();
        var over = Current == null ? _room.Timers.FirstOver?.Since : null;
        return OpenMoments().Where(m => m.Timer.LeftAt(now) <= m.At && (Current == null || m.Starts.OnlyTells) && !(m.CameAt(now) > over));
    }

    /// <summary>Tells the rules the moments the timers came down to, the first to come first. False: there was none.</summary>
    private bool TellMoments()
    {
        var told = 0;
        while (true)
        {
            var now = _room.Timers.Time.Now;
            var passed = ToTell(now).ToList();
            if (passed.MinBy(m => m.CameAt(now)) is not { } first) break;
            if (++told > MostMoments)
            {
                foreach (var moment in passed) _room.Timers.Tell(moment.Timer, 0, onlyHeard: Current != null);
                _room.ReportRuleProblem(RuleName(first.Starts.Rule), $"it keeps turning the timer back to where it starts this rule again ({first.Said}), so it was stopped");
                break;
            }

            // (every rule that waits for the same moment, in the rules' order)
            Tell(first, passed.Where(m => ReferenceEquals(m.Timer, first.Timer) && m.At == first.At).Select(m => m.Starts.Rule).Distinct().ToList());
        }

        return told > 0;
    }

    private void Tell(Moment moment, List<Rule> rules)
    {
        var waiting = Current;
        var cameAt = moment.CameAt(_room.Timers.Time.Now);
        Tells(moment.Timer);
        _room.Timers.Tell(moment.Timer, moment.At, onlyHeard: waiting != null);
        if (waiting == null) _room.Debugger?.Save(_room);
        var whose = moment.Timer.For is { } id ? $" ({PlayerName(id)})" : "";
        var run = new RunState(moment.Timer.For is { } player ? SeatUser.IdFor(player) : null, moment.Said + whose) { OnlyTells = waiting != null, ByTimer = true };
        // v0.59: what the asked player may still take back is told to nobody. A rule that reads it makes it final
        using var watch = WatchOpenValues(waiting);
        var live = GameSnapshot.LiveOf(_room);
        var context = new TriggerContext(_room, live, live) { IsEventCheck = true, Me = moment.Timer.For };
        var families = new Dictionary<string, object>();
        foreach (var rule in rules) run.Queue.AddRange(ActionsOf(rule, context, FamilyGroup(rule, families), run));
        try
        {
            StartFor(moment.Timer, cameAt, run);
        }
        finally
        {
            if (waiting != null) Current = waiting; // (the question is still open)
        }

        if (watch is { Seen: true }) waiting!.WayBack = null;
    }
}

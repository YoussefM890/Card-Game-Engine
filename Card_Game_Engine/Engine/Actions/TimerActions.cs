using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>What Start Timer, Change Timer and a time limit share: the timer named, and whose it is.</summary>
internal static class TimerActionParams
{
    public static ParameterDefinition Timer => new()
    {
        Id = (int)P.Timer, Key = "timer", Display = "Timer", Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Timers,
        Description = "One of the game's timers (made on the Timers page).",
    };

    /// <summary>The time limit of a question: a timer of the game.</summary>
    public static ParameterDefinition Limit => new()
    {
        Id = (int)P.TimeLimit, Key = "timeLimit", Code = "timer", Display = "Time limit", Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Timers,
        Feature = BuilderFeatures.Timers,
        Description = "A timer: when it ends, the default answer counts for whoever hasn't answered, and the rules carry on. One that already runs " +
                      "(a turn clock) goes on, and what is left of it counts; else the question starts it, and takes it away once everyone has answered. " +
                      "Empty: the game waits as long as it takes.",
    };

    public static TimerDefinition Of(Action action, Room room, string step)
    {
        var named = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Timer);
        if (string.IsNullOrWhiteSpace(named)) throw new ArgumentException($"{step}: no timer is chosen.");
        return TimerDefinition.Find(room.TimerDefinitions, named) ?? throw new ArgumentException($"{step}: this game has no timer \"{named}\".");
    }

    public static int? LimitOf(Action action, Room room, string step)
    {
        var named = RetrievalUtils.GetStringParameterValue(action.Parameters, P.TimeLimit);
        if (string.IsNullOrWhiteSpace(named)) return null;
        return (TimerDefinition.Find(room.TimerDefinitions, named) ?? throw new ArgumentException($"{step}: this game has no timer \"{named}\".")).Id;
    }

    /// <summary>
    /// Every step that starts it says for how long, and it is no question's limit: then the time the timer itself has counts
    /// nowhere, nor another one the host would choose for it.
    /// </summary>
    public static bool StepsSayTheTime(TimerDefinition timer, IEnumerable<Action> steps)
    {
        var started = false;
        foreach (var step in steps)
        {
            if (timer.Is(RetrievalUtils.GetStringParameterValue(step.Parameters, P.TimeLimit))) return false;
            if (step.Id != (int)ActionEnum.StartTimer || !timer.Is(RetrievalUtils.GetStringParameterValue(step.Parameters, P.Timer))) continue;
            if (string.IsNullOrWhiteSpace(RetrievalUtils.GetStringParameterValue(step.Parameters, P.Seconds))) return false;
            started = true;
        }

        return started;
    }

    /// <summary>The player a step names (null: none was written).</summary>
    public static int? PlayerOf(Action action, ExpressionContext formulas, string step)
    {
        var who = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Player);
        if (string.IsNullOrWhiteSpace(who)) return null;
        var id = Expression.ValueFor(new VariableDefinition { Name = "For player", Type = VariableTypeEnum.Player }, who, formulas);
        return id.Length > 0 ? int.Parse(id) : throw new ArgumentException($"{step}: \"{who}\" names no player right now.");
    }

    /// <summary>Whose timer a step means, and the player it runs for: the one named; none: the game's, or every player's own.</summary>
    public static List<(int? Owner, int? For)> Owners(TimerDefinition timer, int? player, Room room) =>
        !timer.Each ? new() { (null, player) }
        : player != null ? new() { (player, player) }
        : room.Players.Select(p => ((int?)p.Id, (int?)p.Id)).ToList();
}

/// <summary>v0.60: a timer begins to run, from the beginning also when it runs already ("the next player's turn" is one step).</summary>
public class StartTimerAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.StartTimer, Key = "startTimer", Display = "Start Timer",
        Feature = BuilderFeatures.Timers,
        Sentence = "Start {timer}[ for {player}][, {seconds} second(s)]",
        Required = new() { new[] { (int)P.Timer } },
        Description = "Starts one of the game's timers. One that runs already starts again from the beginning: \"the clock goes to the next " +
                      "player\" is this one step. When its time is over, the rules that start with \"<timer> ends\" run.",
        Parameters = new()
        {
            TimerActionParams.Timer,
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "For player (formula)",
                Description = "The player it runs for, e.g. game.Turn or me: \"me\" in the rules of its end. Empty: for nobody; a timer each player has: every player's own.",
            },
            new()
            {
                Id = (int)P.Seconds, Key = "seconds", Display = "Another time (seconds)",
                Description = "How long it runs this time: a number or a formula, 0.2 or more. Empty: the timer's own time.",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var timer = TimerActionParams.Of(action, context.Room, "Start Timer");
        var formulas = VariableActionParams.Formulas(context);
        var time = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Seconds);
        var owners = TimerActionParams.Owners(timer, TimerActionParams.PlayerOf(action, formulas, "Start Timer"), context.Room);
        // The step's own time is one for all (worked out once); the timer's is each player's
        double? once = string.IsNullOrWhiteSpace(time) || owners.Count == 0 ? null : context.Room.SecondsOf(timer, time, formulas);
        foreach (var (owner, player) in owners)
            context.Room.Timers.Start(timer, owner, player, once ?? context.Room.SecondsOf(timer, null,
                new ExpressionContext(context.Room, GameSnapshot.LiveOf(context.Room), player ?? formulas.Me).Drawing()));
    }
}

/// <summary>v0.60: pauses a running timer, lets it go on, gives it more time, or takes it away.</summary>
public class ChangeTimerAction : IActionHandler
{
    public const string Pause = "pause", Continue = "continue", Add = "add", Stop = "stop";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ChangeTimer, Key = "changeTimer", Display = "Change Timer",
        Feature = BuilderFeatures.Timers,
        Sentence = "{timerChange} {timer}[ of {player}][: {seconds} second(s)]",
        Required = new() { new[] { (int)P.Timer }, new[] { (int)P.TimerChange } },
        NeedsWith = new() { new((int)P.TimerChange, (int)P.Seconds) { With = new() { Add }, Without = "it can't run" } },
        Description = "Pauses a timer, lets it go on, gives it more time (or less), or stops it: then it goes away and its end triggers nothing. " +
                      "A chess clock: a timer each player has; pause mine, continue the other's.",
        Parameters = new()
        {
            TimerActionParams.Timer,
            new()
            {
                Id = (int)P.TimerChange, Key = "timerChange", Code = "change", Display = "What", Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new(Pause, "Pause", "It stands still and stays to be seen."),
                    new(Continue, "Continue", "A paused one goes on.") { Key = "go_on" }, // (continue is Python's own word)
                    new(Add, "Add time to", "The seconds below; a number below 0 takes time away.") { Key = "add" },
                    new(Stop, "Stop", "It goes away. Its end triggers nothing."),
                },
            },
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "Of player (formula)",
                Description = "Only for a timer each player has: whose, e.g. me or game.Turn. Empty: every player's.",
            },
            new()
            {
                Id = (int)P.Seconds, Key = "seconds", Display = "Seconds", DependsOn = (int)P.TimerChange,
                Description = "Add time: how many, a number or a formula.",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var timer = TimerActionParams.Of(action, room, "Change Timer");
        var formulas = VariableActionParams.Formulas(context);
        var what = RetrievalUtils.GetStringParameterValue(action.Parameters, P.TimerChange)?.Trim().ToLowerInvariant();
        double? more = null; // (worked out once, for every player's)
        foreach (var (owner, _) in TimerActionParams.Owners(timer, TimerActionParams.PlayerOf(action, formulas, "Change Timer"), room))
        {
            switch (what)
            {
                case Pause: room.Timers.Pause(timer.Id, owner); break;
                case Continue: room.Timers.Continue(timer.Id, owner); break;
                case Stop: room.Timers.Stop(timer.Id, owner); break;
                case Add:
                    var seconds = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Seconds);
                    if (string.IsNullOrWhiteSpace(seconds)) throw new ArgumentException("Change Timer: how many seconds to add isn't said.");
                    room.Timers.Add(timer.Id, owner, more ??= Expression.Evaluate(seconds, formulas).AsNumber());
                    break;
                default: throw new ArgumentException("Change Timer: what to do with it isn't chosen.");
            }
        }
    }
}

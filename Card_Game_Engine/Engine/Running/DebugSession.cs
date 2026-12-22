using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

public enum DebugModeEnum
{
    /// <summary>Rules run straight through (the debugger only watches).</summary>
    Off = 0,

    /// <summary>Stop when an event starts and after every action.</summary>
    Step = 1,

    /// <summary>Run until a breakpoint: a rule about to run an action, or a watched variable changing.</summary>
    Breakpoints = 2,
}

/// <summary>
/// The host's debugger for one room: how it stops, where, and the saved states to step back to. Rules stopped by it
/// stay waiting on the room (<see cref="RuleService.Current"/>) until the host steps or continues; meanwhile nobody
/// can move cards or press buttons, and bots wait.
/// </summary>
public sealed class DebugSession
{
    /// <summary>States saved before each action and each event, newest last, for Step back.</summary>
    public const int HistoryLimit = 300;

    public DebugModeEnum Mode { get; set; } = DebugModeEnum.Step;

    /// <summary>Rule paths ("15", "15.9") that stop the game before one of their actions runs.</summary>
    public HashSet<string> RuleBreakpoints { get; set; } = new();

    /// <summary>Variable ids that stop the game right after an action changes them (any owner).</summary>
    public HashSet<int> WatchedVariables { get; set; } = new();

    /// <summary>Why the game is stopped now (shown in the panel).</summary>
    public string? PauseReason { get; set; }

    private readonly LinkedList<GameState> _history = new();

    public int HistoryCount => _history.Count;

    public void Save(Room room)
    {
        _history.AddLast(GameState.Capture(room));
        while (_history.Count > HistoryLimit) _history.RemoveFirst();
    }

    /// <summary>Takes the last saved state back (null: nothing to step back to).</summary>
    public GameState? TakeLast()
    {
        if (_history.Count == 0) return null;
        var last = _history.Last!.Value;
        _history.RemoveLast();
        return last;
    }

    public void ClearHistory() => _history.Clear();

    /// <summary>Whether to stop before this action (never twice in a row at the same one: see RuleService).</summary>
    internal bool StopsBefore(Room room, RunState run, QueuedAction next)
    {
        if (Mode == DebugModeEnum.Step && !run.RunToEnd)
        {
            PauseReason = "Step";
            return true;
        }

        if (next.Rule != null && room.RulePath(next.Rule) is { } path && Matches(path))
        {
            PauseReason = $"Breakpoint on {Sentences.RuleName(room, next.Rule)}";
            return true;
        }

        return false;
    }

    /// <summary>A breakpoint on a rule also stops inside its inner rules ("15" stops on 15.9).</summary>
    private bool Matches(string path) =>
        RuleBreakpoints.Any(b => path == b || path.StartsWith(b + ".", StringComparison.Ordinal));

    /// <summary>Whether a watched variable changed between two states (then the game stops after the action).</summary>
    internal bool WatchHit(Room room, GameSnapshot before)
    {
        foreach (var id in WatchedVariables)
        {
            var def = room.GetVariable(id);
            if (def == null) continue;
            foreach (var owner in Variables.VariableStore.OwnersOf(def, room.Players, room.Teams))
            {
                if (before.Variables.Get(id, owner) != room.VariableValues.Get(id, owner))
                {
                    PauseReason = $"{def.Name} changed";
                    return true;
                }
            }
        }

        return false;
    }
}

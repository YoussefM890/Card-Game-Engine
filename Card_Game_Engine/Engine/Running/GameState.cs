using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// A copy of everything playing changes: the board with its cards, variable values, started/ended, what was said, and the
/// rules still waiting to run. Putting it back (<see cref="Restore"/>) returns the game exactly there, with everything a
/// move set off undone. Used by Undo, the debugger's Step back, and saved for nothing else (players, rules and
/// buttons don't change while playing).
/// </summary>
public sealed class GameState
{
    private GameState(List<GridItem> grid, VariableStore variables, bool started, bool ended, string? endTitle,
        string? endText, WhoWon won, RunState? run, int logStep)
    {
        _grid = grid;
        _variables = variables;
        _started = started;
        _ended = ended;
        _endTitle = endTitle;
        _endText = endText;
        _won = won;
        _run = run;
        _logStep = logStep;
    }

    private readonly List<GridItem> _grid;
    private readonly VariableStore _variables;
    private readonly bool _started;
    private readonly bool _ended;
    private readonly string? _endTitle;
    private readonly string? _endText;
    private readonly WhoWon _won;
    private string? _ending;
    private readonly RunState? _run;
    private readonly int _logStep;

    /// <summary>v0.58: what each seat knew of the cards then (null: not kept).</summary>
    private Card_Game_Engine.Engine.Bots.SeatMemory? _memory;

    /// <summary>v0.60: the timers that were started, with what was left of each.</summary>
    private List<Card_Game_Engine.Engine.Timers.RunningTimer> _timers = new();

    /// <summary>v0.61: how often chance had been asked: what came after it comes again (<see cref="Chance"/>).</summary>
    private long _chance;

    /// <summary>v0.61: what the game had said, with the banner at the top of each player's table.</summary>
    private Said _said = Said.Nothing;

    /// <summary>v0.58: what each seat knew of the cards when this was saved, to read only.</summary>
    public Card_Game_Engine.Engine.Bots.SeatMemory? Memory => _memory;

    /// <summary>Whether rules were still running (paused in the debugger) when this was saved.</summary>
    public bool MidRun => _run != null;

    public static GameState Capture(Room room) => new(
        room.CardContainerService.DeepCopy(),
        room.VariableValues.DeepCopy(),
        room.Started,
        room.Ended,
        room.EndTitle,
        room.EndText,
        room.Won,
        room.RuleService.Current?.Copy(),
        room.Log.Step) { _memory = room.Memory?.Copy(), _ending = room.Ending, _timers = room.Timers.Saved(), _chance = room.Chance.Asked, _said = room.Said };

    /// <summary>The values as they were, to read only.</summary>
    public VariableStore Values => _variables;

    /// <summary>Puts the game back as it was. The saved copy stays untouched (it can be restored again).</summary>
    /// <param name="timers">False: the timers stay as they are now (v0.59, going back from a question gives no time back).</param>
    public void Restore(Room room, bool timers = true)
    {
        room.UpdateGrid(_grid.Select(cell => cell.DeepCopy()).ToList());
        room.VariableValues = _variables.DeepCopy();
        room.Started = _started;
        room.RestoreEnd(_ended, _endTitle, _endText, _won, _ending);
        room.RuleService.Current = _run?.Copy();
        if (timers) room.Timers.PutBack(_timers);
        room.Chance.PutBack(_chance);
        room.TakeBackMessages(_said);
        room.Log.RestoreStep(_logStep);
        if (!room.IsPretend) room.Memory = _memory?.Copy();
        // The board jumps there: nothing to animate (but first it plays what it was sent: AnimationBusyUntil stays).
        room.PendingMotions.Clear();
        room.Table.Forget();
    }
}

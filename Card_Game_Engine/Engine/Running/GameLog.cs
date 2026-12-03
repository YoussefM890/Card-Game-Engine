using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Running;

public enum LogKindEnum
{
    /// <summary>Something that starts rules: Game Start, a button, a hand move, an undo.</summary>
    Event = 0,

    /// <summary>An action a rule (or a hand move) ran.</summary>
    Action = 1,

    /// <summary>A rule or formula that didn't work and was skipped.</summary>
    Problem = 2,

    /// <summary>A rule that probably didn't do what its maker meant (see <see cref="TrapDetector"/>).</summary>
    Trap = 3,

    /// <summary>The debugger stopped here.</summary>
    Pause = 4,
}

/// <summary>
/// One line of the game log. Actions keep the action and its rule and are written out only when read, so a log
/// costs almost nothing while games run (Simulate runs thousands).
/// </summary>
public sealed class LogEntry
{
    internal LogEntry(int step, LogKindEnum kind, string? text, Action? action = null, Rule? rule = null)
    {
        Step = step;
        Kind = kind;
        _text = text;
        Action = action;
        Rule = rule;
    }

    private readonly string? _text;

    /// <summary>The action number in the game (actions run so far), so entries can be matched to the board.</summary>
    public int Step { get; }

    public LogKindEnum Kind { get; }
    public Action? Action { get; }
    public Rule? Rule { get; }

    public string Text(Room room) => _text ?? (Action == null ? "" : Sentences.Describe(Action, room));
}

/// <summary>
/// What happened in a game, newest last: events, every action run (and by which rule), problems, traps. Keeps the
/// last <see cref="Capacity"/> entries.
/// </summary>
public sealed class GameLog
{
    public GameLog(int capacity = 2000)
    {
        Capacity = capacity;
    }

    public int Capacity { get; }

    private readonly LinkedList<LogEntry> _entries = new();

    /// <summary>Actions run since the game was set up (every action counts, rule-made or by hand).</summary>
    public int Step { get; private set; }

    public IReadOnlyCollection<LogEntry> Entries => _entries;

    public IEnumerable<LogEntry> Last(int count) => _entries.Skip(Math.Max(0, _entries.Count - count));

    public void Clear()
    {
        _entries.Clear();
        Step = 0;
    }

    public void Event(string text) => Add(new LogEntry(Step, LogKindEnum.Event, text));
    public void Problem(string text) => Add(new LogEntry(Step, LogKindEnum.Problem, text));
    public void Trap(string text) => Add(new LogEntry(Step, LogKindEnum.Trap, text));
    public void Pause(string text) => Add(new LogEntry(Step, LogKindEnum.Pause, text));

    public void ActionRun(Action action, Rule? rule)
    {
        Step++;
        Add(new LogEntry(Step, LogKindEnum.Action, null, action, rule));
    }

    /// <summary>Puts the step counter back (step back / undo), so new entries continue from there.</summary>
    internal void RestoreStep(int step) => Step = step;

    private void Add(LogEntry entry)
    {
        _entries.AddLast(entry);
        while (_entries.Count > Capacity) _entries.RemoveFirst();
    }
}

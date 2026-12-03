using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// An action waiting to run: the "finish first" group it belongs to (null: checked on its own), the rule that listed
/// it, and the rules whose actions end with it (their inner rules are checked again then, see
/// <see cref="TrapDetector"/>).
/// </summary>
public sealed record QueuedAction(Action Action, object? Group, Rule? Rule = null, IReadOnlyList<RuleBatch>? Ends = null);

/// <summary>
/// A rule that fired with inner rules: how each inner rule was decided when it fired (before any of its actions
/// ran), and the variable values then. Never changed after it is made, so copies of a run share it.
/// </summary>
public sealed record RuleBatch(Rule Rule, IReadOnlyList<(Rule Inner, bool Ran)> Decisions,
    Card_Game_Engine.Engine.Variables.VariableStore VariablesThen);

/// <summary>
/// One event being run (Game Start, a button, a hand move): the actions still waiting, in order. Lives on the room
/// while it runs, so the debugger can stop between two actions and carry on later, and a saved
/// <see cref="GameState"/> can bring it back.
/// </summary>
public sealed class RunState
{
    public RunState(string? userId, string eventText)
    {
        UserId = userId;
        EventText = eventText;
    }

    /// <summary>Who caused the event (null: the rules / the host's Start).</summary>
    public string? UserId { get; }

    public string EventText { get; }

    public List<QueuedAction> Queue { get; private init; } = new();

    /// <summary>
    /// Actions fired automatically by state checks are not queued twice while one is waiting (protection against
    /// trigger loops). Actions listed by a rule or button all run, even identical ones.
    /// </summary>
    public HashSet<Action> Waiting { get; private init; } = new();

    /// <summary>The "finish first" rule being run and the state before its first action (compared after its last).</summary>
    public object? Group { get; set; }

    public GameSnapshot? GroupBefore { get; set; }

    /// <summary>Actions run for this event so far (stopped at RuleService.MaxChainedActions).</summary>
    public int Executed { get; set; }

    /// <summary>Rules that fired during this event (for the Game Start check in <see cref="TrapDetector"/>).</summary>
    public HashSet<Rule> Fired { get; private init; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Game Start only: the state just before its rules ran.</summary>
    public GameSnapshot? StartBefore { get; init; }

    /// <summary>The debugger was told to run the rest of this event without stepping (breakpoints still stop it).</summary>
    public bool RunToEnd { get; set; }

    public RunState Copy() => new(UserId, EventText)
    {
        Queue = new List<QueuedAction>(Queue),
        Waiting = new HashSet<Action>(Waiting),
        Group = Group,
        GroupBefore = GroupBefore,
        Executed = Executed,
        Fired = new HashSet<Rule>(Fired, ReferenceEqualityComparer.Instance),
        StartBefore = StartBefore,
        RunToEnd = RunToEnd,
    };
}

/// <summary>What Simulate (or any other watcher) wants to know while rules run. All optional.</summary>
public interface IGameObserver
{
    void RuleFired(Rule rule) { }
    void ActionRun(Action action, Rule? rule) { }
    void Problem(string text) { }
    void Trap(string text) { }
}

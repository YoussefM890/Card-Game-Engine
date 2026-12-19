using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// An action waiting to run: the "finish first" group it belongs to (null: checked on its own), the rule that listed
/// it, and the rules whose actions end with it (their inner rules are checked again then, see
/// <see cref="TrapDetector"/>). v0.51: what started its rule (<see cref="Happened"/>: the cards that moved, whose variable
/// changed), read by its formulas as moved and changed.
/// </summary>
public sealed record QueuedAction(Action Action, object? Group, Rule? Rule = null, IReadOnlyList<RuleBatch>? Ends = null,
    Happened? Happened = null);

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
    /// An action fired automatically by a state check is not queued again while it is still waiting (protection
    /// against trigger loops). It is the same action of the same rule that is meant (compared by reference): a rule
    /// that lists the same action twice ("draw a card" twice) runs it twice, also when a condition fires the rule.
    /// </summary>
    /// <remarks>v0.51: one rule may wait once for each occasion (each player whose Score changed): the key tells them apart.</remarks>
    public HashSet<(Action Action, string Occasion)> Waiting { get; private init; } = new(WaitingComparer.Instance);

    public static (Action, string) WaitKey(QueuedAction queued) => (queued.Action, queued.Happened?.Key ?? "");

    /// <summary>The "finish first" rule being run and the state before its first action (compared after its last).</summary>
    public object? Group { get; set; }

    public GameSnapshot? GroupBefore { get; set; }

    /// <summary>Actions run for this event so far (stopped at RuleService.MaxChainedActions).</summary>
    public int Executed { get; set; }

    /// <summary>Rules that fired during this event (for the Game Start check in <see cref="TrapDetector"/>).</summary>
    public HashSet<Rule> Fired { get; private init; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Game Start only: the state just before its rules ran.</summary>
    public GameSnapshot? StartBefore { get; init; }

    /// <summary>
    /// A player action started this event (v0.38): what the player picked. For as long as the event runs, the
    /// variables its picks fill read as these picks. Never changed after the action is done, so copies share it.
    /// </summary>
    public Card_Game_Engine.Engine.Picks.PickSet? Picks { get; init; }

    /// <summary>The debugger was told to run the rest of this event without stepping (breakpoints still stop it).</summary>
    public bool RunToEnd { get; set; }

    /// <summary>An Ask action stopped the rules here (v0.41): they carry on once every asked player answered.</summary>
    public Question? Question { get; set; }

    public RunState Copy() => new(UserId, EventText)
    {
        Queue = new List<QueuedAction>(Queue),
        Waiting = new HashSet<(Action, string)>(Waiting, WaitingComparer.Instance),
        Group = Group,
        GroupBefore = GroupBefore,
        Executed = Executed,
        Fired = new HashSet<Rule>(Fired, ReferenceEqualityComparer.Instance),
        StartBefore = StartBefore,
        Picks = Picks,
        RunToEnd = RunToEnd,
        Question = Question?.Copy(),
    };
}

/// <summary>
/// A question the rules wait on (v0.41, the Ask action): which variable, the question players read, the players
/// who still have to answer and the value shown picked for each of them.
/// </summary>
public sealed class Question
{
    public required int VariableId { get; init; }
    public required string Text { get; init; }

    /// <summary>Every player answers their own value (a per-player variable); else one player answers the game's.</summary>
    public bool EachOwn { get; init; }

    /// <summary>The players still to answer, in seat order.</summary>
    public List<int> Waiting { get; init; } = new();

    /// <summary>The value shown picked for each asked player (stored form).</summary>
    public Dictionary<int, string> Defaults { get; init; } = new();

    public Question Copy() => new()
    {
        VariableId = VariableId, Text = Text, EachOwn = EachOwn, Waiting = new List<int>(Waiting),
        Defaults = new Dictionary<int, string>(Defaults),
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

/// <summary>An action compared by reference (the same step of the same rule), with the occasion it waits for.</summary>
internal sealed class WaitingComparer : IEqualityComparer<(Action Action, string Occasion)>
{
    public static readonly WaitingComparer Instance = new();

    public bool Equals((Action Action, string Occasion) x, (Action Action, string Occasion) y) =>
        ReferenceEquals(x.Action, y.Action) && x.Occasion == y.Occasion;

    public int GetHashCode((Action Action, string Occasion) key) =>
        HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(key.Action), key.Occasion);
}

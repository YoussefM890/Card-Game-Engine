using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// An item of a rule's list waiting to run: the "finish first" group it belongs to (null: checked on its own) and the
/// rule that listed it. v0.51: what started its rule (<see cref="Happened"/>: the cards that moved, whose variable
/// changed), read by its formulas as moved and changed.
/// v0.52: the item may be an inner rule or a "for each row" block (<see cref="Action.IsStep"/> false): it is decided
/// only when it reaches the front of the queue (<see cref="Card_Game_Engine.Services.RuleService"/>), on the game as it
/// is then, with <see cref="Context"/> (the event its rule fired on) and <see cref="In"/> (the list it is in);
/// <see cref="AboveRan"/>: an inner rule just above it in that list, which it is "otherwise" to, ran.
/// v0.56: <see cref="Firing"/>: one run of that list; <see cref="Together"/>: the items of one "at the same time" block (null: it
/// plays on its own), whose steps play as one on the board. The rules still run one after the other. <see cref="Secret"/>: in a try
/// (SecretWatch), that it waits here, or what waits before it, hangs on something its player can't see.
/// </summary>
public sealed record QueuedAction(Action Action, object? Group, Rule? Rule = null, Happened? Happened = null,
    Card_Game_Engine.Engine.TriggerContext? Context = null, List<Action>? In = null, bool AboveRan = false,
    object? Firing = null, object? Together = null, bool Secret = false);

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

    /// <summary>Who caused the event, by their seat (SeatUser; null: the rules / the host's Start).</summary>
    public string? UserId { get; }

    public string EventText { get; }

    /// <summary>v0.60: a player pressed a button for it (or finished a player action): what follows is what they called for.</summary>
    public bool Pressed { get; init; }

    /// <summary>
    /// v0.60: rules that only show or play something, run while others wait for an answer (a timer's moment): nothing changes, so
    /// nothing is set off, and the debugger doesn't stop in them.
    /// </summary>
    public bool OnlyTells { get; init; }

    /// <summary>v0.60: a timer started it (its end, or a moment before it), not somebody who plays.</summary>
    public bool ByTimer { get; init; }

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

    /// <summary>v0.56: the "at the same time" block the last action was in (null: none).</summary>
    public object? Together { get; set; }

    /// <summary>The last such block opened: the copies of one block, one per row, are one.</summary>
    public (object? Firing, string? Family, object Items)? LastTogether { get; set; }

    /// <summary>Actions run for this event so far (stopped at RuleService.MaxChainedActions).</summary>
    public int Executed { get; set; }

    /// <summary>v0.52: the rules of the last actions run (at most 300), to name a loop when the chain is stopped.</summary>
    public List<Rule> Recent { get; } = new();

    /// <summary>Rules that fired during this event (for the Game Start check in <see cref="TrapDetector"/>).</summary>
    public HashSet<Rule> Fired { get; private init; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Game Start only: the state just before its rules ran.</summary>
    public GameSnapshot? StartBefore { get; init; }

    /// <summary>
    /// A player action started this event (v0.38): what the player picked. For as long as the event runs, the
    /// variables its picks fill read as these picks. Never changed after the action is done, so copies share it (a bot's
    /// guess about the hidden cards puts another set there).
    /// </summary>
    public Card_Game_Engine.Engine.Picks.PickSet? Picks { get; set; }

    /// <summary>The debugger was told to run the rest of this event without stepping (breakpoints still stop it).</summary>
    public bool RunToEnd { get; set; }

    /// <summary>An Ask action stopped the rules here (v0.41): they carry on once every asked player answered.</summary>
    public Question? Question { get; set; }

    /// <summary>v0.59: how a question's Back leads back from here (null: it can't, or not any more).</summary>
    public WayBack? WayBack { get; set; }

    public RunState Copy() => new(UserId, EventText)
    {
        Queue = new List<QueuedAction>(Queue),
        Waiting = new HashSet<(Action, string)>(Waiting, WaitingComparer.Instance),
        Group = Group,
        GroupBefore = GroupBefore,
        Together = Together,
        LastTogether = LastTogether,
        Executed = Executed,
        Fired = new HashSet<Rule>(Fired, ReferenceEqualityComparer.Instance),
        StartBefore = StartBefore,
        Pressed = Pressed,
        OnlyTells = OnlyTells,
        ByTimer = ByTimer,
        Picks = Picks,
        RunToEnd = RunToEnd,
        Question = Question?.Copy(),
        WayBack = WayBack,
    };
}

/// <summary>
/// A question the rules wait on (v0.41, the Ask action): which variable, the question players read, the players
/// who still have to answer and the value shown picked for each of them.
/// </summary>
public sealed class Question
{
    /// <summary>v0.60: its number in the room, sent back with an answer: a late one never answers the next question.</summary>
    public int Number { get; set; }

    /// <summary>v0.60: the timer that limits it (null: the game waits as long as it takes).</summary>
    public int? TimerId { get; init; }

    /// <summary>v0.60: what the question did to its timer, by the player whose it is (0: the game's).</summary>
    public Dictionary<int, LimitEnum> Limits { get; init; } = new();

    /// <summary>v0.60: a vote: everybody answers, and it keeps the answers itself.</summary>
    public Vote? Vote { get; init; }

    /// <summary>v0.59: it has a Back button (<see cref="Running.WayBack"/> says when).</summary>
    public bool Back { get; init; }

    /// <summary>The step that asks: its time limit doesn't start afresh for somebody who went back and comes again.</summary>
    public Action? Step { get; init; }

    /// <summary>What a player is asked for: the variable (null: the game has it no more), or in a vote what they may vote.</summary>
    public Card_Game_Engine.Engine.Variables.VariableDefinition? Def(Room room, int player) => Vote != null ? Vote.Asks(room, player) : room.GetVariable(VariableId);

    public required int VariableId { get; init; }
    public required string Text { get; init; }

    /// <summary>Every player answers their own value (a per-player variable); else one player answers the game's.</summary>
    public bool EachOwn { get; init; }

    /// <summary>The players still to answer, in seat order.</summary>
    public List<int> Waiting { get; init; } = new();

    /// <summary>The value shown picked for each asked player (stored form).</summary>
    public Dictionary<int, string> Defaults { get; init; } = new();

    /// <summary>v0.59: the cards to choose from, when a card is asked for (<see cref="Variables.CardChoice"/>); null: any other value.</summary>
    public List<Card_Game_Engine.Engine.Variables.OfferedCard>? Cards { get; set; }

    /// <summary>The players who see the cards' faces for this question, though they don't see them where they lie.</summary>
    public HashSet<int> FacesFor { get; init; } = new();

    /// <summary>Which cards they are tells nothing of what they are (no condition chose them).</summary>
    public bool CardsTold { get; init; } = true;

    public Question Copy() => new()
    {
        Cards = Cards == null ? null : new(Cards), FacesFor = new(FacesFor), CardsTold = CardsTold,
        VariableId = VariableId, Text = Text, EachOwn = EachOwn, Waiting = new List<int>(Waiting),
        Defaults = new Dictionary<int, string>(Defaults),
        Number = Number, Back = Back, Step = Step, TimerId = TimerId, Limits = new Dictionary<int, LimitEnum>(Limits), Vote = Vote?.Copy(),
    };
}

/// <summary>v0.60: a question found its timer not started, or paused.</summary>
public enum LimitEnum
{
    Started,
    Continued,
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

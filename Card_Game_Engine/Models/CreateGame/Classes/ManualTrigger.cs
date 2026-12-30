namespace Card_Game_Engine.Models.CreateGame.Classes;

/// <summary>How a button looks while it can't be used.</summary>
public enum ButtonWhenUnavailableEnum
{
    GreyOut = 0,
    Hide = 1,
}

/// <summary>When a bot (a test seat, or every seat in Simulate) presses a button it could press.</summary>
public enum ButtonBotsPressEnum
{
    /// <summary>Like anything else it could do.</summary>
    AnyTime = 0,

    /// <summary>Only when it has no card to move and no other button: a choice people have but rarely take.</summary>
    LastResort = 1,
}

/// <summary>How a player starts an action (v0.38).</summary>
public enum ActionStartEnum
{
    /// <summary>A button on the table: today's buttons.</summary>
    Button = 0,

    /// <summary>A click on a card its first pick accepts; or (v0.61) on a cell, when it picks a cell.</summary>
    Click = 1,

    /// <summary>A double click on a card its first pick accepts.</summary>
    DoubleClick = 2,
}

/// <summary>
/// One thing an action asks the player to pick before its rules run (v0.38): cards, or a cell. The pick fills a
/// variable of the game, and that name is how its conditions and the action's rules read it: [Rank:Played],
/// total([Rank], [Taken]), Move Cards from [Taken] to [Pile].
/// </summary>
public class CardPick
{
    /// <summary>
    /// The id of the variable this pick fills: a Cards variable (the player picks cards) or a Cell variable (the
    /// player picks a cell). While the player picks and while the action's rules run, that variable reads as this
    /// pick; afterwards it is as it was.
    /// </summary>
    public int? Variable { get; set; }

    /// <summary>The pick is a cell: its variable is a Cell variable. Worked out when the game is loaded.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsCell { get; set; }

    /// <summary>The cells the cards are picked from (or the cells that can be picked). Empty = any cell.</summary>
    public Card_Game_Engine.Engine.Tables.RefList From { get; set; } = new();

    /// <summary>
    /// Optional condition for each card (or cell): "here" is the one being clicked ([Rank:here], here = 8), and
    /// the picks made so far can be read by their variables ([Rank:Played], total([Rank], [Taken])). Empty = any
    /// card of those cells.
    /// </summary>
    public string? Which { get; set; }

    /// <summary>The fewest cards this pick needs before the next pick can start and the action can be ready.</summary>
    public int Min { get; set; } = 1;

    /// <summary>The most cards this pick takes; 0 = no limit (like Move Cards' Card Count 0).</summary>
    public int Max { get; set; } = 1;

    /// <summary>What the player reads while this pick is open; {formulas} in braces are worked out.</summary>
    public string? Prompt { get; set; }

    /// <summary>
    /// v0.56: what a player reads when they tap a card of those cells that this pick doesn't take ("Follow suit"); the
    /// card shakes either way. {formulas} in braces are worked out, "this" is that card.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }

    /// <summary>Whether the board shows which cards can be picked. Off = no hints (the player may try any).</summary>
    public bool Glow { get; set; } = true;

    /// <summary>The same pick as a new object (what a player is sent: its cells worked out for them).</summary>
    public CardPick Copy() => (CardPick)MemberwiseClone();

    public int Most => IsCell ? 1 : Max <= 0 ? int.MaxValue : Max;
    public int Least => IsCell ? 1 : Math.Max(Min, 0);
}

/// <summary>
/// v0.62: a key that does an action on a computer, as the player's own press or tap would (see Engine/Picks/KeyPress).
/// </summary>
public class ActionKey
{
    /// <summary>The key: Space, Enter, Up, Down, Left, Right, a letter or a digit (Engine/Picks/KeyNames).</summary>
    public string Key { get; set; } = "";

    /// <summary>
    /// For an action that starts with a click: the cells this key taps, the first one there that the action takes. Empty = wherever
    /// its pick is from. So one action can have four keys, an arrow each.
    /// </summary>
    public Card_Game_Engine.Engine.Tables.RefList Taps { get; set; } = new();
}

public class ManualTrigger
{
    public int Id { get; set; }
    public string Name { get; set; }

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }
    public string? Description { get; set; }
    /// <summary>The players who see it (v0.51: empty, not missing, when the file leaves it out: a missing list crashed the checks).</summary>
    public Card_Game_Engine.Engine.Tables.RefList VisibleTo { get; set; } = new();

    /// <summary>
    /// "For each row" (v0.45): the name of a table. When the game is loaded this part is written once for every
    /// row, with the row's values where it names a column ([Hand]). See Engine/Tables/TableOpening.
    /// </summary>
    public string? Each { get; set; }

    /// <summary>
    /// A formula that must be true for the button to work, e.g. [Current] = me or [Phase] = Bid.
    /// Empty = always available. Unavailable buttons are greyed out and refused by the server.
    /// </summary>
    public string? AvailableWhen { get; set; }

    /// <summary>
    /// Optional formula: the button is only shown while it's true (e.g. [Phase] = Bidding); while shown, AvailableWhen
    /// decides whether it works or is greyed out. Empty = always shown (then WhenUnavailable decides).
    /// </summary>
    public string? ShownWhen { get; set; }

    /// <summary>What players see while AvailableWhen is false: the button greyed out (default) or no button.</summary>
    public ButtonWhenUnavailableEnum WhenUnavailable { get; set; } = ButtonWhenUnavailableEnum.GreyOut;

    /// <summary>
    /// How bots treat the button: like any other option (default), or only when there is nothing else they can do
    /// (an optional "Draw a card" that a random player would press all game long).
    /// </summary>
    public ButtonBotsPressEnum BotsPress { get; set; } = ButtonBotsPressEnum.AnyTime;

    /// <summary>How the action starts: a button (default, today's buttons), a click or a double click on a card.</summary>
    public ActionStartEnum StartsWith { get; set; } = ActionStartEnum.Button;

    /// <summary>v0.62: the keys that do it on a computer. Empty = none.</summary>
    public List<ActionKey> Keys { get; set; } = new();

    /// <summary>
    /// v0.62: a player on a computer sees each key on the table, in the cell it taps. True: not, since the table says it already
    /// (arrow cards). A button always shows its key.
    /// </summary>
    public bool HideKeys { get; set; }

    /// <summary>
    /// What the player picks before the rules run, in order (v0.38). Empty = a plain button. Picking is a draft
    /// that only its player sees: nothing happens in the game until the action is done.
    /// </summary>
    public List<CardPick> Picks { get; set; } = new();

    /// <summary>
    /// Optional formula over the picks (total([Rank], [Taken]) = [Rank:Played]): the action can only be done while
    /// it is true, and it is done by itself as soon as it is. Empty = ready as soon as every pick has its minimum.
    /// </summary>
    public string? ReadyWhen { get; set; }

    /// <summary>
    /// False (default): the action is done by itself when its last pick is full, or when Ready when is filled in
    /// and holds; otherwise the player confirms once every pick has its minimum. True: the player always confirms,
    /// with a button named like the action.
    /// </summary>
    public bool AlwaysConfirm { get; set; }

    /// <summary>Whether it is drawn as a button on the table (a click or double-click action is not).</summary>
    public bool IsButton => StartsWith == ActionStartEnum.Button;

    /// <summary>Sent to players: whether the button works for them right now (null in the builder).</summary>
    public bool? Available { get; set; }

    /// <summary>
    /// Marks each pick as a cards pick or a cell pick from its variable's type. Called when a game is loaded and
    /// before it is checked, so the rest of the engine never looks the variable up again.
    /// </summary>
    public static void TypePicks(IEnumerable<ManualTrigger>? actions,
        IEnumerable<Card_Game_Engine.Engine.Variables.VariableDefinition>? variables)
    {
        var cells = (variables ?? Enumerable.Empty<Card_Game_Engine.Engine.Variables.VariableDefinition>())
            .Where(v => v.Type == Card_Game_Engine.Engine.Variables.VariableTypeEnum.Cell).Select(v => v.Id).ToHashSet();
        foreach (var pick in (actions ?? Enumerable.Empty<ManualTrigger>()).SelectMany(a => a.Picks ?? new()))
            pick.IsCell = pick.Variable is { } id && cells.Contains(id);
    }
}
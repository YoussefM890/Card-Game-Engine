namespace Card_Game_Engine.Engine;

/// <summary>
/// How the builder edits a parameter's value. The numbers match the frontend's ParameterValueTypeEnum.
/// </summary>
public enum ParameterTypeEnum
{
    Text = 0,
    Select = 1,
    Positions = 2,
    Filter = 3,
    Formula = 4,
    MultiSelect = 5,

    /// <summary>A value of the variable chosen in the parameter named by DependsOn (editor follows its type).</summary>
    VariableValue = 6,
}

/// <summary>Whether a trigger reacts to a named event (fired explicitly) or to a change in the game state.</summary>
public enum TriggerKindEnum
{
    /// <summary>Fired by name only, e.g. GameStart. Never matched by state checks.</summary>
    Event = 0,

    /// <summary>Checked after every action against the state before and after it.</summary>
    Condition = 1,
}

/// <summary>Names of runtime option lists the builder fills in itself (they depend on the game being built).</summary>
public static class OptionSources
{
    public const string Players = "players";

    /// <summary>The players plus "me" (the player who pressed the button / moved the card).</summary>
    public const string PlayersOrMe = "playersOrMe";
    public const string Teams = "teams";
    public const string Variables = "variables";

    /// <summary>v0.60: the game's timers.</summary>
    public const string Timers = "timers";
}

/// <summary>
/// v0.57: a text setting that is one of a list, and of which. The value is the name picked, or a formula giving one (see
/// Engine/Appearance/PickedValue); left out, the setting has its default (<see cref="ParameterDefinition.WhenLeftOut"/>).
/// </summary>
public static class ParameterPickers
{
    /// <summary>A color, #rrggbb.</summary>
    public const string Color = "color";

    /// <summary>One of the app's drawings (CardShowNames.Figures).</summary>
    public const string Icon = "icon";

    /// <summary>A sound: one of the game's own files or one of the app's (Engine/Appearance/SoundCatalog).</summary>
    public const string Sound = "sound";

    /// <summary>v0.59: an effect a step that changes a value can have (Engine/Effects/EffectCatalog), or one of the game's own.</summary>
    public const string Effect = "effect";

    /// <summary>The same with those that only show something (an arrow, a pulse).</summary>
    public const string Animation = "animation";

    /// <summary>How an effect ends: hits, blocked, stopped.</summary>
    public const string Ends = "ends";
}

/// <summary>Modules group engine features so a game can switch on only what it uses.</summary>
public static class Modules
{
    public const string Core = "core";
    public const string Teams = "teams";
    public const string Variables = "variables";
    public const string Permissions = "permissions";
}

/// <summary>One choice of a Select or MultiSelect parameter. Value keeps its JSON type (number or string).</summary>
public record OptionDefinition(object Value, string Display, string? Description = null)
{
    /// <summary>
    /// v0.54: the choice's name in code (visibility=hidden), where the rule (Display in snake_case, see
    /// Engine/Code/CodeNames) reads badly. Not part of the catalog the browser gets.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Key { get; init; }
}

/// <summary>
/// What a parameter's text is, for code that reads or rewrites every game (see Engine/Cells/CellMoves): a plain
/// value or formula, one or more board cells, or a message whose {...} parts are formulas. A Positions parameter
/// always holds cells; a Text one that does says so here.
/// </summary>
public enum ParameterHoldsEnum
{
    Value = 0,
    Cells = 1,
    Message = 2,
}

/// <summary>Describes one parameter of a trigger or action, for the builder, the AI catalog and validation.</summary>
public record ParameterDefinition
{
    /// <summary>What the text is (see <see cref="ParameterHoldsEnum"/>). Not part of the catalog the browser gets.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ParameterHoldsEnum Holds { get; init; }

    /// <summary>The text names board cells: a list of numbers, or a formula that gives a cell.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NamesCells => Type == ParameterTypeEnum.Positions || Holds == ParameterHoldsEnum.Cells;

    /// <summary>
    /// A cells setting written as text that takes several cells and cells that are worked out (v0.45: Card
    /// Moved's From and To). The checker reads it as it reads a rule action's cells.
    /// </summary>
    public bool TakesSeveral { get; init; }

    public required int Id { get; init; }
    public required string Key { get; init; }
    public required string Display { get; init; }
    public string? Description { get; init; }

    /// <summary>
    /// v0.54: the setting's name in code where the rule (Key in snake_case, see Engine/Code/CodeNames) reads badly
    /// (Move Cards' cardCount is count=). Not part of the catalog the browser gets.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Code { get; init; }

    /// <summary>
    /// v0.54: values that stand for a word, as code writes them (Move Cards' count 0 = all). The writer prints the
    /// word, the reader takes both. Not part of the catalog the browser gets.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Dictionary<string, string> CodeWords { get; init; } = new();

    /// <summary>
    /// A short line the builder shows under the box itself (Description is only a tooltip): for what a creator must
    /// know while filling it in, e.g. why this box has no formula switch and what to use instead.
    /// </summary>
    public string? Note { get; init; }

    public ParameterTypeEnum Type { get; init; } = ParameterTypeEnum.Text;

    /// <summary>v0.57: a text setting the builder gives a picker (see <see cref="ParameterPickers"/>).</summary>
    public string? Picker { get; init; }

    /// <summary>v0.57: what a picked setting is when nothing is picked, as the first line of its list says it ("No icon").</summary>
    public string? WhenLeftOut { get; init; }

    /// <summary>Fixed choices for Select / MultiSelect.</summary>
    public List<OptionDefinition> Options { get; init; } = new();

    /// <summary>Runtime choices filled by the builder instead of fixed Options (see <see cref="OptionSources"/>).</summary>
    public string? OptionSource { get; init; }

    /// <summary>Filter kind for Filter parameters (FilterEnum value).</summary>
    public int? FilterType { get; init; }

    /// <summary>Default used by the engine when the parameter is left out, shown to creators and the AI.</summary>
    public string? Default { get; init; }

    /// <summary>Ids of parameters of the same trigger/action that cannot be set together with this one.</summary>
    public List<int> CannotBeUsedWith { get; init; } = new();

    public bool CanBeDuplicated { get; init; }

    /// <summary>
    /// v0.56: how the step looks on the board (Move Cards' Leaves, Travels, Lands), never what it does: no rule and no bot
    /// reads it. The builder keeps a step's looks together under one small line ("Look &amp; sound: automatic") instead of
    /// among its settings. v0.57: a message's color, icon and sound too.
    /// </summary>
    public bool Look { get; init; }

    /// <summary>
    /// A setting that came later than others below it: in code it is always written with its name, so settings given
    /// in order ("ask(game.Bid, game.Turn)") mean what they always meant.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NamedOnly { get; init; }

    /// <summary>v0.59: a look that belongs to the step's effect (its color, its words): the builder shows it once there is one.</summary>
    public bool OfEffect { get; init; }

    /// <summary>v0.59: a cards-or-cells setting that takes players too (me, game.Current): where an effect comes from or goes to.</summary>
    public bool TakesPlayers { get; init; }

    /// <summary>v0.60: a value of the variable (Type VariableValue) that may be several: choices, or players, with commas between.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SeveralValues { get; init; }

    /// <summary>Id of another parameter of the same trigger/action this one depends on (e.g. its variable).</summary>
    public int? DependsOn { get; init; }

    /// <summary>Module this parameter needs (null = always offered), e.g. team targets need Teams.</summary>
    public string? Module { get; init; }

    /// <summary>
    /// For a variable picker (OptionSource Variables): the variable types and scopes it works with (null = any).
    /// The builder lists only those, so a rule can't pick a variable it would fail on.
    /// </summary>
    public List<Card_Game_Engine.Engine.Variables.VariableTypeEnum>? VariableTypes { get; init; }

    public List<Card_Game_Engine.Engine.Variables.VariableScopeEnum>? VariableScopes { get; init; }

    /// <summary>
    /// v0.53: a variable picker that also takes a formula giving a variable (a Variable column read on a row:
    /// lane.Damage), written as text in the same setting. The builder offers the formula switch there.
    /// </summary>
    public bool TakesFormula { get; init; }

    /// <summary>
    /// v0.53: an optional box that only applies to the variables of these scopes (For players: Player; For teams: Team;
    /// On Cards, Which Cards: Card). The builder offers it only when the step's picked variable is of one of them, and
    /// greys it out when the variable is changed to another kind. Null = applies whatever the variable is.
    /// </summary>
    public List<Card_Game_Engine.Engine.Variables.VariableScopeEnum>? AppliesToScopes { get; init; }

    /// <summary>v0.59: the same for the variable's type (Ask's Cards to choose from: Cards). Null = applies whatever its type is.</summary>
    public List<Card_Game_Engine.Engine.Variables.VariableTypeEnum>? AppliesToTypes { get; init; }

    /// <summary>
    /// v0.53: a box that takes one cell (Move Cards' From Position and To Position): the builder gives it the board
    /// button the many-cells boxes have, where a click on a cell picks it and closes the board.
    /// </summary>
    public bool OneCell => Holds == ParameterHoldsEnum.Cells && Type != ParameterTypeEnum.Positions;
}

/// <summary>Shared shape of trigger and action definitions.</summary>
public abstract record ElementDefinition
{
    public required int Id { get; init; }

    /// <summary>Stable machine name, e.g. "moveCard". Ids stay the format stored in game JSON.</summary>
    public required string Key { get; init; }

    /// <summary>
    /// v0.54: the step's or trigger's name in code where the rule (Key in snake_case, see Engine/Code/CodeNames)
    /// reads badly (moveCard is move_cards). Not part of the catalog the browser gets.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Code { get; init; }

    public required string Display { get; init; }
    public string? Description { get; init; }

    /// <summary>
    /// How the builder reads the element as a sentence, e.g. "Move {cardCount} from {fromPosition} to
    /// {toPositions}". {key} is a parameter's value; a [bracketed part] is left out when a parameter in it isn't
    /// set. Null: the builder shows the Display name and the values.
    /// </summary>
    public string? Sentence { get; init; }

    public string Module { get; init; } = Modules.Core;
    public List<ParameterDefinition> Parameters { get; init; } = new();

    /// <summary>
    /// What the element can't work without: each group lists parameter ids, and at least one of them must be set
    /// (e.g. Move Cards needs To Position or To Positions). The game checker reports a group that isn't.
    /// </summary>
    public List<int[]> Required { get; init; } = new();
}

public record TriggerDefinition : ElementDefinition
{
    public TriggerKindEnum Kind { get; init; } = TriggerKindEnum.Condition;

    /// <summary>
    /// v0.51: the words this trigger gives the rule it starts (Card Moved: moved), with one line each. The builder
    /// shows them under the trigger; the formula words and the checker read the same list.
    /// </summary>
    public List<Card_Game_Engine.Engine.Running.GivenWord> Gives { get; init; } = new();
}

public record ActionDefinition : ElementDefinition
{
    /// <summary>v0.60: it only shows or plays something for people: nothing in the game changes, so it may run while a question is open.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OnlyTells { get; init; }
}

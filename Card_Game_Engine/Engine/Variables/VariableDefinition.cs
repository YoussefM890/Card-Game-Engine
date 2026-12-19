using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>What kind of value a variable holds. New types are added here and in <see cref="VariableValues"/>.</summary>
public enum VariableTypeEnum
{
    /// <summary>A whole number (scores, rounds, counters, bids).</summary>
    Number = 0,

    /// <summary>Yes / no (flags like "trumps broken").</summary>
    Boolean = 1,

    /// <summary>One of an ordered list of named choices (phases). Order allows "next" and "past".</summary>
    Enum = 2,

    /// <summary>A reference to one player (current player, dealer).</summary>
    Player = 3,

    /// <summary>An ordered list of players (turn order).</summary>
    PlayerList = 4,

    /// <summary>
    /// Cards, in order, each remembering the cell it was taken from (v0.38): what a player picked for a player
    /// action, or cards a rule noted (the card that led the trick). The cards are named, not held: they stay
    /// where they lie on the board. In formulas it stands where a cell number goes: cards(game.Taken), game.Played.first.Rank.
    /// </summary>
    Cards = 5,

    /// <summary>One cell of the board (v0.38): a cell a player picked, or one a rule noted. Empty = no cell.</summary>
    Cell = 6,
}

/// <summary>What a variable is attached to: one value for the game, or one per player / per team / per card.</summary>
public enum VariableScopeEnum
{
    Game = 0,
    Player = 1,
    Team = 2,

    /// <summary>
    /// One fixed value per card (Blackjack points, Hearts penalty...), worked out once when the game is created
    /// from <see cref="VariableDefinition.InitialValue"/> and <see cref="VariableDefinition.Exceptions"/>.
    /// Not stored in the variable store and never changed by rules (see CardValueTable).
    /// </summary>
    Card = 3,
}

/// <summary>A card variable exception: cards for which <see cref="When"/> is true get <see cref="Value"/>.</summary>
public class CardValueException
{
    /// <summary>A formula about the card, e.g. <c>this.Rank = Queen and this.Suit = Spades</c>.</summary>
    public string When { get; set; } = "";

    /// <summary>The value (plain or a formula about the card).</summary>
    public string Value { get; set; } = "";
}

/// <summary>One choice of an Enum variable. The list order is the choices' order.</summary>
public class VariableOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    /// <summary>
    /// What the choice counts as in arithmetic and in &lt; and &gt; (Ace = 14 for "Ace high"). Empty = the old rule:
    /// its id as a number, and its place in the list for &lt; and &gt;. Two choices may share a number; they are
    /// still different choices (= is true only for the same one).
    /// </summary>
    public int? Number { get; set; }

    /// <summary>
    /// A game's own choice may work its number out (v0.45): "100 / players()". Written numbers, players() and
    /// teams() only; worked out once when the game is loaded and put in <see cref="Number"/>
    /// (<see cref="OptionNumbers"/>). Empty = the number as written.
    /// </summary>
    public string? Formula { get; set; }
}

/// <summary>
/// One of the card variables every game starts with (Rank, Suit, Color), as a game changed it. Everything left
/// out keeps the standard: the name, the options, how Color is worked out.
/// </summary>
public class CardColumn
{
    /// <summary>The game's own name for it ("Colour" for Suit). Formulas use this name; the standard one keeps
    /// working unless another variable took it.</summary>
    public string? Name { get; set; }

    /// <summary>v0.50: what players see instead of the name (optional), as a variable's <see cref="VariableDefinition.ShownAs"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ShownAs { get; set; }

    /// <summary>The game's list of choices, replacing the standard one. Standard choices keep their ids (Rank 1-14,
    /// Suit 1-5) so standard cards and pictures still fit; a game's own choices use ids from 101.</summary>
    public List<VariableOption>? Options { get; set; }

    /// <summary>The game doesn't use it: formulas can't read it and the builder hides it.</summary>
    public bool Off { get; set; }

    /// <summary>Players don't see its value when they point at a card.</summary>
    public bool Hidden { get; set; }

    /// <summary>Color only: the value of cards no exception matches (with <see cref="Exceptions"/>).</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? InitialValue { get; set; }

    /// <summary>Color only: the game's own way to work it out, like a creator's card variable.</summary>
    public List<CardValueException>? Exceptions { get; set; }
}

/// <summary>A game's changes to the default card variables (<c>cardColumns</c> in the game JSON).</summary>
public class CardColumnSettings
{
    public CardColumn? Rank { get; set; }
    public CardColumn? Suit { get; set; }
    public CardColumn? Color { get; set; }
}

/// <summary>
/// A game variable, defined by the creator. Values are changed only by rules and buttons.
/// The id is generated by the builder; rules refer to the variable by id, players see the name.
/// </summary>
public class VariableDefinition
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>
    /// v0.50: what players see instead of the name (optional): "Lead suit" for Lead_Suit. Empty: the name with each
    /// _ shown as a space (<see cref="Shown"/>). Left out of the file when empty.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ShownAs { get; set; }

    /// <summary>The name players see: <see cref="ShownAs"/>, else the name with _ as spaces.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Shown => ShownName(Name, ShownAs);

    /// <summary>A name as players see it: the shown name given, else the name with _ as spaces (Lead_Suit: Lead Suit).</summary>
    public static string ShownName(string? name, string? shownAs) =>
        !string.IsNullOrWhiteSpace(shownAs) ? shownAs.Trim() : (name ?? "").Replace('_', ' ').Trim();

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }
    public VariableTypeEnum Type { get; set; }
    public VariableScopeEnum Scope { get; set; }

    /// <summary>
    /// Starting value (same text format as rule values). Empty = the type's default. A number or yes/no written
    /// without quotes is read as its text (the Variables page's number box sends 1, not "1").
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? InitialValue { get; set; }

    /// <summary>Choices of an Enum variable, in order.</summary>
    public List<VariableOption> Options { get; set; } = new();

    public Visibility Visibility { get; set; } = new();

    /// <summary>
    /// v0.41: an option, chosen by the host in the lobby before the game starts (easy or hard, how many lives).
    /// Game variables of type Number, Yes/No, Choice or Player only (see <see cref="Asking"/>). Its starting value
    /// is the default; rules read it like any variable.
    /// </summary>
    public bool AskAtStart { get; set; }

    /// <summary>
    /// Number variables that players choose (an option, or the Ask action): the values allowed, shown as a list.
    /// Null: any whole number (inside <see cref="Min"/> and <see cref="Max"/> when they are set).
    /// </summary>
    public List<int>? Choices { get; set; }

    /// <summary>Number variables that players choose: the smallest value allowed (null: no limit).</summary>
    public int? Min { get; set; }

    /// <summary>Number variables that players choose: the largest value allowed (null: no limit).</summary>
    public int? Max { get; set; }

    /// <summary>Card variables only: the first exception that matches a card gives its value, else InitialValue.</summary>
    public List<CardValueException> Exceptions { get; set; } = new();
}

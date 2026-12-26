namespace Card_Game_Engine.Engine.Expressions;

/// <summary>What kind of thing a formula value is (v0.47).</summary>
public enum FormulaKind
{
    /// <summary>Not known before the game runs (a bare name, an old formula part): fits anywhere.</summary>
    Unknown,
    Number,
    YesNo,
    Text,

    /// <summary>One of the choices of a Choice variable or of a card's Rank, Suit or Color (<see cref="FormulaType.Of"/>).</summary>
    Choice,
    Player,
    Team,
    Cell,
    Card,

    /// <summary>A list of one type (<see cref="FormulaType.Item"/>), never mixed.</summary>
    List,

    /// <summary>A row of a table (v0.50; <see cref="FormulaType.Of"/>: the table's name, when known).</summary>
    Row,

    /// <summary>
    /// v0.53: a player's, side's or card's variable read from a Variable column, before .of(...) says whose
    /// (<see cref="FormulaType.Of"/>: player, side or card; <see cref="FormulaType.Item"/>: what its value is).
    /// </summary>
    Variable,

    /// <summary>v0.60: one of the game's timers (game.Turn_Clock): what is asked of it comes after its dot.</summary>
    Timer,
}

/// <summary>
/// The type of a formula value (v0.47): number, yes/no, text, choice of X, player, team, cell, card, or a list of
/// one of them. Written in a game file as text: "number", "card", "choice of Suit", "list of card".
/// </summary>
public sealed record FormulaType(FormulaKind Kind, string? Of = null, FormulaType? Item = null)
{
    public static readonly FormulaType Unknown = new(FormulaKind.Unknown);

    /// <summary>
    /// The answer of a function still being worked out (it calls itself, or calls one that calls it back): fits
    /// anywhere, and an if() takes its other branch's type (<see cref="FormulaSchema.AnswerOf"/>).
    /// </summary>
    public static readonly FormulaType Calling = new(FormulaKind.Unknown, "\u0001calling");
    public static readonly FormulaType Number = new(FormulaKind.Number);
    public static readonly FormulaType YesNo = new(FormulaKind.YesNo);
    public static readonly FormulaType Text = new(FormulaKind.Text);
    public static readonly FormulaType Player = new(FormulaKind.Player);
    public static readonly FormulaType Team = new(FormulaKind.Team);
    public static readonly FormulaType Cell = new(FormulaKind.Cell);
    public static readonly FormulaType Card = new(FormulaKind.Card);
    public static readonly FormulaType Timer = new(FormulaKind.Timer);

    public static FormulaType ChoiceOf(string? variable) => new(FormulaKind.Choice, string.IsNullOrWhiteSpace(variable) ? null : variable.Trim());
    public static FormulaType ListOf(FormulaType item) => new(FormulaKind.List, null, item);
    public static FormulaType RowOf(string? table) => new(FormulaKind.Row, string.IsNullOrWhiteSpace(table) ? null : table.Trim());

    /// <summary>
    /// v0.53: what a Variable column's cell gives: a game variable's value, or the variable itself for a player's, a
    /// side's or a card's (its value read with .of(...)).
    /// </summary>
    public static FormulaType VariableOf(Card_Game_Engine.Engine.Tables.VariableKind kind)
    {
        var value = kind.Type switch
        {
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Number => Number,
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Boolean => YesNo,
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Enum => ChoiceOf(null),
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Player => Player,
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.PlayerList => ListOf(Player),
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Cards => ListOf(Card),
            Card_Game_Engine.Engine.Variables.VariableTypeEnum.Cell => Cell,
            _ => Unknown,
        };
        return kind.Scope == Card_Game_Engine.Engine.Variables.VariableScopeEnum.Game ? value : new(FormulaKind.Variable, kind.Whose, value);
    }

    /// <summary>Every type as it is written, for messages.</summary>
    public const string Known = "number, yesNo, text, player, team, cell, card, choice of <variable>, list of <type>";

    /// <summary>A type as written in a game file (null: not a type).</summary>
    public static FormulaType? Parse(string? text)
    {
        var written = (text ?? "").Trim();
        var lower = written.ToLowerInvariant();
        if (lower.StartsWith("list of "))
        {
            var rest = written[8..].Trim();
            var item = Parse(rest) ?? (rest.EndsWith('s') ? Parse(rest[..^1]) : null);
            return item == null ? null : ListOf(item);
        }

        if (lower.StartsWith("choice of ")) return written.Length > 10 && written[10..].Trim().Length > 0 ? ChoiceOf(written[10..]) : null;
        return lower switch
        {
            "number" => Number,
            "yesno" or "yes/no" or "boolean" => YesNo,
            "text" => Text,
            "player" => Player,
            "team" => Team,
            "cell" => Cell,
            "card" => Card,
            "choice" => ChoiceOf(null),
            _ => null,
        };
    }

    /// <summary>The type as a game file writes it: "list of card".</summary>
    public string Written => Kind switch
    {
        FormulaKind.List => $"list of {(Item ?? Unknown).Written}",
        FormulaKind.Row => "row",
        FormulaKind.Variable => "variable",
        FormulaKind.Choice => Of == null ? "choice" : $"choice of {Of}",
        FormulaKind.YesNo => "yesNo",
        FormulaKind.Unknown => "anything",
        _ => Kind.ToString().ToLowerInvariant(),
    };

    /// <summary>The type in a sentence: "a number", "a list of cards".</summary>
    public string Words => Kind switch
    {
        FormulaKind.Number => "a number",
        FormulaKind.YesNo => "yes/no",
        FormulaKind.Text => "text",
        FormulaKind.Choice => Of == null ? "a choice" : $"a choice of {Of}",
        FormulaKind.Player => "a player",
        FormulaKind.Team => "a team",
        FormulaKind.Cell => "a cell",
        FormulaKind.Card => "a card",
        FormulaKind.Timer => "a timer",
        FormulaKind.List => $"a list of {(Item ?? Unknown).Plural}",
        FormulaKind.Row => Of == null ? "a row" : $"a row of {Of}",
        FormulaKind.Variable => $"a {Of}'s variable (holding {(Item ?? Unknown).Words})",
        _ => "a value",
    };

    private string Plural => Kind switch
    {
        FormulaKind.Number => "numbers",
        FormulaKind.YesNo => "yes/no values",
        FormulaKind.Text => "texts",
        FormulaKind.Choice => Of == null ? "choices" : $"choices of {Of}",
        FormulaKind.Player => "players",
        FormulaKind.Team => "teams",
        FormulaKind.Cell => "cells",
        FormulaKind.Card => "cards",
        FormulaKind.Timer => "timers",
        FormulaKind.List => $"lists of {(Item ?? Unknown).Plural}",
        FormulaKind.Row => Of == null ? "rows" : $"rows of {Of}",
        FormulaKind.Variable => $"{Of}s' variables",
        _ => "values",
    };

    /// <summary>
    /// Whether a value of another type may stand where this one is expected. What is not known fits anywhere; a
    /// choice and a cell count as numbers (as this.Rank + 1 always did); a name (text) may mean a choice, a player or
    /// a team; a card and a list only fit their own kind.
    /// </summary>
    public bool Takes(FormulaType given)
    {
        if (Kind == FormulaKind.Unknown || given.Kind == FormulaKind.Unknown) return true;
        if (given.Kind is FormulaKind.Card or FormulaKind.List or FormulaKind.Row or FormulaKind.Variable or FormulaKind.Timer ||
            Kind is FormulaKind.Card or FormulaKind.List or FormulaKind.Row or FormulaKind.Variable or FormulaKind.Timer)
            return Kind == given.Kind && (Kind != FormulaKind.List || (Item ?? Unknown).Takes(given.Item ?? Unknown)) &&
                   (Kind != FormulaKind.Row || Of == null || given.Of == null || string.Equals(Of, given.Of, StringComparison.OrdinalIgnoreCase));
        if (Kind == given.Kind)
            return Kind != FormulaKind.Choice || Of == null || given.Of == null || string.Equals(Of, given.Of, StringComparison.OrdinalIgnoreCase);
        return Kind switch
        {
            FormulaKind.Number => given.Kind is FormulaKind.Choice or FormulaKind.Cell or FormulaKind.YesNo,
            FormulaKind.YesNo => given.Kind is FormulaKind.Number,
            FormulaKind.Cell => given.Kind is FormulaKind.Number,
            FormulaKind.Text => true,
            FormulaKind.Choice => given.Kind is FormulaKind.Text or FormulaKind.Number,
            FormulaKind.Player or FormulaKind.Team => given.Kind is FormulaKind.Text,
            _ => false,
        };
    }
}

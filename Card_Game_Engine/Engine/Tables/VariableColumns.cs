using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>
/// v0.53: which kind of variable a Variable column holds, from its "of": whose ("game", "player", "side", "card")
/// and what it holds ("number", "yesNo", "choice", "player", "players", "cards", "cell"): "player number".
/// </summary>
public sealed record VariableKind(VariableScopeEnum Scope, VariableTypeEnum Type)
{
    /// <summary>How a kind is written, for messages.</summary>
    public const string Known = "whose (game, player, side or card) and what it holds (number, yesNo, choice, player, players, cards or cell), e.g. \"player number\"";

    /// <summary>A kind as written ("player number", "a player's number", "side yes/no"); null: not one.</summary>
    public static VariableKind? Parse(string? text)
    {
        var words = Regex.Replace((text ?? "").Trim().ToLowerInvariant(), @"^(a|an|the)\s+", "").Replace("'s", " ");
        var match = Regex.Match(words, @"^(game|player|side|team|card)\s+(.+)$");
        if (!match.Success) return null;
        VariableScopeEnum? scope = match.Groups[1].Value switch
        {
            "game" => VariableScopeEnum.Game,
            "player" => VariableScopeEnum.Player,
            "side" or "team" => VariableScopeEnum.Team,
            "card" => VariableScopeEnum.Card,
            _ => null,
        };
        VariableTypeEnum? type = Regex.Replace(match.Groups[2].Value.Trim(), @"\s+", " ") switch
        {
            "number" => VariableTypeEnum.Number,
            "yesno" or "yes/no" or "yes no" or "boolean" => VariableTypeEnum.Boolean,
            "choice" => VariableTypeEnum.Enum,
            "player" => VariableTypeEnum.Player,
            "players" or "player list" => VariableTypeEnum.PlayerList,
            "cards" => VariableTypeEnum.Cards,
            "cell" => VariableTypeEnum.Cell,
            _ => null,
        };
        return scope == null || type == null ? null : new VariableKind(scope.Value, type.Value);
    }

    /// <summary>The kind of a variable.</summary>
    public static VariableKind Of(VariableDefinition def) => new(def.Scope, def.Type);

    /// <summary>Whose word: game, player, side, card.</summary>
    public string Whose => Scope switch
    {
        VariableScopeEnum.Player => "player",
        VariableScopeEnum.Team => "side",
        VariableScopeEnum.Card => "card",
        _ => "game",
    };

    private string What => Type switch
    {
        VariableTypeEnum.Number => "number",
        VariableTypeEnum.Boolean => "yesNo",
        VariableTypeEnum.Enum => "choice",
        VariableTypeEnum.Player => "player",
        VariableTypeEnum.PlayerList => "players",
        VariableTypeEnum.Cards => "cards",
        _ => "cell",
    };

    /// <summary>As a game file writes it: "player number".</summary>
    public string Written => $"{Whose} {What}";

    /// <summary>In a sentence: "a player's number", "a number of the game".</summary>
    public string Words
    {
        get
        {
            var what = Type switch
            {
                VariableTypeEnum.Boolean => "yes/no",
                VariableTypeEnum.PlayerList => "list of players",
                _ => What,
            };
            return Scope == VariableScopeEnum.Game ? $"a {what} of the game" : $"a {Whose}'s {what}";
        }
    }

    /// <summary>Whether a variable is of this kind.</summary>
    public bool Fits(VariableDefinition def) => def.Scope == Scope && def.Type == Type;
}

/// <summary>
/// v0.53 (o-variables-as-things): a table column of type Variable, whose cells name variables (Lanes.Damage =
/// Damage_Left), and the Variable box of Set / Add To / Advance Variable that takes a formula giving one
/// (lane.Damage). A column's cell read in a formula is that variable's value (a game variable), or the variable
/// itself until .of(player) says whose (a player's, a side's or a card's).
/// </summary>
public static class VariableColumns
{
    /// <summary>The kind of variable a Variable column holds (null: not a Variable column, or its "of" is not a kind).</summary>
    public static VariableKind? KindOf(TableColumn column) =>
        column.Kind == ColumnTypeEnum.Variable ? VariableKind.Parse(column.Of) : null;

    /// <summary>A variable by its name (case and the spaces around it ignored).</summary>
    public static VariableDefinition? Named(string? name, IEnumerable<VariableDefinition>? variables)
    {
        var wanted = (name ?? "").Trim().Trim('"');
        return wanted.Length == 0 ? null
            : (variables ?? Array.Empty<VariableDefinition>()).FirstOrDefault(v => string.Equals(v.Name.Trim(), wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The variables a Variable column's cells name, in row order, each once.</summary>
    public static List<VariableDefinition> Held(GameTable table, TableColumn column, IEnumerable<VariableDefinition>? variables)
    {
        var list = (variables ?? Array.Empty<VariableDefinition>()).ToList();
        return Enumerable.Range(0, table.Rows.Count).Select(r => Named(table.CellText(r, column), list)).OfType<VariableDefinition>()
            .Distinct().ToList();
    }

    private static readonly Regex OneRow = new(@"^\s*tables\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*\.\s*at\s*\(\s*(\d+)\s*\)\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*$",
        RegexOptions.IgnoreCase);

    /// <summary>
    /// The variables a formula in a Variable box may give, told without playing: every variable a Variable column it
    /// reads can hold (tables.Lanes.at(1).Damage, what "for each row" makes of lane.Damage, is that row's one).
    /// Empty: it reads no Variable column (or can't be read).
    /// </summary>
    public static List<VariableDefinition> InFormula(string? formula, IEnumerable<GameTable>? tables, IEnumerable<VariableDefinition>? variables,
        IReadOnlyList<string>? knownNames = null)
    {
        var tableList = (tables ?? Array.Empty<GameTable>()).ToList();
        var list = (variables ?? Array.Empty<VariableDefinition>()).ToList();
        if (string.IsNullOrWhiteSpace(formula) || tableList.Count == 0) return new();
        if (OneRow.Match(formula) is { Success: true } one &&
            tableList.FirstOrDefault(t => string.Equals(t.Name.Trim(), one.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) is { } exact &&
            exact.Column(one.Groups[3].Value) is { Kind: ColumnTypeEnum.Variable } exactColumn)
        {
            var row = int.Parse(one.Groups[2].Value);
            return Named(exact.CellText(row, exactColumn), list) is { } found ? new() { found } : new();
        }

        List<NameAt> names;
        try
        {
            names = Expression.NamesIn(formula, knownNames);
        }
        catch (ExpressionException)
        {
            return new();
        }

        var result = new List<VariableDefinition>();
        foreach (var name in names.Where(n => n.Kind == NameKindEnum.Member))
        foreach (var table in tableList.Where(t => name.Column is null or "row" || string.Equals(t.Name.Trim(), name.Column.Trim(), StringComparison.OrdinalIgnoreCase)))
            if (table.Column(name.Name) is { Kind: ColumnTypeEnum.Variable } column)
                result.AddRange(Held(table, column, list));
        return result.Distinct().ToList();
    }

    /// <summary>A step's variable: the one picked (its id), or every one a formula may give.</summary>
    public static List<VariableDefinition> OfStep(string? value, IEnumerable<GameTable>? tables, IEnumerable<VariableDefinition>? variables,
        IReadOnlyList<string>? knownNames = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return new();
        var list = (variables ?? Array.Empty<VariableDefinition>()).ToList();
        if (int.TryParse(value.Trim(), out var id))
            return list.FirstOrDefault(v => v.Id == id) is { } picked ? new() { picked } : new();
        return InFormula(value, tables, list, knownNames);
    }

    /// <summary>Whether a Variable box holds a formula (text that is not a variable's id).</summary>
    public static bool IsFormula(string? value) => !string.IsNullOrWhiteSpace(value) && !int.TryParse(value.Trim(), out _);

    /// <summary>
    /// The variable a Variable box's formula gives while playing (lane.Damage: that row's Damage_Left), or an error in
    /// plain words.
    /// </summary>
    public static VariableDefinition Given(string formula, ExpressionContext context, string actionName)
    {
        ExprValue value;
        try
        {
            value = Expression.Evaluate(formula, context);
        }
        catch (ExpressionException e)
        {
            throw new ArgumentException($"{actionName}: Variable \"{formula}\": {e.Message}");
        }

        if (value.Thing is { } def) return def;
        if (value.Kind == ValueKind.List && value.Items!.Any(i => i.Thing != null))
            throw new ArgumentException($"{actionName}: Variable \"{formula}\" gives several variables (one per row): say which row, e.g. row.{Last(formula)} or lane.{Last(formula)}.");
        throw new ArgumentException($"{actionName}: Variable \"{formula}\" gives {value.Described()}, not a variable. A formula there reads a " +
                                    "Variable column of a table, e.g. lane.Damage.");
    }

    /// <summary>
    /// A variable read from a column: a game variable's value (still knowing which variable it is, for the Variable
    /// box), else the variable itself, whose value .of(...) reads.
    /// </summary>
    public static ExprValue Read(VariableDefinition def, ExpressionContext context)
    {
        if (def.Scope != VariableScopeEnum.Game) return ExprValue.OfThing(def);
        try
        {
            return Expression.ValueOfVariable(def, null, context).AsThing(def);
        }
        catch (NothingYetException)
        {
            // (a Cell variable with no cell yet: no cell, as game.Pile would be where a list is read)
            return ExprValue.Nothing(Expression.TypeOfVariable(def)).AsThing(def);
        }
    }

    /// <summary>The words after the last dot of a formula (lane.Damage: Damage), for messages.</summary>
    private static string Last(string formula) =>
        Regex.Match(formula, @"([\p{L}_][\p{L}\p{N}_]*)\s*$") is { Success: true } m ? m.Groups[1].Value : "Damage";

    /// <summary>What to write where a player's, side's or card's variable is read from a column without saying whose.</summary>
    public static string SayWhose(string column, VariableScopeEnum scope)
    {
        var (whose, example) = scope switch
        {
            VariableScopeEnum.Team => ("side", "me"),
            VariableScopeEnum.Card => ("card", "this"),
            _ => ("player", "me"),
        };
        return $"{column.Trim()} holds a {whose}'s variable: say whose value to read, e.g. .{column.Trim()}.of({example}).";
    }

    /// <summary>The same while playing, where the variable is known and the column is not.</summary>
    public static string SayWhose(VariableDefinition def)
    {
        var kind = VariableKind.Of(def);
        var example = def.Scope == VariableScopeEnum.Card ? "this" : "me";
        return $"{def.Name.Trim()}, read from a Variable column, is {kind.Words} variable: " +
               $"say whose value to read with .of(...) after the column, e.g. lane.Damage.of({example}).";
    }

    /// <summary>
    /// A Variable box's formula as a sentence says it: lane.Damage is "the Damage of lane", tables.Lanes.at(0).Damage
    /// "the Damage of Lanes row 1"; anything else as written.
    /// </summary>
    public static string Spoken(string formula)
    {
        var m = Regex.Match(formula.Trim(), @"^(?<on>.+?)\s*\.\s*(?<name>[\p{L}_][\p{L}\p{N}_]*)$");
        if (!m.Success) return formula.Trim();
        var on = m.Groups["on"].Value.Trim();
        if (OnRow.Match(on) is { Success: true } row)
            on = $"{row.Groups[1].Value} row {int.Parse(row.Groups[2].Value) + 1}";
        return $"the {m.Groups["name"].Value} of {on}";
    }

    private static readonly Regex OnRow = new(@"^tables\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*\.\s*at\s*\(\s*(\d+)\s*\)$", RegexOptions.IgnoreCase);
}

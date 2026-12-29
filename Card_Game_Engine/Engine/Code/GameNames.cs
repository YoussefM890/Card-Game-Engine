using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Code;

/// <summary>
/// v0.54: the names one game's things have in code, all in one space of names: players and sides (their names),
/// tables and functions (their names), buttons (their names), cells (a hidden name, else their label, else their
/// place r7c2) and rules (a hidden name, else their description, else rule_3). A name that is taken gets a suffix,
/// never a Python word. Variables and choices need none of this: a variable is written with its owner
/// (game.Phase) and a choice in quotes. The writer and the reader both work the names out with this class, so a
/// game read back keeps them.
/// </summary>
public sealed class GameNames
{
    /// <summary>Words of the code form itself: no game's thing is named one of these (it gets a suffix).</summary>
    public static readonly HashSet<string> CodeWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "game", "look", "board", "deck", "hand_moves", "card_columns", "pictures", "files", "effects", "way_to_play", "extra", "formula", "message",
        "step", "trigger", "when", "for_each", "rule", "finish_first", "remove", "rename", "always", "never", "sometimes",
        "at_end", "measure", "otherwise", "at_the_same_time",
        "Player", "Team", "Cell", "Deck", "Card", "standard_52", "PlayerAction", "Pick", "Move", "Table", "Column", "Option",
        "Number", "YesNo", "Choice", "PlayerList", "Cards", "Visibility", "Function", "Timer",
        "me", "everyone", "nobody", "anyone", "owner", "player", "card", "team", "this", "here", "row", "tables", "all_players",
        "all_teams", "moved", "changed", "lambda", "len", "any", "all", "sum", "max", "min", "list", "sorted", "set", "tuple",
        "print", "range", "self", "Yes", "No",
    };

    /// <summary>The code form's words as code spells them (Deck and deck), and the formula words: no thing takes one.</summary>
    private static readonly HashSet<string> ReservedWords = new(
        CodeWords.Concat(CodeWords.Select(w => w.ToLowerInvariant())).Concat(CodeWords.Select(w => char.ToUpperInvariant(w[0]) + w[1..])), StringComparer.Ordinal);

    /// <summary>Whether a name is the code form's own (Deck, deck, Player...), so no game's thing may take it.</summary>
    public static bool Reserved(string name) => ReservedWords.Contains(name) || Expression.BuiltInFunctions.Contains(name) || Steps.Contains(name);

    /// <summary>The code names of the actions and triggers: a rule or cell named so would read as the step (end_game).</summary>
    private static readonly HashSet<string> Steps = new(
        EngineRegistry.Catalog.Actions.Select(a => CodeNames.Of(a)).Concat(EngineRegistry.Catalog.Triggers.Select(t => CodeNames.Of(t))), StringComparer.Ordinal);

    private readonly Dictionary<string, string> _taken = new(StringComparer.Ordinal); // name -> what has it (Python tells case apart)

    public Dictionary<int, string> Players { get; } = new();
    public Dictionary<int, string> Teams { get; } = new();
    public Dictionary<int, string> Buttons { get; } = new();
    public Dictionary<int, string> Cells { get; } = new();
    public Dictionary<string, string> Tables { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<Rule, string> Rules { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>The player or side behind an identifier (its name).</summary>
    private readonly Dictionary<string, string> _people = new(StringComparer.Ordinal);

    /// <summary>The identifier of a player's or side's name.</summary>
    private readonly Dictionary<string, string> _peopleIds = new(StringComparer.OrdinalIgnoreCase);

    public FormulaCode Formulas { get; }

    /// <param name="game">The game (its grid is read as numbered squares).</param>
    /// <param name="cells">The squares that are cells (not unused, not under a merged area), in the order the code lists them.</param>
    public GameNames(CreateGame game, IReadOnlyList<int> cells)
    {
        var columns = new CardColumns(game.CardColumns);
        var variables = (game.Variables ?? new()).Concat(columns.All).ToList();
        var choices = variables.Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options).Select(o => o.Name.Trim())
            .Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var functions = game.Functions ?? new();
        // Choices code writes in quotes: the game's own (a variable's, a card column it changed); Ace and Hearts stay words
        var quoted = (game.Variables ?? new()).Concat(game.CardColumns != null ? columns.All : Enumerable.Empty<VariableDefinition>())
            .Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options).Select(o => o.Name.Trim())
            .Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var word in CodeWords) _taken[word] = "code";
        foreach (var word in CodeWords.Select(w => w.ToLowerInvariant()).Concat(CodeWords.Select(w => char.ToUpperInvariant(w[0]) + w[1..])))
            _taken.TryAdd(word, "code"); // Deck and deck are both the code form's
        foreach (var word in Expression.BuiltInFunctions) _taken.TryAdd(word, "formula word");
        foreach (var word in Steps) _taken.TryAdd(word, "step");

        // ---- players and sides: their identifier is their name; formulas name them
        foreach (var team in game.Teams ?? new())
            if (!team.Solo)
                Teams[team.Id] = Person(team.Name, $"team {team.Id}");
        foreach (var player in game.Players ?? new())
            Players[player.Id] = Person(player.Role, $"player {player.Id}");

        // ---- tables and functions: formulas name them, so they keep their names
        foreach (var table in game.Tables ?? new())
            if (!Tables.ContainsKey(table.Name.Trim()))
                Tables[table.Name.Trim()] = Claim(Identifier(table.Name), "table");
        foreach (var function in functions) Claim(function.Name.Trim(), "function", exact: true);

        // ---- names a cell must not take, or a formula would read it as the cell
        var locals = functions.SelectMany(f => f.Inputs.Select(i => i.Name).Concat((f.With ?? new()).Select(w => w.Name)))
            .Concat(variables.Select(v => v.Name)).Concat(choices).Select(n => n.Trim()).Where(n => n.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // ---- buttons
        var buttons = game.ManualTriggers ?? new();
        foreach (var button in buttons)
            Buttons[button.Id] = Claim(Identifier(button.Name), "button");

        // ---- cells
        foreach (var number in cells)
        {
            var item = game.Grid.GetValueOrDefault(number);
            var (row, column) = (number / Math.Max(game.Width, 1) + 1, number % Math.Max(game.Width, 1) + 1);
            var wanted = !string.IsNullOrWhiteSpace(item?.Name) ? item!.Name!.Trim()
                : !string.IsNullOrWhiteSpace(item?.Label) ? Identifier(item!.Label!)
                : $"r{row}c{column}";
            if (locals.Contains(wanted)) wanted += "_cell";
            Cells[number] = Claim(wanted, "cell");
        }

        // ---- rules (inner rules have no name: they are an if)
        var ruleNumber = 0;
        foreach (var rule in game.Rules)
        {
            ruleNumber++;
            var wanted = !string.IsNullOrWhiteSpace(rule.Name) ? rule.Name!.Trim() : RuleName(rule.Description) ?? $"rule_{ruleNumber}";
            Rules[rule] = Claim(wanted, "rule");
        }

        var multi = Expression.MultiWordNames(game.Players ?? new(), game.Teams ?? new(), variables);
        var cellVariables = variables.Where(v => v.Type == VariableTypeEnum.Cell).Select(v => v.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var byName = Cells.GroupBy(c => c.Value, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.Ordinal);
        Formulas = new FormulaCode
        {
            Names = multi,
            HoldsACell = cellVariables.Contains,
            OwnColumn = Card_Game_Engine.Engine.Tables.GameTables.ColumnsOfCells(game.Tables ?? new()).Contains,
            CellName = n => Cells.GetValueOrDefault(n),
            CellNumber = name => byName.TryGetValue(name, out var n) ? n : null,
            Identifier = name => _peopleIds.GetValueOrDefault(name.Trim()),
            NameOf = id => _people.GetValueOrDefault(id),
            Quoted = name => quoted.Contains(name.Trim()) && !_peopleIds.ContainsKey(name.Trim()),
        };
    }

    /// <summary>The player's or side's name behind an identifier; null for any other word.</summary>
    public string? Person(string identifier) => _people.GetValueOrDefault(identifier);

    /// <summary>Whether a name's identifier gives the name back ("_" for a space), so code needs no name="...".</summary>
    public static bool Derivable(string name, string identifier) => identifier.Replace('_', ' ') == name.Trim();

    private string Person(string name, string what)
    {
        var id = Claim(Identifier(name), what);
        _people[id] = name.Trim();
        _peopleIds.TryAdd(name.Trim(), id);
        return id;
    }

    /// <summary>The name as an identifier: spaces are _, other signs go; never starts with a digit.</summary>
    public static string Identifier(string name)
    {
        var plain = name.Trim().Replace(' ', '_');
        if (CodeNames.IsIdentifier(plain)) return plain;
        var cleaned = Regex.Replace(name.Trim().Replace("'", "").Replace("\u2019", ""), @"[^\p{L}\p{N}_]+", "_").Trim('_');
        cleaned = new string(cleaned.Where(c => c < 128).ToArray());
        if (cleaned.Length == 0) return "_";
        return char.IsDigit(cleaned[0]) ? "_" + cleaned : CodeNames.Safe(cleaned);
    }

    /// <summary>A rule's name from its description: its first words before a ":" in snake_case, five at most.</summary>
    public static string? RuleName(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return null;
        var head = description.Split(':')[0];
        var words = Regex.Matches(head.ToLowerInvariant().Replace("'", "").Replace("\u2019", ""), @"[a-z0-9]+").Select(m => m.Value).Take(5).ToList();
        if (words.Count == 0) return null;
        var name = string.Join("_", words);
        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    /// <summary>Takes the name for a thing, or the name with a suffix when it is taken (or a Python word).</summary>
    private string Claim(string wanted, string what, bool exact = false)
    {
        var name = CodeNames.Safe(wanted);
        if (exact)
        {
            _taken[name] = what;
            return name;
        }

        var candidate = name;
        for (var i = 2; _taken.ContainsKey(candidate); i++) candidate = $"{name}_{i}";
        _taken[candidate] = what;
        return candidate;
    }
}

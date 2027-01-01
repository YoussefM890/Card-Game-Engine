using System.Globalization;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Names;

/// <summary>The kinds of named things a game has (v0.48), as the builder and the AI's commands write them.</summary>
public static class NameKinds
{
    public const string Variable = "variable";
    public const string Function = "function";
    public const string Table = "table";

    /// <summary>A table's column: its table is <see cref="NamedThing.Of"/>.</summary>
    public const string Column = "column";

    /// <summary>One choice of a choice variable: the variable is <see cref="NamedThing.Of"/>.</summary>
    public const string Choice = "choice";

    /// <summary>A player (seat), by its name (role).</summary>
    public const string Player = "player";

    /// <summary>A side (team).</summary>
    public const string Team = "team";

    public const string Button = "button";

    /// <summary>v0.60: one of the game's timers.</summary>
    public const string Timer = "timer";
    public const string Cell = "cell";

    public static readonly string[] All = { Variable, Function, Table, Column, Choice, Player, Team, Button, Timer, Cell };

    /// <summary>Whose a variable is, in the words <see cref="NamedThing.Scope"/> and messages use: game, player, team or card.</summary>
    public static string ScopeOf(VariableScopeEnum scope) => scope switch
    {
        VariableScopeEnum.Player => "player",
        VariableScopeEnum.Team => "team",
        VariableScopeEnum.Card => "card",
        _ => "game",
    };
}

/// <summary>One place a thing is used: in words, and where it is in the game file (a JSON pointer to the value).</summary>
public sealed record NamePlace(string Where, string Pointer);

/// <summary>A named thing of a game and every place that uses it.</summary>
/// <param name="Of">What it belongs to: a column's table, a choice's variable (null for the rest).</param>
/// <param name="Id">Its id, for the things that have one (variables, choices among their variable's, players, sides, buttons, cells).</param>
/// <param name="At">Where it is defined, as a pointer into the game file ("/variables/3"): where "go to definition" goes.</param>
/// <param name="Scope">
/// v0.49, variables only: whose it is, "game", "player", "team" or "card" (null for the rest). All variables are in
/// the file's "variables", but a card variable is shown on the Deck page, not the Variables page: the builder opens
/// the page by this (and so do the places inside a card variable, /variables/3/exceptions/0/when).
/// </param>
public sealed record NamedThing(string Kind, string Name, string? Of, int? Id, List<NamePlace> Places, string At = "", string? Scope = null);

/// <summary>
/// Where each named thing of a game is used (v0.48): variables, functions, tables and columns, choices, players,
/// sides, buttons and cells. Formulas are read by their words (<see cref="Expression.NamesIn"/>); settings that
/// keep a thing by its id (a Set Variable's variable, a rule's button, a message's players) count too.
/// </summary>
public sealed class NameUses : GameWalker
{
    private readonly List<NamedThing> _things = new();
    private readonly Dictionary<(string Kind, string Of, string Name), NamedThing> _byName = new();
    private readonly Dictionary<(string Kind, int Id), NamedThing> _byId = new();
    private readonly IReadOnlyList<string> _multiWord;

    private NameUses(JsonObject game) : base(game)
    {
        _multiWord = FormulaNames;
        foreach (var (variable, v) in VariableList.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
        {
            Add(NameKinds.Variable, variable.Name, null, variable.Id, $"/variables/{v}", NameKinds.ScopeOf(variable.Scope));
            if (variable.Type == VariableTypeEnum.Enum)
                foreach (var (option, o) in variable.Options.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
                    Add(NameKinds.Choice, option.Name, variable.Name.Trim(), option.Id, $"/variables/{v}/options/{o}");
        }

        foreach (var (function, f) in Indexed(Game["functions"]))
            if (Text(function["name"]) is { } name && name.Trim().Length > 0)
                Add(NameKinds.Function, name, null, Int(function["id"]), $"/functions/{f}");
        foreach (var (table, t) in TableList.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
        {
            Add(NameKinds.Table, table.Name, null, null, $"/tables/{t}");
            foreach (var (column, c) in table.Columns.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
                Add(NameKinds.Column, column.Name, table.Name.Trim(), null, $"/tables/{t}/columns/{c}");
        }

        foreach (var (timer, t) in Indexed(Game["timers"]).Where(x => Text(x.Item["name"])?.Trim() is { Length: > 0 }))
            Add(NameKinds.Timer, Text(timer["name"])!, null, Int(timer["id"]), $"/timers/{t}");
        foreach (var (player, p) in PlayerList.Select((x, i) => (x, i)))
            Add(NameKinds.Player, player.Role ?? $"Player {player.Id}", null, player.Id, $"/players/{p}");
        foreach (var (team, t) in TeamList.Select((x, i) => (x, i)))
            Add(NameKinds.Team, team.Name ?? $"Side {team.Id}", null, team.Id, $"/teams/{t}");
        foreach (var (button, b) in Indexed(Game["manualTriggers"]))
            if (Int(button["id"]) is { } id)
                Add(NameKinds.Button, Text(button["name"]) ?? $"Button {id}", null, id, $"/manualTriggers/{b}");
    }

    private void Add(string kind, string name, string? of, int? id, string at, string? scope = null)
    {
        var thing = new NamedThing(kind, name.Trim(), of, id, new(), at, scope);
        _things.Add(thing);
        _byName.TryAdd((kind, of?.ToLowerInvariant() ?? "", name.Trim().ToLowerInvariant()), thing);
        if (id != null && of == null) _byId.TryAdd((kind, id.Value), thing); // a choice's id is its place among its variable's
    }

    /// <summary>Every named thing of the game, each with the places that use it (cells too, by number).</summary>
    public static List<NamedThing> Of(JsonObject game)
    {
        var uses = new NameUses((JsonObject)game.DeepClone());
        uses.Walk();
        foreach (var (cell, places) in CellMoves.UsesAt(game))
            uses._things.Add(new NamedThing(NameKinds.Cell, cell.ToString(CultureInfo.InvariantCulture), null, cell, places, $"/grid/{cell}"));
        return uses._things;
    }

    // ---- finding things

    private NamedThing? Named(string kind, string name, string? of = null) =>
        _byName.GetValueOrDefault((kind, of?.ToLowerInvariant() ?? "", name.Trim().ToLowerInvariant()));

    private IEnumerable<NamedThing> AllNamed(string kind, string name) =>
        _things.Where(t => t.Kind == kind && string.Equals(t.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    private void Used(NamedThing? thing)
    {
        if (thing == null) return;
        if (!thing.Places.Any(p => p.Pointer == Pointer)) thing.Places.Add(new NamePlace(Where, Pointer));
    }

    /// <summary>
    /// A word on its own: a choice, a player's or a side's name. Compared with a named value (<paramref name="about"/>),
    /// it is that variable's choice or player, and none of the cards' own words (this.Suit = Hearts).
    /// </summary>
    private void Word(string name, string? about = null)
    {
        if (about != null)
        {
            var variable = VariableList.FirstOrDefault(v => string.Equals(v.Name.Trim(), about, StringComparison.OrdinalIgnoreCase));
            if (variable?.Type == VariableTypeEnum.Enum)
            {
                Used(Named(NameKinds.Choice, name, variable.Name.Trim()));
                return;
            }

            if (variable?.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList)
            {
                Used(Named(NameKinds.Player, name));
                return;
            }

            if (variable != null || CardColumnList.All.Any(c => string.Equals(c.Name.Trim(), about, StringComparison.OrdinalIgnoreCase))) return;
        }

        foreach (var choice in AllNamed(NameKinds.Choice, name)) Used(choice);
        foreach (var player in AllNamed(NameKinds.Player, name)) Used(player);
        foreach (var team in AllNamed(NameKinds.Team, name)) Used(team);
    }

    private void InFormula(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        List<NameAt> names;
        try
        {
            names = Expression.NamesIn(text, _multiWord, Locals);
        }
        catch (ExpressionException)
        {
            return; // not a formula the engine can read: the checker says so
        }

        foreach (var name in names)
        {
            switch (name.Kind)
            {
                case NameKindEnum.Reference:
                    Used(Named(NameKinds.Variable, name.Name) ?? Named(NameKinds.Timer, name.Name));
                    break;
                case NameKindEnum.Table:
                    Used(Named(NameKinds.Table, name.Name));
                    break;
                case NameKindEnum.Member:
                    // tables.Seats.Hand, row.Hand: a column; me.Score, this.Points: a variable of that value, else a
                    // column of that name
                    // (row.X in a part for each row: the column of that part's table, v0.50)
                    if (name.Column is { } table)
                        foreach (var column in AllNamed(NameKinds.Column, name.Name)
                                     .Where(col => table == "row"
                                         ? RowTableOf(name.Name) is not { } rowTable || string.Equals(col.Of, rowTable.Name.Trim(), StringComparison.OrdinalIgnoreCase)
                                         : string.Equals(col.Of, table.Trim(), StringComparison.OrdinalIgnoreCase)))
                            Used(column);
                    else if (Named(NameKinds.Variable, name.Name) is { } variable && variable.Id is { } id &&
                        VariablesById.GetValueOrDefault(id)?.Scope != VariableScopeEnum.Game)
                        Used(variable);
                    else if (Named(NameKinds.Timer, name.Name) is { } timer) Used(timer);
                    else
                        foreach (var column in AllNamed(NameKinds.Column, name.Name))
                            Used(column);
                    break;
                case NameKindEnum.Call:
                    Used(Named(NameKinds.Function, name.Name));
                    break;
                default:
                    if (!IsOfTheList(name)) Word(name.Name, name.About);
                    break;
            }
        }
    }

    /// <summary>A value that is not a formula: one of the variable's choices, or a player's or side's name.</summary>
    private void Plain(string text)
    {
        var value = text.Trim();
        if (value.Length == 0) return;
        if (ValueOf is { Type: VariableTypeEnum.Enum } choice)
            Used(Named(NameKinds.Choice, value, choice.Name.Trim()));
        else if (ValueOf is { Type: VariableTypeEnum.Player or VariableTypeEnum.PlayerList })
            Used(Named(NameKinds.Player, value));
        else if (ValueOf == null)
            Word(value);
    }

    // ---- the kinds of value

    protected override void Formula(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        if (Expression.LooksLikeFormula(text)) InFormula(text);
        else Plain(text);
    }

    protected override void Cells(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        foreach (var (part, _) in Parts(text))
            if (!int.TryParse(part.Trim(), out _))
                InFormula(part);
    }

    protected override void Numbers(JsonObject holder, string key)
    {
        if (holder[key] is JsonArray list)
            foreach (var item in list)
                if (Text(item) is { } text)
                    Cells(new JsonObject { ["value"] = text }, "value");
    }

    protected override void Message(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { } text) MapMessage(text, part => { InFormula(part); return part; });
    }

    protected override void VariableId(JsonObject holder, string key)
    {
        var id = Int(holder[key]) ?? (int.TryParse(Text(holder[key]), out var parsed) ? parsed : null);
        if (id != null) Used(_byId.GetValueOrDefault((NameKinds.Variable, id.Value)));
    }

    protected override void Timer(JsonObject holder, string key)
    {
        var id = Int(holder[key]) ?? (int.TryParse(Text(holder[key]), out var parsed) ? parsed : null);
        Used(id != null ? _byId.GetValueOrDefault((NameKinds.Timer, id.Value)) : Named(NameKinds.Timer, Text(holder[key]) ?? ""));
    }

    /// <summary>v0.53: a Variable column's cell uses the variable it names.</summary>
    protected override void VariableName(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { } name) Used(Named(NameKinds.Variable, name.Trim().Trim('"')));
    }

    protected override void Players(JsonObject holder, string key) => People(holder, key, NameKinds.Player);

    protected override void Teams(JsonObject holder, string key) => People(holder, key, NameKinds.Team);

    protected override void Choices(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        foreach (var (part, _) in Parts(text))
            if (Expression.LooksLikeFormula(part.Trim())) InFormula(part.Trim());
            else Plain(part.Trim());
    }

    protected override void Spots(JsonObject holder, string key) => People(holder, key, NameKinds.Player);

    /// <summary>Players or sides: ids, names, "me" and formulas.</summary>
    private void People(JsonObject holder, string key, string kind)
    {
        IEnumerable<JsonNode?> items = holder[key] is JsonArray list ? list : new[] { holder[key] };
        foreach (var item in items)
        {
            if (Int(item) is { } id)
            {
                Used(_byId.GetValueOrDefault((kind, id)));
                continue;
            }

            if (Text(item) is not { } text) continue;
            foreach (var (part, _) in Parts(text))
            {
                var trimmed = part.Trim();
                if (int.TryParse(trimmed, out var number)) Used(_byId.GetValueOrDefault((kind, number)));
                else if ((Named(kind, trimmed) ?? (TeamsToo ? Named(NameKinds.Team, trimmed) : null)) is { } named) Used(named);
                else if (Expression.LooksLikeFormula(trimmed)) InFormula(trimmed);
            }
        }
    }

    protected override void Button(JsonObject holder, string key)
    {
        if (Int(holder[key]) is { } id) Used(_byId.GetValueOrDefault((NameKinds.Button, id)));
    }

    protected override void Each(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { Length: > 0 } table) Used(Named(NameKinds.Table, table));
    }

    protected override void Filter(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, @"(?<![\p{L}\p{N}])v(\d+)(?![\p{L}\p{N}])"))
            Used(_byId.GetValueOrDefault((NameKinds.Variable, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))));
    }
}

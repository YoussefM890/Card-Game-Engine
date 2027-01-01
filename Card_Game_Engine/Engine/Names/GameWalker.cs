using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>
/// Visits every place a game file names something (v0.48, grown out of v0.43's cell moves): rule settings,
/// buttons and their picks, permission lines, variables, tests, functions, tables and the board's cells. Each
/// place comes with its name in words (<see cref="Where"/>: "Rule 3 (Deal): Move Cards, To Positions") and where it
/// is in the file (<see cref="Pointer"/>, a JSON pointer: "/rules/2/actions/0/parameters/1/value"), so the builder
/// can go there. A subclass reads or rewrites the kinds of value it cares about; the rest are passed by.
///
/// New kinds of mention go here and nowhere else: a rule setting says what it holds in its definition
/// (<see cref="ParameterDefinition.NamesCells"/>, <see cref="ParameterHoldsEnum"/>, <see cref="ParameterDefinition.OptionSource"/>).
/// Works on the JSON itself, so nothing a game file holds is lost or reordered.
/// </summary>
public abstract class GameWalker
{
    protected static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    protected readonly JsonObject Game;
    protected readonly List<VariableDefinition> VariableList;
    protected readonly Dictionary<int, VariableDefinition> VariablesById;
    protected readonly List<Tables.GameTable> TableList;
    protected readonly List<Player> PlayerList;
    protected readonly List<Team> TeamList;

    /// <summary>The cards' own columns (Rank, Suit... with the game's own choices).</summary>
    protected readonly CardColumns CardColumnList;

    /// <summary>The multi-word names the game's formulas may write without quotes, as the engine reads them.</summary>
    protected readonly IReadOnlyList<string> FormulaNames;

    /// <summary>The place being read, in words.</summary>
    public string Where { get; protected set; } = "";

    private string _holder = "";
    private string _key = "";

    /// <summary>The value being read, as a JSON pointer into the game file.</summary>
    public string Pointer => $"{_holder}/{Escape(_key)}";

    /// <summary>
    /// The variable whose value the formula being read stands for (a Set Variable value, a variable's starting
    /// value), so a plain "Hearts" is known to be one of its choices. Null: not a variable's value.
    /// </summary>
    protected VariableDefinition? ValueOf { get; private set; }

    /// <summary>v0.59: the list a picked setting takes one of ("sound", "effect"); null while anything else is read.</summary>
    protected string? Takes { get; private set; }

    /// <summary>
    /// Whether a word of the formula being read (compared with nothing) is the app's own word of the list it gives one of, as hit in
    /// if(game.Strong, hit, none): not a choice or a player of the game that is called the same.
    /// </summary>
    protected bool IsOfTheList(Expressions.NameAt name) =>
        Takes != null && name.Kind == Expressions.NameKindEnum.Word && name.About == null && Appearance.PickedValue.AppWord(Takes, name.Name) != null;

    /// <summary>v0.63: the list of players being read takes teams too (<see cref="ParameterDefinition.TakesTeams"/>).</summary>
    protected bool TeamsToo { get; private set; }

    /// <summary>The names the formula being read may use as they are: a function's inputs and names.</summary>
    protected IReadOnlyList<string> Locals { get; private set; } = Array.Empty<string>();

    /// <summary>
    /// v0.50 (found by the PO's finding 18 check): the tables of the "for each row" parts around what is read,
    /// outermost first. An outer part puts its row.X in first (TableOpening), so row.X is the first of these tables
    /// that has a column X.
    /// </summary>
    private readonly List<string> _rowTables = new();

    /// <summary>The tables of the "for each row" parts around what is read, outermost first.</summary>
    protected IReadOnlyList<string> RowTables => _rowTables;

    /// <summary>The table row.X names here, or null when no part around it (or table) has a column X.</summary>
    protected Tables.GameTable? RowTableOf(string column) =>
        _rowTables.Select(name => TableList.FirstOrDefault(t => string.Equals(t.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            .FirstOrDefault(t => t?.Column(column.Trim()) != null);

    /// <summary>
    /// v0.52: the named rows of the parts around what is read ("lane:Lanes", for "as": "lane"), given to the
    /// formulas with <see cref="Locals"/>: lane.Facing is a column of Lanes, and "row" there is the part's around it.
    /// </summary>
    private readonly List<string> _rowNames = new();

    /// <summary>Reads what a part holds with its table, if it is written for each row of one, among the row tables.</summary>
    private void InPart(JsonObject? part, System.Action read)
    {
        var table = part == null ? null : Text(part["each"]);
        var name = part == null ? null : Text(part["as"])?.Trim();
        if (table?.Trim() is not { Length: > 0 } named || string.IsNullOrEmpty(name) || name.Equals("row", StringComparison.OrdinalIgnoreCase))
        {
            InTable(table, read);
            return;
        }

        _rowNames.Add($"{name}:{named}");
        try
        {
            read();
        }
        finally
        {
            _rowNames.RemoveAt(_rowNames.Count - 1);
        }
    }

    private void InTable(string? table, System.Action read)
    {
        var has = table?.Trim() is { Length: > 0 };
        if (has) _rowTables.Add(table!.Trim());
        try
        {
            read();
        }
        finally
        {
            if (has) _rowTables.RemoveAt(_rowTables.Count - 1);
        }
    }

    protected GameWalker(JsonObject game)
    {
        RuleFormat.Upgrade(game); // v0.52: an older file walked in the one-list shape
        Game = game;
        VariableList = Read<List<VariableDefinition>>("variables") ?? new();
        VariablesById = VariableList.GroupBy(v => v.Id).ToDictionary(g => g.Key, g => g.First());
        TableList = Read<List<Tables.GameTable>>("tables") ?? new();
        PlayerList = Read<List<Player>>("players") ?? new();
        TeamList = Read<List<Team>>("teams") ?? new();
        CardColumnList = new CardColumns(Read<CardColumnSettings>("cardColumns"));
        FormulaNames = Expression.MultiWordNames(PlayerList, TeamList, VariableList.Concat(CardColumnList.All));
    }

    protected T? Read<T>(string key) where T : class
    {
        try
        {
            return Game[key]?.Deserialize<T>(Options);
        }
        catch (JsonException)
        {
            return null; // the checker says what is wrong with it
        }
    }

    // ---- what a subclass reads or rewrites (holder[key] is the value; Where and Pointer say where it is)

    /// <summary>One cell, as a number.</summary>
    protected virtual void Number(JsonObject holder, string key)
    {
    }

    /// <summary>A list of cells: numbers, and parts written as formulas ([43, "me.Hand"]).</summary>
    protected virtual void Numbers(JsonObject holder, string key)
    {
    }

    /// <summary>A cells setting: numbers, or formulas that give a cell, with commas between ("23, 2", "game.Taken").</summary>
    protected virtual void Cells(JsonObject holder, string key)
    {
    }

    /// <summary>v0.59: where an effect comes from or goes to: as <see cref="Cells"/>, and players too ("game.Attacker", "me", "Seat 2, 14").</summary>
    protected virtual void Spots(JsonObject holder, string key) => Cells(holder, key);

    /// <summary>A part of such a setting that is one of the players: "me", a name, an id below 0.</summary>
    protected bool IsPerson(string part) => part.Trim() is { Length: > 0 } word &&
        (word.StartsWith('-') && int.TryParse(word, out _) || PlayerList.Any(p => OneName.SameWords(p.Role, word)));

    /// <summary>A formula, or a plain value (a count, a choice, a player's name).</summary>
    protected virtual void Formula(JsonObject holder, string key)
    {
    }

    /// <summary>A text whose {...} parts are formulas.</summary>
    protected virtual void Message(JsonObject holder, string key)
    {
    }

    /// <summary>v0.57: one of a list (a sound, an icon, a color): the name picked says nothing of the game's; else a formula giving one.</summary>
    protected virtual void Picked(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        if (text.Contains('{')) Message(holder, key);
        else if (!Appearance.PickedValue.IsName(text)) Formula(holder, key);
    }

    /// <summary>A variable by its id (Set Variable's variable, a pick's variable).</summary>
    protected virtual void VariableId(JsonObject holder, string key)
    {
    }

    /// <summary>v0.53: a variable by its name: a cell of a Variable column (Damage_Left).</summary>
    protected virtual void VariableName(JsonObject holder, string key)
    {
    }

    /// <summary>Players: ids, names ("North", "me") and formulas ("game.Dealer"), in a list or a text with commas.</summary>
    protected virtual void Players(JsonObject holder, string key)
    {
    }

    /// <summary>v0.60: choices of <see cref="ValueOf"/>: ids, names and formulas giving one, with commas between.</summary>
    protected virtual void Choices(JsonObject holder, string key)
    {
    }

    /// <summary>Sides (teams): ids, names and formulas, as <see cref="Players"/>.</summary>
    protected virtual void Teams(JsonObject holder, string key)
    {
    }

    /// <summary>A rule's trigger that is one of the game's buttons (holder[key] is its id).</summary>
    protected virtual void Button(JsonObject holder, string key)
    {
    }

    /// <summary>v0.60: one of the game's timers (holder[key] is its id, or its name).</summary>
    protected virtual void Timer(JsonObject holder, string key)
    {
    }

    /// <summary>"For each row of" a table (holder[key] is the table's name).</summary>
    protected virtual void Each(JsonObject holder, string key)
    {
    }

    /// <summary>A card filter's text, whose "v12" parts are card variables by id.</summary>
    protected virtual void Filter(JsonObject holder, string key)
    {
    }

    // ---- the walk

    private void At(string holder, string key, string where)
    {
        (_holder, _key, Where) = (holder, key, where);
    }

    private void Visit(JsonObject holder, string pointer, string key, string where, Action<JsonObject, string> read,
        VariableDefinition? valueOf = null, IReadOnlyList<string>? locals = null)
    {
        if (!holder.ContainsKey(key)) return;
        At(pointer, key, where);
        ValueOf = valueOf;
        Locals = _rowNames.Count == 0 ? locals ?? Array.Empty<string>() : (locals ?? Array.Empty<string>()).Concat(_rowNames).ToList();
        read(holder, key);
        ValueOf = null;
        Locals = Array.Empty<string>();
    }

    public void Walk()
    {
        Visit(Game, "", "startingPosition", "The deck's starting cell", Number);
        // v0.58: one line, or a list of them
        if (Game["botGoal"] is not JsonArray goal) Visit(Game, "", "botGoal", "What counts for bots", Formula);
        else
            for (var i = 0; i < goal.Count; i++)
            {
                var line = i.ToString(CultureInfo.InvariantCulture);
                var held = new JsonObject { [line] = goal[i]?.DeepClone() };
                Visit(held, "/botGoal", line, $"What counts for bots, line {i + 1}", Formula);
                if (!JsonNode.DeepEquals(held[line], goal[i])) goal[i] = held[line]?.DeepClone();
            }

        var rules = Game["rules"] as JsonArray ?? new JsonArray();
        for (var i = 0; i < rules.Count; i++)
            Rule(rules[i] as JsonObject, (i + 1).ToString(CultureInfo.InvariantCulture), $"/rules/{i}");

        foreach (var (button, b) in Indexed(Game["manualTriggers"]))
        {
            InPart(button, () =>
            {
                var name = $"Button \"{Text(button["name"])}\"";
                var at = $"/manualTriggers/{b}";
                // v0.51: a button written for each row says which row in its name ("Bid {row.Tricks}")
                Visit(button, at, "name", $"{name}: Name", Message);
                Visit(button, at, "description", $"{name}: Description", Message);
                Visit(button, at, "availableWhen", $"{name}: Available when", Formula);
                Visit(button, at, "shownWhen", $"{name}: Shown when", Formula);
                Visit(button, at, "readyWhen", $"{name}: Ready when", Formula);
                Visit(button, at, "visibleTo", $"{name}: Who has it", Players);
                Visit(button, at, "each", $"{name}: for each row of", Each);
                foreach (var (key, index) in Indexed(button["keys"]))
                {
                    var keyAt = $"{at}/keys/{index}";
                    Visit(key, keyAt, "key", $"{name}: key {index + 1}", Message);
                    Visit(key, keyAt, "taps", $"{name}: key {index + 1}, Taps", Numbers);
                }

                foreach (var (pick, index) in Indexed(button["picks"]))
                {
                    var pickAt = $"{at}/picks/{index}";
                    Visit(pick, pickAt, "from", $"{name}: pick {index + 1}, From", Numbers);
                    Visit(pick, pickAt, "which", $"{name}: pick {index + 1}, Which", Formula);
                    Visit(pick, pickAt, "variable", $"{name}: pick {index + 1}, kept in", VariableId);
                    Visit(pick, pickAt, "prompt", $"{name}: pick {index + 1}, Prompt", Message);
                    Visit(pick, pickAt, "reason", $"{name}: pick {index + 1}, When it can't be played", Message);
                }
            });
        }

        foreach (var (entry, index) in Indexed((Game["permissions"] as JsonObject)?["entries"]))
        {
            var name = Text(entry["description"]) is { Length: > 0 } description ? $"Permission \"{description}\"" : $"Permission {index + 1}";
            var at = $"/permissions/entries/{index}";
            InPart(entry, () =>
            {
                Visit(entry, at, "cells", $"{name}: cells", Numbers);
                Visit(entry, at, "when", $"{name}: When", Formula);
                Visit(entry, at, "reason", $"{name}: When it can't be played", Message);
                Visit(entry, at, "playerIds", $"{name}: players", Players);
                Visit(entry, at, "teamIds", $"{name}: sides", Teams);
                Visit(entry, at, "each", $"{name}: for each row of", Each);
            });
        }

        foreach (var (variable, index) in Indexed(Game["variables"]))
        {
            var name = $"Variable \"{Text(variable["name"])}\"";
            var at = $"/variables/{index}";
            var definition = VariablesById.GetValueOrDefault(Int(variable["id"]) ?? int.MinValue);
            if (definition?.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell)
                Visit(variable, at, "initialValue", $"{name}: starting value", Cells);
            else
                Visit(variable, at, "initialValue", $"{name}: starting value", Formula, definition);
            foreach (var (exception, e) in Indexed(variable["exceptions"]))
            {
                Visit(exception, $"{at}/exceptions/{e}", "when", $"{name}: exception", Formula);
                Visit(exception, $"{at}/exceptions/{e}", "value", $"{name}: exception", Formula, definition);
            }
        }

        foreach (var (timer, index) in Indexed(Game["timers"])) // v0.60
        {
            var name = $"Timer \"{Text(timer["name"])}\"";
            Visit(timer, $"/timers/{index}", "time", $"{name}: how long", Formula);
            Visit(timer, $"/timers/{index}", "cell", $"{name}: cell", Number);
        }

        // v0.55: the values drawn on the cards
        foreach (var (show, index) in Indexed(Game["cardShows"]))
        {
            var name = $"On the card: {(Text(show["name"]) is { Length: > 0 } shown ? shown : Text(show["value"]))}";
            foreach (var key in new[] { "value", "normal", "full", "empty" })
                Visit(show, $"/cardShows/{index}", key, name, Formula);
            if (!string.Equals(Text(show["when"])?.Trim(), CardShows.CardShow.WhenNotNormal, StringComparison.OrdinalIgnoreCase))
                Visit(show, $"/cardShows/{index}", "when", name, Formula);
        }

        // v0.59: the game's own effects
        foreach (var (id, effect) in (Game["effects"] as JsonObject)?.ToList() ?? new())
        {
            if (effect is not JsonObject own) continue;
            var (name, at) = ($"The effect \"{(Text(own["name"]) is { Length: > 0 } called ? called : id)}\"", $"/effects/{Escape(id)}");
            Visit(own, at, "text", $"{name}: Words", Message);
            Visit(own, at, "color", $"{name}: Color", Picked);
            Visit(own, at, "sound", $"{name}: Sound", Picked);
        }

        foreach (var (test, index) in Indexed(Game["tests"]))
        {
            var name = Text(test["name"]) is { Length: > 0 } testName ? $"Test \"{testName}\"" : $"Test {index + 1}";
            InPart(test, () =>
            {
                Visit(test, $"/tests/{index}", "formula", name, Formula);
                Visit(test, $"/tests/{index}", "each", $"{name}: for each row of", Each);
            });
        }

        // A game's own functions (v0.47): their formula and their worked-out names; inputs and names are read as they are
        foreach (var (function, index) in Indexed(Game["functions"]))
        {
            var name = $"Function \"{Text(function["name"])}\"";
            var at = $"/functions/{index}";
            var locals = Objects(function["inputs"]).Select(i => Text(i["name"])).Concat(Objects(function["with"]).Select(w => Text(w["name"])))
                .OfType<string>().Where(n => n.Trim().Length > 0).Select(n => n.Trim()).ToList();
            Visit(function, at, "formula", name, Formula, locals: locals);
            foreach (var (with, w) in Indexed(function["with"]))
                Visit(with, $"{at}/with/{w}", "formula", $"{name}: \"{Text(with["name"])}\"", Formula, locals: locals);
        }

        // Tables (v0.45): a column of cells holds cell numbers; any cell may hold a formula
        foreach (var (table, t) in Indexed(Game["tables"]))
        {
            var read = TableList.FirstOrDefault(x => string.Equals(x.Name, Text(table["name"]), StringComparison.OrdinalIgnoreCase));
            if (read == null) continue;
            _rowTables.Add(read.Name.Trim());
            foreach (var (column, c) in Indexed(table["columns"]))
            {
                if (read.Column(Text(column["name"])) is not { } kind) continue;
                Visit(column, $"/tables/{t}/columns/{c}", "formula", $"Table \"{read.Name}\": column {kind.Name}", (h, k) => TableCell(h, k, kind));
            }

            foreach (var (row, index) in Indexed(table["rows"]))
            foreach (var (key, _) in row.ToList())
            {
                if (read.Column(key) is not { } kind) continue;
                Visit(row, $"/tables/{t}/rows/{index}", key, $"Table \"{read.Name}\": row {index + 1}, {kind.Name}", (h, k) => TableCell(h, k, kind));
            }

            _rowTables.RemoveAt(_rowTables.Count - 1);
        }

        // The board: who sees a cell
        foreach (var (key, value) in Game["grid"] as JsonObject ?? new JsonObject())
        {
            if (value is not JsonObject cell || !int.TryParse(key, out var id)) continue;
            var name = Text(cell["label"]) is { Length: > 0 } label ? $"Cell {id} ({label})" : $"Cell {id}";
            Visit(cell, $"/grid/{Escape(key)}", "visibleTo", $"{name}: visible to", Players);
            Visit(cell, $"/grid/{Escape(key)}", "visibleToTeams", $"{name}: visible to sides", Teams);
            Visit(cell, $"/grid/{Escape(key)}", "shownWhen", $"{name}: shown while", Formula);
        }
    }

    /// <summary>One cell of a table (or a column's formula), read as its column's type says.</summary>
    private void TableCell(JsonObject holder, string key, Tables.TableColumn column)
    {
        switch (column.Kind)
        {
            case Tables.ColumnTypeEnum.Cell or Tables.ColumnTypeEnum.Cells:
                if (holder[key] is JsonArray) Numbers(holder, key);
                else Cells(holder, key);
                break;
            case Tables.ColumnTypeEnum.Text:
                Message(holder, key);
                break;
            case Tables.ColumnTypeEnum.Player or Tables.ColumnTypeEnum.Players:
                Players(holder, key);
                break;
            case Tables.ColumnTypeEnum.Team:
                Teams(holder, key);
                break;
            case Tables.ColumnTypeEnum.Variable:
                // v0.53: a variable's name (the column's formula, which it can't have, is read as one too)
                if (key == "formula") Formula(holder, key);
                else VariableName(holder, key);
                break;
            default:
                Formula(holder, key);
                break;
        }
    }

    private void Rule(JsonObject? rule, string number, string at)
    {
        if (rule == null) return;
        InPart(rule, () => RuleItself(rule, number, at));
    }

    private void RuleItself(JsonObject rule, string number, string at)
    {
        var name = Text(rule["description"]) is { Length: > 0 } description ? $"Rule {number} ({description})" : $"Rule {number}";
        Visit(rule, at, "description", $"{name}: Description", Message);
        Visit(rule, at, "each", $"{name}: for each row of", Each);
        foreach (var (trigger, i) in Indexed(rule["triggers"]))
        {
            if (Int(trigger["id"]) is { } id && Objects(Game["manualTriggers"]).FirstOrDefault(b => Int(b["id"]) == id) is { } button)
            {
                Visit(trigger, $"{at}/triggers/{i}", "id", $"{name}: when \"{Text(button["name"])}\" is pressed", Button);
                continue;
            }

            Element(name, trigger, $"{at}/triggers/{i}", EngineRegistry.GetTrigger(Int(trigger["id"]) ?? -1)?.Definition);
        }

        // v0.52: one list of actions, inner rules ({"rule": ...}) and "for each row" blocks; inner rules are numbered
        // in order through the blocks (as RuleItems.Placed numbers them)
        var counter = 0;
        void Items(JsonNode? items, string listAt)
        {
            foreach (var (item, i) in Indexed(items))
            {
                var itemAt = $"{listAt}/actions/{i}";
                if (item["rule"] is JsonObject inner)
                {
                    Rule(inner, $"{number}.{++counter}", $"{itemAt}/rule");
                    continue;
                }

                if (item["actions"] is JsonArray list)
                {
                    if (Text(item["each"]) == null)
                    {
                        Visit(item, itemAt, "where", $"{name}: at the same time: where", Formula);
                        Items(list, itemAt); // v0.56: a plain "at the same time" part
                        continue;
                    }

                    Visit(item, itemAt, "each", $"{name}: for each row of", Each);
                    InPart(item, () =>
                    {
                        Visit(item, itemAt, "where", $"{name}: for each row of {Text(item["each"])}: where", Formula);
                        Items(list, itemAt);
                    });
                    continue;
                }

                var definition = EngineRegistry.GetAction(Int(item["id"]) ?? -1)?.Definition;
                Element(name, item, itemAt, definition);
            }
        }

        Items(rule["actions"], at);
    }

    private void Element(string rule, JsonObject element, string at, ElementDefinition? definition)
    {
        if (definition == null) return;
        var settings = Objects(element["parameters"]).ToList();
        for (var i = 0; i < settings.Count; i++)
        {
            var setting = settings[i];
            if (definition.Parameters.FirstOrDefault(p => p.Id == Int(setting["id"])) is not { } parameter) continue;
            // "Set Variable: value"; a step with one setting of its own name reads once ("Condition")
            var where = string.Equals(definition.Display, parameter.Display, StringComparison.OrdinalIgnoreCase)
                ? $"{rule}: {definition.Display}"
                : $"{rule}: {definition.Display}: {definition.NameOf(parameter).ToLowerInvariant()}";
            var pointer = $"{at}/parameters/{IndexIn(element["parameters"], setting)}";

            // The value of a variable follows its type: a Cards or Cell variable's is a cells setting (Set Variable,
            // the Variable trigger, Ask), a choice's is one of its choices
            var variable = parameter.Type == ParameterTypeEnum.VariableValue && parameter.DependsOn is { } dependsOn
                ? settings.FirstOrDefault(s => Int(s["id"]) == dependsOn)?["value"]
                : null;
            var variableId = Int(variable) ?? (int.TryParse(Text(variable), out var parsed) ? parsed : int.MinValue);
            var definitionOf = VariablesById.GetValueOrDefault(variableId);

            if (parameter.TakesPlayers) Visit(setting, pointer, "value", where, Spots);
            else if (parameter.SeveralValues) // v0.60: what nobody can vote for
                Visit(setting, pointer, "value", where, definitionOf?.Type == VariableTypeEnum.Player ? Players : Choices, definitionOf);
            else if (parameter.NamesCells || definitionOf?.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell)
                Visit(setting, pointer, "value", where, Cells);
            // (v0.53: a Variable box may hold a formula giving a variable: lane.Damage)
            else if (parameter.OptionSource == OptionSources.Variables)
                Visit(setting, pointer, "value", where, Int(setting["value"]) != null || int.TryParse(Text(setting["value"])?.Trim(), out _) ? VariableId : Formula);
            else if (parameter.OptionSource == OptionSources.Timers)
                Visit(setting, pointer, "value", where, Timer);
            else if (parameter.OptionSource is OptionSources.Players or OptionSources.PlayersOrMe)
            {
                TeamsToo = parameter.TakesTeams;
                Visit(setting, pointer, "value", where, Players);
                TeamsToo = false;
            }
            else if (parameter.OptionSource == OptionSources.Teams)
                Visit(setting, pointer, "value", where, Teams);
            else if (parameter.Type == ParameterTypeEnum.Filter)
                Visit(setting, pointer, "value", where, Filter);
            else if (parameter.Picker != null)
            {
                Takes = parameter.Picker;
                Visit(setting, pointer, "value", where, Picked);
                Takes = null;
            }
            else if (parameter.Holds == ParameterHoldsEnum.Message)
                Visit(setting, pointer, "value", where, Message);
            else if (parameter.Type is ParameterTypeEnum.Text or ParameterTypeEnum.Formula or ParameterTypeEnum.VariableValue)
                Visit(setting, pointer, "value", where, Formula, definitionOf);
        }
    }

    // ---- helpers for subclasses

    protected static IEnumerable<JsonObject> Objects(JsonNode? list) => (list as JsonArray ?? new JsonArray()).OfType<JsonObject>();

    /// <summary>The objects of a list with their place in it (places of non-objects are skipped, never shifted).</summary>
    protected static IEnumerable<(JsonObject Item, int Index)> Indexed(JsonNode? list) =>
        (list as JsonArray ?? new JsonArray()).Select((item, i) => (item as JsonObject, i)).Where(x => x.Item1 != null)
        .Select(x => (x.Item1!, x.i));

    private static int IndexIn(JsonNode? list, JsonObject item) => (list as JsonArray)?.IndexOf(item) ?? -1;

    protected static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    protected static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>A JSON pointer's part: ~ and / written as ~0 and ~1.</summary>
    public static string Escape(string key) => key.Replace("~", "~0").Replace("/", "~1");

    /// <summary>
    /// The parts of a cells or players text, split at the commas that are not inside ( ) or [ ], each with where
    /// it starts ("23, me.Hand" gives "23" and "me.Hand").
    /// </summary>
    public static IEnumerable<(string Part, int Start)> Parts(string text)
    {
        var (depth, start) = (0, 0);
        for (var i = 0; i <= text.Length; i++)
        {
            var c = i < text.Length ? text[i] : ',';
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            if (c != ',' || (depth > 0 && i < text.Length)) continue;
            yield return (text[start..i], start);
            start = i + 1;
        }
    }

    /// <summary>The text with each of its parts (see <see cref="Parts"/>) given by <paramref name="change"/>, spaces kept.</summary>
    public static string MapParts(string text, Func<string, string> change)
    {
        var result = new StringBuilder();
        var first = true;
        foreach (var (part, _) in Parts(text))
        {
            if (!first) result.Append(',');
            first = false;
            var trimmed = part.Trim();
            result.Append(trimmed.Length == 0 ? part : part.Replace(trimmed, change(trimmed)));
        }

        return result.ToString();
    }

    /// <summary>A message with each {...} part given by <paramref name="change"/>.</summary>
    public static string MapMessage(string text, Func<string, string> change) =>
        !text.Contains('{') ? text : System.Text.RegularExpressions.Regex.Replace(text, @"\{([^{}]*)\}", m => "{" + change(m.Groups[1].Value) + "}");
}

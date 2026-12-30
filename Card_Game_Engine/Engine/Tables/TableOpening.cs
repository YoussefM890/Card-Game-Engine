using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>
/// "For each row" (v0.45): a rule (at any depth), a single step, a button or player action, a permission line or
/// a test that says "each": "Seats" is written once in the game file and opened out here, when the game is loaded,
/// into one ordinary part per row. The engine underneath never knows: it runs the same rules it always ran.
///
/// Inside such a part "row" is this row (v0.50):
/// - row.Hand: this row's cell. A fixed cell is put in as what it means (43, cell(43), South), so it also works
///   where only a number is taken (Card Moved's cells, a permission line's cells and players) and before a dot
///   (row.Spot.top.rank, row.Player.Score); a cell to work out (a variable, a formula), text and choices are read
///   from the row (tables.Seats.at(1).Power).
/// - row.next.Hand, row.previous(2).Hand: the cell of the row that many further, going round.
/// - in a rule's description, a button's name or its key, {row.Player} is put in as people read it (South).
/// - tables.Seats.Hand stays every row's.
/// A part whose row leaves a cell it names empty is not made for that row (in a list of cells or players an
/// empty cell only adds nothing, unless the list is then left empty). A nested part for each row of the same
/// table starts again with its own rows.
///
/// With or without "each", a list that takes fixed numbers only (who sees a button, where a pick is from, a
/// permission line's players, teams and cells) may name a whole column of fixed cells: "visibleTo":
/// ["tables.Seats.Player"] is every row's player. That too is put in here, as the numbers it stands for.
/// </summary>
public static class TableOpening
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const string DotName = @"[\p{L}_][\p{L}\p{N}_]*";

    /// <summary>row, row.next, row.previous(2), each with the column after it, if any.</summary>
    private static readonly Regex RowChain = new(
        $@"(?<![\p{{L}}\p{{N}}_.])\brow\b(?<steps>(?:\s*\.\s*(?:next|previous)\b(?:\s*\(\s*\d+\s*\))?)*)(?:\s*\.\s*(?<name>{DotName})\b(?!\s*\())?",
        RegexOptions.IgnoreCase);

    private static readonly Regex Step = new(@"(next|previous)\b(?:\s*\(\s*(\d+)\s*\))?", RegexOptions.IgnoreCase);

    /// <summary>A list entry that is a whole column of a table: tables.Seats.Player.</summary>
    private static readonly Regex WholeColumn = new($@"^\s*tables\s*\.\s*(?<table>{DotName})\s*\.\s*(?<name>{DotName})\s*$", RegexOptions.IgnoreCase);

    /// <summary>Whether the game has anything to open (a game without tables is never touched).</summary>
    public static bool Uses(CreateGame game)
    {
        if (game.Tables is { Count: > 0 }) return true;
        bool Items(List<Card_Game_Engine.Models.Global.Classes.Action>? items) => (items ?? new()).Any(a => a.Each != null || (a.Rule != null && Rule(a.Rule)) || Items(a.Actions));
        bool Rule(Rule rule) => rule.Each != null || Items(rule.Actions);
        return (game.Rules ?? new()).Any(Rule) || (game.ManualTriggers ?? new()).Any(b => b.Each != null) ||
               (game.Permissions?.Entries ?? new()).Any(e => e.Each != null) || (game.Tests ?? new()).Any(t => t.Each != null);
    }

    /// <summary>
    /// The game with every "for each row" part opened out (the same game when it has none). The game given is
    /// not changed: a room keeps it as it was sent.
    /// </summary>
    public static (CreateGame Game, List<string> Problems) Open(CreateGame game)
    {
        var (opened, problems, _) = OpenWithNotes(game);
        return (opened, problems);
    }

    /// <summary>
    /// As <see cref="Open(CreateGame)"/>, with what the checker also tells: the parts that were not made for a
    /// row because the row leaves a cell they name empty (meant, or a cell someone forgot).
    /// </summary>
    public static (CreateGame Game, List<string> Problems, List<string> Notes) OpenWithNotes(CreateGame game)
    {
        if (!Uses(game)) return (game, new(), new());
        var node = (JsonObject)JsonSerializer.SerializeToNode(game, Web)!;
        var opening = new Opening(node);
        opening.Run();
        return (node.Deserialize<CreateGame>(Web) ?? game, opening.Problems, NotesOf(opening));
    }

    private static List<string> NotesOf(Opening opening) =>
        opening.Skipped
            .GroupBy(s => (s.What, s.Part, s.Table))
            .Select(g => $"{g.Key.What} {(g.Key.Part.Length > 0 ? g.Key.Part + " " : "")}is for each row of {g.Key.Table}, but was not made for " +
                         $"{string.Join(", ", g.Select(s => s.Row).Distinct())}: a cell it names is empty in " +
                         $"{(g.Select(s => s.Row).Distinct().Count() == 1 ? "that row" : "those rows")}. Fine if that is meant; otherwise fill the cell in.")
            .ToList();

    /// <summary>
    /// v0.50 (PO finding 18): as <see cref="OpenWithNotes"/>, with the formulas whose row.X names no column of the
    /// part's table (said once in Problems, with the table's name), so the checker doesn't blame "row" for each row.
    /// </summary>
    public static (CreateGame Game, List<string> Problems, List<string> Notes, HashSet<string> NotColumns, List<string> Clashes) OpenForCheck(
        CreateGame game)
    {
        if (!Uses(game)) return (game, new(), new(), new(), new());
        var node = (JsonObject)JsonSerializer.SerializeToNode(game, Web)!;
        var opening = new Opening(node);
        opening.Run();
        // Said only when row.X is still there once every table is opened: in a part nested in another "for each
        // row", an inner part's row.X may be the outer table's column (that opening puts it in)
        var texts = new HashSet<string>();
        void Walk(JsonNode? n)
        {
            switch (n)
            {
                case JsonObject o: foreach (var (_, v) in o) Walk(v); break;
                case JsonArray a: foreach (var v in a) Walk(v); break;
                case JsonValue v when v.TryGetValue<string>(out var s):
                    texts.Add(s);
                    // A message's or a name's {...} parts are formulas of their own
                    foreach (Match m in Regex.Matches(s, @"\{([^{}]*)\}")) texts.Add(m.Groups[1].Value);
                    break;
            }
        }
        // The parts the opening opens (a way to play's own parts are opened when it is chosen)
        foreach (var part in new[] { "rules", "manualTriggers", "permissions", "tests" }) Walk(node[part]);
        var problems = opening.Problems.ToList();
        var notColumns = new HashSet<string>();
        foreach (var (message, copies) in opening.NotColumns)
        {
            if (!copies.Any(texts.Contains)) continue;
            problems.Add(message);
            notColumns.UnionWith(copies);
        }
        return (node.Deserialize<CreateGame>(Web) ?? game, problems, NotesOf(opening), notColumns, opening.Clashes.ToList());
    }

    /// <summary>Opens a game file in place; returns what could not be opened.</summary>
    public static List<string> Open(JsonObject game)
    {
        var opening = new Opening(game);
        opening.Run();
        return opening.Problems;
    }

    /// <summary>
    /// v0.52: a part may name its row ("as": "lane"): then lane.Facing, lane.next.Facing and lane are this row, and
    /// "row" is left for the part around it or inside it. A word: a letter, then letters, digits or _.
    /// </summary>
    public static readonly Regex RowName = new($@"^{DotName}$");

    /// <summary>The chain regex for a row name (row, row.next, row.previous(2), each with the column after it).</summary>
    private static Regex ChainFor(string name) => name.Equals("row", StringComparison.OrdinalIgnoreCase)
        ? RowChain
        : Chains.GetOrAdd(name.ToLowerInvariant(), n => new Regex(RowChain.ToString().Replace(@"\brow\b", $@"\b{Regex.Escape(n)}\b"),
            RegexOptions.IgnoreCase));

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> Chains = new();

    /// <summary>One row of one table, while a part is written for it.</summary>
    private sealed class Scope(GameTable table, int row, string name = "row")
    {
        public GameTable Table { get; } = table;
        public int Row { get; } = row;

        /// <summary>What the part calls its row (v0.52, "as"): "row" unless it named it.</summary>
        public string Name { get; } = name;

        public Regex Chain { get; } = ChainFor(name);

        /// <summary>The part names a cell this row leaves empty: it is not made for this row.</summary>
        public bool Empty { get; set; }
    }

    private sealed class Opening
    {
        private readonly JsonObject _game;
        private readonly List<GameTable> _tables;
        private readonly List<Player> _players;
        private readonly List<Team> _teams;
        private int _families;

        /// <summary>A "for each row" button: the table it walks and its copies' ids by row (null: none for that row).</summary>
        private readonly Dictionary<int, (GameTable Table, List<int?> Ids)> _buttons = new();

        public List<string> Problems { get; } = new();

        /// <summary>
        /// v0.50: each formula whose row.X names no column of its part's table: what to say, and the formula as each
        /// row's copy holds it (the checker says it only if a copy still has it once every table is opened).
        /// </summary>
        public Dictionary<string, HashSet<string>> NotColumns { get; } = new();

        /// <summary>
        /// v0.52: a part for each row inside another, both calling their row "row", where "row" can only mean the outer
        /// one (a column both tables have, or the row itself): what to say, once.
        /// </summary>
        public HashSet<string> Clashes { get; } = new();

        /// <summary>The rule (or button, line, test) being opened, for saying where a clash is.</summary>
        private string _owner = "";

        /// <summary>The parts not made for a row because it leaves a cell they name empty.</summary>
        public List<(string What, string Part, string Table, string Row)> Skipped { get; } = new();

        public Opening(JsonObject game)
        {
            _game = game;
            _tables = Read<List<GameTable>>("tables") ?? new();
            _players = Read<List<Player>>("players") ?? new();
            _teams = Read<List<Team>>("teams") ?? new();
        }

        private T? Read<T>(string key) where T : class
        {
            try
            {
                return _game[key]?.Deserialize<T>(Web);
            }
            catch (JsonException)
            {
                return null; // the checker says what is wrong with it
            }
        }

        public void Run()
        {
            if (_game["manualTriggers"] is JsonArray buttons) _game["manualTriggers"] = Buttons(buttons);
            if (_game["rules"] is JsonArray rules) _game["rules"] = Rules(rules, topLevel: true);
            if (_game["permissions"] is JsonObject permissions && permissions["entries"] is JsonArray entries)
                permissions["entries"] = Parts(entries, "Permission line", (copy, scope) => Describe(copy, "description", scope), fixedLists: true);
            if (_game["tests"] is JsonArray tests)
                _game["tests"] = Parts(tests, "Test", (copy, scope) => Describe(copy, "name", scope));
        }

        // ------------------------------------------------------------------ the parts

        /// <summary>A list with its "for each row" parts opened out, in place and in row order.</summary>
        /// <param name="fixedLists">The parts hold lists of fixed numbers (buttons, permission lines).</param>
        private JsonArray Parts(JsonArray list, string what, Action<JsonObject, Scope>? made = null, Action<JsonObject>? every = null,
            bool fixedLists = false)
        {
            var result = new JsonArray();
            foreach (var item in list)
            {
                if (item is not JsonObject part)
                {
                    result.Add(item?.DeepClone());
                    continue;
                }

                if (!what.StartsWith("A ", StringComparison.Ordinal)) _owner = $"{what} {Called(part)}".Trim();
                var each = part["each"] is JsonValue value && value.TryGetValue<string>(out var name) ? name?.Trim() : null;
                // v0.52: what the part calls its row ("as"), "row" when it says nothing
                var rowName = part["as"] is JsonValue asValue && asValue.TryGetValue<string>(out var called) && !string.IsNullOrWhiteSpace(called)
                    ? called.Trim() : "row";
                if (string.IsNullOrEmpty(each))
                {
                    var same = (JsonObject)part.DeepClone();
                    same.Remove("each");
                    same.Remove("as");
                    if (fixedLists) Whole(same);
                    every?.Invoke(same);
                    result.Add(same);
                    continue;
                }

                var table = _tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), each, StringComparison.OrdinalIgnoreCase));
                if (table == null)
                {
                    Problems.Add($"{what} {Called(part)}is for each row of \"{each}\", which is not a table of this game, so it was left out.");
                    continue;
                }

                if (!RowName.IsMatch(rowName) || (Expressions.Expression.IsEngineWord(rowName) && !rowName.Equals("row", StringComparison.OrdinalIgnoreCase)))
                {
                    Problems.Add($"{what} {Called(part)}calls its row \"{rowName}\": a row's name is one word (letters, digits " +
                                 "and _, starting with a letter) that is not a word formulas already have (game, me, this...), so \"row\" was used.");
                    rowName = "row";
                }

                // The copies of one part are one family: a rule's copies run as one group with Finish first, and
                // the checker counts them as the one part they were written as
                var family = $"each-{++_families}";
                var copies = 0;
                for (var row = 0; row < table.Rows.Count; row++)
                {
                    var copy = (JsonObject)part.DeepClone();
                    copy.Remove("each");
                    copy.Remove("as");
                    var scope = new Scope(table, row, rowName);
                    Fill(copy, scope);
                    if (scope.Empty)
                    {
                        Skipped.Add((what, Called(part).Trim(), table.Name, TableCells.RowLabel(table, row, _players, _teams)));
                        continue;
                    }

                    copies++;
                    copy["family"] = family;
                    made?.Invoke(copy, scope);
                    every?.Invoke(copy);
                    result.Add(copy);
                }

                if (copies == 0)
                    Problems.Add($"{what} {Called(part)}is for each row of {table.Name}, but was made for no row" +
                                 (table.Rows.Count == 0 ? ": the table has no rows." : ": every row leaves a cell it names empty."));
            }

            return result;
        }

        private static string Called(JsonObject part) =>
            (part["description"] ?? part["name"])?.ToString() is { Length: > 0 } name ? $"\"{name}\" " : "";

        private void Describe(JsonObject copy, string field, Scope scope)
        {
            var label = TableCells.RowLabel(scope.Table, scope.Row, _players, _teams);
            var text = copy[field]?.ToString();
            copy[field] = string.IsNullOrWhiteSpace(text) ? label : $"{text} ({label})";
        }

        private JsonArray Buttons(JsonArray buttons)
        {
            // Copies take new ids under every id the game uses, so nothing a rule names changes its meaning
            var next = Math.Min(-1, buttons.OfType<JsonObject>().Select(b => Int(b["id"]) ?? 0).DefaultIfEmpty(0).Min()) - 1;
            GameTable? table = null;
            var row = -1;
            return Parts(buttons, "Button", (copy, scope) =>
            {
                if (Int(copy["id"]) is not { } id) return;
                if (!_buttons.TryGetValue(id, out var copies) || !ReferenceEquals(table, scope.Table) || scope.Row <= row)
                    _buttons[id] = copies = (scope.Table, Enumerable.Repeat<int?>(null, scope.Table.Rows.Count).ToList());
                (table, row) = (scope.Table, scope.Row);
                var own = copies.Ids.All(i => i == null) ? id : next--;
                copies.Ids[scope.Row] = own;
                copy["id"] = own;
            }, fixedLists: true);
        }

        /// <summary>A rule's copy for a row is named for it and remembers it.</summary>
        private void NameRule(JsonObject rule, Scope scope)
        {
            Describe(rule, "description", scope);
            rule["rowLabel"] = TableCells.RowLabel(scope.Table, scope.Row, _players, _teams);
        }

        private JsonArray Rules(JsonArray rules, bool topLevel)
        {
            return Parts(rules, "Rule", (copy, scope) =>
            {
                NameRule(copy, scope);
                if (topLevel) Starters(copy, scope);
            }, rule =>
            {
                if (topLevel && rule["family"] == null) Starters(rule, null);
                if (rule["actions"] is JsonArray actions) rule["actions"] = Items(actions);
            });
        }

        /// <summary>
        /// v0.52: a rule's list: its "for each row" blocks opened out in place, one block per row in row order (each
        /// copy keeps its where, with the row put in), and the lists inside inner rules and blocks likewise.
        /// </summary>
        private JsonArray Items(JsonArray items) =>
            Parts(items, "A \"for each row\" block", (copy, scope) =>
            {
                // v0.53: the debugger shows each row's copy under a head saying which row it is
                var label = TableCells.RowLabel(scope.Table, scope.Row, _players, _teams);
                copy["rowLabel"] = label;
                copy["rowShown"] = $"For each row of {scope.Table.Name.Trim()}" +
                                   (scope.Name == "row" ? "" : $" as {scope.Name}") + $": {label}";
                // An inner rule in a row's block is named for that row, as a rule for each row is: "Takes the trick (South)"
                foreach (var item in (copy["actions"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
                    if (item["rule"] is JsonObject inner) NameRule(inner, scope);
            }, every: item =>
            {
                if (item["rule"] is JsonObject inner && inner["actions"] is JsonArray innerItems) inner["actions"] = Items(innerItems);
                else if (item["actions"] is JsonArray list) item["actions"] = Items(list);
            });

        /// <summary>
        /// A rule started by a "for each row" button: the copy for a row starts with that row's button; a rule
        /// written once (or for another table) starts with any of them.
        /// </summary>
        private void Starters(JsonObject rule, Scope? scope)
        {
            if (rule["triggers"] is not JsonArray triggers || _buttons.Count == 0) return;
            var result = new JsonArray();
            foreach (var trigger in triggers)
            {
                if (trigger is not JsonObject one || Int(one["id"]) is not { } id || !_buttons.TryGetValue(id, out var copies))
                {
                    result.Add(trigger?.DeepClone());
                    continue;
                }

                var ids = scope != null && ReferenceEquals(scope.Table, copies.Table)
                    ? new List<int?> { copies.Ids[scope.Row] }
                    : copies.Ids;
                foreach (var own in ids.Where(i => i != null))
                {
                    var copy = (JsonObject)one.DeepClone();
                    copy["id"] = own!.Value;
                    result.Add(copy);
                }
            }

            rule["triggers"] = result;
        }

        private static int? Int(JsonNode? node) =>
            node is JsonValue value && (value.TryGetValue<int>(out var number) || int.TryParse(value.ToString(), out number)) ? number : null;

        // ------------------------------------------------------------------ a row's values into a part

        private void Fill(JsonNode? node, Scope scope)
        {
            switch (node)
            {
                case JsonObject part:
                    foreach (var (key, value) in part.ToList())
                    {
                        if (key is "each" or "as") continue;
                        if (value is JsonValue text && text.TryGetValue<string>(out var written))
                        {
                            var filled = Text(written, scope, display: key is "description" or "name" or "key");
                            if (filled != written) part[key] = filled;
                        }
                        else if (!StartsAgain(value, scope))
                        {
                            Clash(value, scope);
                            Fill(value, scope);
                        }
                    }

                    break;

                case JsonArray list:
                    var items = list.ToList();
                    list.Clear();
                    var leftOut = false;
                    foreach (var item in items)
                    {
                        if (item is JsonValue text && text.TryGetValue<string>(out var written))
                        {
                            // A list of cells or players: the row's fixed values go in as numbers, and an empty
                            // cell adds nothing
                            if (Numbers(written, scope, out var empty) is { } numbers)
                                foreach (var number in numbers) list.Add(number);
                            else if (!empty) list.Add(Text(written, scope, display: false));
                            leftOut |= empty;
                            continue;
                        }

                        if (!StartsAgain(item, scope))
                        {
                            Clash(item, scope);
                            Fill(item, scope);
                        }
                        list.Add(item);
                    }

                    // A list left with nothing would mean "every cell" or "every player": the part is not made
                    if (leftOut && list.Count == 0) scope.Empty = true;
                    break;
            }
        }

        /// <summary>
        /// v0.52: a part for each row of another table inside this one, calling its row by the same name: where that
        /// name can only mean this (outer) row, say so once, so the writer names the rows to choose.
        /// </summary>
        private void Clash(JsonNode? node, Scope scope)
        {
            if (node is not JsonObject part || part["each"]?.ToString().Trim() is not { Length: > 0 } each) return;
            var inner = _tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), each, StringComparison.OrdinalIgnoreCase));
            var innerName = part["as"] is JsonValue v && v.TryGetValue<string>(out var called) && !string.IsNullOrWhiteSpace(called) ? called.Trim() : "row";
            if (inner == null || ReferenceEquals(inner, scope.Table) || !string.Equals(innerName, scope.Name, StringComparison.OrdinalIgnoreCase)) return;

            var outer = scope.Table.Name.Trim();
            var them = inner.Name.Trim();
            var where = $"{(_owner.Length > 0 ? _owner + ": " : "")}a \"for each row of {them}\" inside the one for each row of {outer}";
            var fix = $" Name the rows to choose (as {Suggest(them)} / as {Suggest(outer)}): {Suggest(them)}.X is a {them} row, {Suggest(outer)}.X a {outer} row.";
            foreach (var text in Texts(part))
            {
                var plain = Regex.Replace(text, "\"[^\"]*\"|'[^']*'", m => new string(' ', m.Length));
                foreach (Match chain in scope.Chain.Matches(plain))
                {
                    var written = chain.Value.Trim();
                    if (!chain.Groups["name"].Success)
                        Clashes.Add($"{where}: {written} there means the {outer} row, not the {them} row." + fix);
                    else if (ColumnOf(chain.Groups["name"].Value, scope) is { } column && inner.Column(column.Name.Trim()) != null)
                        Clashes.Add($"{where}: {written} there means the {outer} row's {column.Name.Trim()} (both tables have a column " +
                                    $"{column.Name.Trim()})." + fix);
                }
            }
        }

        /// <summary>A row name made from a table's name: Lanes gives lane, Seats seat.</summary>
        private static string Suggest(string table)
        {
            var word = Regex.Replace(table, @"[^\p{L}\p{N}_]", "");
            if (word.Length == 0 || !char.IsLetter(word[0])) return "it";
            word = char.ToLowerInvariant(word[0]) + word[1..];
            return word.Length > 3 && word.EndsWith('s') && !word.EndsWith("ss") ? word[..^1] : word;
        }

        /// <summary>Every text a part holds, its inner parts' too.</summary>
        private static IEnumerable<string> Texts(JsonNode? node) => node switch
        {
            JsonValue value when value.TryGetValue<string>(out var text) => new[] { text },
            JsonObject part => part.Where(p => p.Key is not ("each" or "as" or "description" or "name")).SelectMany(p => Texts(p.Value)),
            JsonArray list => list.SelectMany(Texts),
            _ => Enumerable.Empty<string>(),
        };

        /// <summary>
        /// A part written once (no "each"): its lists of fixed numbers may name a whole column of fixed cells
        /// ("visibleTo": ["game.Player"]), which is put in as the numbers it stands for.
        /// </summary>
        private void Whole(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject part:
                    foreach (var (_, value) in part.ToList())
                        if (value is JsonObject or JsonArray)
                            Whole(value);
                    break;

                case JsonArray list:
                    var items = list.ToList();
                    if (!items.Any(i => i is JsonValue v && v.TryGetValue<string>(out var t) && WholeColumn.IsMatch(t)))
                    {
                        foreach (var item in items) Whole(item);
                        break;
                    }

                    list.Clear();
                    foreach (var item in items)
                    {
                        if (item is JsonValue text && text.TryGetValue<string>(out var written) && Numbers(written, null, out _) is { } numbers)
                            foreach (var number in numbers) list.Add(number);
                        else
                        {
                            Whole(item);
                            list.Add(item);
                        }
                    }

                    break;
            }
        }

        /// <summary>
        /// A nested part for each row of the same table that calls its row by the same name: that name means its own
        /// rows there. (v0.52: under another name, the outer row is still put in inside it.)
        /// </summary>
        private static bool StartsAgain(JsonNode? node, Scope scope) =>
            node is JsonObject part && part["each"]?.ToString().Trim() is { Length: > 0 } each &&
            string.Equals(each, scope.Table.Name.Trim(), StringComparison.OrdinalIgnoreCase) &&
            string.Equals(part["as"] is JsonValue v && v.TryGetValue<string>(out var called) && !string.IsNullOrWhiteSpace(called)
                ? called.Trim() : "row", scope.Name, StringComparison.OrdinalIgnoreCase);

        private static TableColumn? ColumnOf(string name, Scope scope) => scope.Table.Column(name.Trim());

        /// <summary>The row row.next(2)... means: this one, moved by each step, going round.</summary>
        private static int RowOf(string steps, Scope scope)
        {
            var count = scope.Table.Rows.Count;
            var row = scope.Row;
            foreach (Match step in Step.Matches(steps))
            {
                var by = step.Groups[2].Success ? int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                row += step.Groups[1].Value.Equals("next", StringComparison.OrdinalIgnoreCase) ? by : -by;
            }

            return count == 0 ? 0 : (row % count + count) % count;
        }

        /// <summary>
        /// A list entry that is exactly one column with fixed cells, players or a team: their numbers. This row's
        /// (row.Hand, row.next.Hand) in a part written for each row; every row's (tables.Seats.Hand). Null: not
        /// that, or a cell that is worked out.
        /// </summary>
        private List<int>? Numbers(string written, Scope? scope, out bool empty)
        {
            empty = false;
            if (WholeColumn.Match(written) is { Success: true } whole)
            {
                if (_tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), whole.Groups["table"].Value, StringComparison.OrdinalIgnoreCase)) is not { } table ||
                    table.Column(whole.Groups["name"].Value) is not { } found)
                    return null;
                var numbers = new List<int>();
                for (var r = 0; r < table.Rows.Count; r++)
                {
                    if (table.CellText(r, found) is not { } one) continue; // an empty cell adds nothing
                    if (TableCells.FixedNumbers(found, one, _players, _teams) is not { } fixedNumbers) return null;
                    numbers.AddRange(fixedNumbers);
                }

                return numbers.Distinct().ToList();
            }

            if (scope == null || scope.Chain.Match(written.Trim()) is not { Success: true } chain || chain.Length != written.Trim().Length ||
                !chain.Groups["name"].Success || ColumnOf(chain.Groups["name"].Value, scope) is not { } column)
                return null;
            var cell = scope.Table.CellText(RowOf(chain.Groups["steps"].Value, scope), column);
            if (cell == null)
            {
                empty = true;
                return null;
            }

            return TableCells.FixedNumbers(column, cell, _players, _teams);
        }

        /// <summary>
        /// A text with this row's values where it says "row": in a formula everywhere outside quotes, in a text with
        /// {...} parts (a message) and in a description or a name only inside them.
        /// </summary>
        private string Text(string written, Scope scope, bool display)
        {
            if (written.IndexOf(scope.Name, StringComparison.OrdinalIgnoreCase) < 0) return written;
            if (!display && written.IndexOf('{') < 0) return Formula(written, scope);
            return Regex.Replace(written, @"\{([^{}]*)\}", part =>
            {
                var inside = part.Groups[1].Value;
                // {row.Player} in a description: the cell as people read it
                if (display && scope.Chain.Match(inside.Trim()) is { Success: true } chain && chain.Length == inside.Trim().Length &&
                    chain.Groups["name"].Success && ColumnOf(chain.Groups["name"].Value, scope) is { } column)
                {
                    var cell = scope.Table.CellText(RowOf(chain.Groups["steps"].Value, scope), column);
                    if (cell == null) scope.Empty = true;
                    return TableCells.Display(column, cell, _players, _teams);
                }

                return "{" + Formula(inside, scope) + "}";
            });
        }

        /// <summary>The formula being opened (for saying once which of its row.X names no column).</summary>
        private string _formula = "";
        private string? _notAColumn;

        /// <summary>
        /// v0.50 (PO finding 18): row.X where the part's table has no column X: said once, with the table, and what a
        /// word a cell has (top, cards) comes after.
        /// </summary>
        private void NotAColumn(string name, Scope scope)
        {
            if (_notAColumn != null) return;
            var table = scope.Table.Name.Trim();
            var cell = scope.Table.Columns.FirstOrDefault(c => c.Kind is ColumnTypeEnum.Cell or ColumnTypeEnum.Cells);
            var lower = name.ToLowerInvariant();
            var hint = lower is "top" or "cards" && cell != null ? $" {name} comes after a cell, e.g. {scope.Name}.{cell.Name.Trim()}.{name}."
                : lower is "first" or "last" or "count" ? $" {name} comes after a list, e.g. tables.{table}.{name}." : "";
            _notAColumn = $"Formula \"{_formula}\", written for each row of {table}: {table} has no column {name}." + hint +
                          $" Its columns: {string.Join(", ", scope.Table.Columns.Select(c => c.Name.Trim()))}.";
        }

        /// <summary>A formula with every row.X of this table put in (outside quotes); a row.X of another table is left.</summary>
        private string Formula(string formula, Scope scope)
        {
            _formula = formula;
            _notAColumn = null;
            var result = new StringBuilder();
            var i = 0;
            while (i < formula.Length)
            {
                var quote = formula.IndexOfAny(new[] { '"', '\'' }, i);
                var plainEnd = quote < 0 ? formula.Length : quote;
                result.Append(scope.Chain.Replace(formula[i..plainEnd], chain => Put(chain, scope) ?? chain.Value));
                if (quote < 0) break;
                var close = formula.IndexOf(formula[quote], quote + 1);
                var end = close < 0 ? formula.Length : close + 1;
                result.Append(formula, quote, end - quote);
                i = end;
            }

            // Each row's copy of it too: the checker knows it was said once (PO finding 18b)
            if (_notAColumn != null)
            {
                if (!NotColumns.TryGetValue(_notAColumn, out var copies)) NotColumns[_notAColumn] = copies = new();
                copies.Add(result.ToString());
            }
            return result.ToString();
        }

        /// <summary>What one row chain becomes for this row (null: it is not about this table's columns, leave it).</summary>
        private string? Put(Match chain, Scope scope)
        {
            var row = RowOf(chain.Groups["steps"].Value, scope);
            var at = $"tables.{scope.Table.Name.Trim()}.at({row.ToString(CultureInfo.InvariantCulture)})";
            if (!chain.Groups["name"].Success) return at; // the row itself (row.next): a row value
            if (ColumnOf(chain.Groups["name"].Value, scope) is not { } column)
            {
                NotAColumn(chain.Groups["name"].Value.Trim(), scope);
                return null;
            }
            var cell = scope.Table.CellText(row, column);
            if (cell == null)
            {
                scope.Empty = true;
                return "";
            }

            return TableCells.FormulaText(column, cell, _players, _teams) ?? $"{at}.{column.Name.Trim()}";
        }
    }
}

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
/// Inside such a part a column's name stands for this row's cell:
/// - [Hand], [Seats.Hand]: this row's cell. A fixed cell is put in as its value ("43", "South"), so it also works
///   where only a number is taken (Card Moved's cells, a permission line's cells and players); a cell to work out
///   (a variable, a formula), text and choices become a reference to the row ([Seats.Power:South]).
/// - [Hand:+1], [Hand:-1]: the cell of the row that many further, going round.
/// - [Hand:all]: every row's, as [Hand] means outside such a part (left for the formula to read).
/// - after a colon: [Strength:Spot] is the Strength of the card at this row's Spot, [Score:Player] this row's
///   player's Score.
/// A part whose row leaves a cell it names empty is not made for that row (in a list of cells or players an
/// empty cell only adds nothing, unless the list is then left empty). A nested part for each row of the same
/// table starts again with its own rows.
///
/// With or without "each", a list that takes fixed numbers only (who sees a button, where a pick is from, a
/// permission line's players, teams and cells) may name a whole column of fixed cells: "visibleTo": ["[Player]"]
/// is every row's player. That too is put in here, as the numbers it stands for.
/// </summary>
public static class TableOpening
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly Regex Offset = new(@"^[+-]\d+$");

    /// <summary>Whether the game has anything to open (a game without tables is never touched).</summary>
    public static bool Uses(CreateGame game)
    {
        if (game.Tables is { Count: > 0 }) return true;
        bool Rule(Rule rule) => rule.Each != null || (rule.Actions ?? new()).Any(a => a.Each != null) || (rule.Rules ?? new()).Any(Rule);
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
        var notes = opening.Skipped
            .GroupBy(s => (s.What, s.Part, s.Table))
            .Select(g => $"{g.Key.What} {(g.Key.Part.Length > 0 ? g.Key.Part + " " : "")}is for each row of {g.Key.Table}, but was not made for " +
                         $"{string.Join(", ", g.Select(s => s.Row).Distinct())}: a cell it names is empty in " +
                         $"{(g.Select(s => s.Row).Distinct().Count() == 1 ? "that row" : "those rows")}. Fine if that is meant; otherwise fill the cell in.")
            .ToList();
        return (node.Deserialize<CreateGame>(Web) ?? game, opening.Problems, notes);
    }

    /// <summary>Opens a game file in place; returns what could not be opened.</summary>
    public static List<string> Open(JsonObject game)
    {
        var opening = new Opening(game);
        opening.Run();
        return opening.Problems;
    }

    /// <summary>One row of one table, while a part is written for it.</summary>
    private sealed class Scope(GameTable table, int row)
    {
        public GameTable Table { get; } = table;
        public int Row { get; } = row;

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

                var each = part["each"] is JsonValue value && value.TryGetValue<string>(out var name) ? name?.Trim() : null;
                if (string.IsNullOrEmpty(each))
                {
                    var same = (JsonObject)part.DeepClone();
                    same.Remove("each");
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

                // The copies of one part are one family: a rule's copies run as one group with Finish first, and
                // the checker counts them as the one part they were written as
                var family = $"each-{++_families}";
                var copies = 0;
                for (var row = 0; row < table.Rows.Count; row++)
                {
                    var copy = (JsonObject)part.DeepClone();
                    copy.Remove("each");
                    var scope = new Scope(table, row);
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

        private JsonArray Rules(JsonArray rules, bool topLevel)
        {
            return Parts(rules, "Rule", (copy, scope) =>
            {
                Describe(copy, "description", scope);
                if (topLevel) Starters(copy, scope);
            }, rule =>
            {
                if (topLevel && rule["family"] == null) Starters(rule, null);
                if (rule["actions"] is JsonArray actions) rule["actions"] = Parts(actions, "A step");
                if (rule["rules"] is JsonArray inner) rule["rules"] = Rules(inner, topLevel: false);
            });
        }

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
                        if (key == "each") continue;
                        if (value is JsonValue text && text.TryGetValue<string>(out var written))
                        {
                            var filled = Text(written, scope, display: key is "description" or "name");
                            if (filled != written) part[key] = filled;
                        }
                        else if (!StartsAgain(value, scope)) Fill(value, scope);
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

                        if (!StartsAgain(item, scope)) Fill(item, scope);
                        list.Add(item);
                    }

                    // A list left with nothing would mean "every cell" or "every player": the part is not made
                    if (leftOut && list.Count == 0) scope.Empty = true;
                    break;
            }
        }

        /// <summary>
        /// A part written once (no "each"): its lists of fixed numbers may name a whole column of fixed cells
        /// ("visibleTo": ["[Player]"]), which is put in as the numbers it stands for.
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
                    if (!items.Any(i => i is JsonValue v && v.TryGetValue<string>(out var t) && t.Contains('[')))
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

        /// <summary>The column a name means anywhere in the game: "Seats.Hand", or "Hand" when one table has it.</summary>
        private (GameTable Table, TableColumn Column)? Anywhere(string name)
        {
            name = name.Trim();
            var dot = name.IndexOf('.');
            if (dot > 0 && _tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), name[..dot].Trim(), StringComparison.OrdinalIgnoreCase)) is { } named)
                return named.Column(name[(dot + 1)..]) is { } column ? (named, column) : null;
            var found = _tables.Where(t => t.Column(name) != null).ToList();
            return found.Count == 1 ? (found[0], found[0].Column(name)!) : null;
        }

        /// <summary>A nested part for each row of the same table: its column names mean its own rows.</summary>
        private static bool StartsAgain(JsonNode? node, Scope scope) =>
            node is JsonObject part && part["each"]?.ToString().Trim() is { Length: > 0 } each &&
            string.Equals(each, scope.Table.Name.Trim(), StringComparison.OrdinalIgnoreCase);

        private TableColumn? ColumnOf(string name, Scope scope)
        {
            name = name.Trim();
            var dot = name.IndexOf('.');
            if (dot > 0 && string.Equals(name[..dot].Trim(), scope.Table.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                return scope.Table.Column(name[(dot + 1)..]);
            return scope.Table.Column(name);
        }

        /// <summary>The row a reference means: this one, or the one so many further ("+1"); null: a row named otherwise.</summary>
        private static int? RowOf(string? owner, Scope scope)
        {
            if (owner == null) return scope.Row;
            if (!Offset.IsMatch(owner.Trim()) || scope.Table.Rows.Count == 0) return null;
            var count = scope.Table.Rows.Count;
            var step = int.Parse(owner.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) % count;
            return ((scope.Row + step) % count + count) % count;
        }

        /// <summary>
        /// A list entry that is exactly one column with fixed cells, players or a team: their numbers. This row's
        /// ([Hand], [Hand:+1]) in a part written for each row; every row's ([Hand:all], and [Hand] outside such a
        /// part, or of another table). Null: not that, or a cell that is worked out.
        /// </summary>
        private List<int>? Numbers(string written, Scope? scope, out bool empty)
        {
            empty = false;
            var text = written.Trim();
            if (!text.StartsWith('[') || !text.EndsWith(']') || text.IndexOf(']') != text.Length - 1) return null;
            var (name, owner) = Split(text[1..^1]);
            var all = string.Equals(owner, "all", StringComparison.OrdinalIgnoreCase);
            if (scope == null || ColumnOf(name, scope) == null || all)
            {
                if (owner != null && !all) return null;
                var whole = scope != null && ColumnOf(name, scope) is { } own ? (scope.Table, own) : Anywhere(name);
                if (whole is not { } found) return null;
                var numbers = new List<int>();
                for (var r = 0; r < found.Table.Rows.Count; r++)
                {
                    if (found.Table.CellText(r, found.Column) is not { } one) continue; // an empty cell adds nothing
                    if (TableCells.FixedNumbers(found.Column, one, _players, _teams) is not { } fixedNumbers) return null;
                    numbers.AddRange(fixedNumbers);
                }

                return numbers.Distinct().ToList();
            }

            if (ColumnOf(name, scope) is not { } column || RowOf(owner, scope) is not { } row) return null;
            var cell = scope.Table.CellText(row, column);
            if (cell == null)
            {
                empty = true;
                return null;
            }

            return TableCells.FixedNumbers(column, cell, _players, _teams);
        }

        private static (string Name, string? Owner) Split(string reference)
        {
            var colon = reference.IndexOf(':');
            return colon < 0 ? (reference.Trim(), null) : (reference[..colon].Trim(), reference[(colon + 1)..].Trim());
        }

        /// <summary>A text with this row's values where it names a column of the table.</summary>
        private string Text(string written, Scope scope, bool display)
        {
            if (written.IndexOf('[') < 0) return written;
            var result = new StringBuilder();
            var i = 0;
            while (i < written.Length)
            {
                var open = written.IndexOf('[', i);
                var close = open < 0 ? -1 : written.IndexOf(']', open);
                if (close < 0)
                {
                    result.Append(written, i, written.Length - i);
                    break;
                }

                result.Append(written, i, open - i);
                result.Append(Reference(written[(open + 1)..close], scope, display) ?? written[open..(close + 1)]);
                i = close + 1;
            }

            return result.ToString();
        }

        /// <summary>What a [reference] becomes for this row (null: it is not about the table, leave it).</summary>
        private string? Reference(string reference, Scope scope, bool display)
        {
            var (name, owner) = Split(reference);
            if (ColumnOf(name, scope) is { } column)
            {
                if (RowOf(owner, scope) is not { } row) return null; // [Hand:me], [Hand:South]: a row named outright
                var cell = scope.Table.CellText(row, column);
                if (cell == null)
                {
                    scope.Empty = true;
                    return "";
                }

                if (display) return TableCells.Display(column, cell, _players, _teams);
                return TableCells.FixedText(column, cell, _players, _teams) ?? $"[{RowReference(scope.Table, column, row)}]";
            }

            // After the colon: [Strength:Spot], [Score:Player], [Strength:Spot:+1]
            if (owner == null) return null;
            var (ownerName, ownerRow) = Split(owner);
            if (ColumnOf(ownerName, scope) is not { } named || RowOf(ownerRow, scope) is not { } at) return null;
            var value = scope.Table.CellText(at, named);
            if (value == null)
            {
                scope.Empty = true;
                return "";
            }

            if (display) return $"[{name}:{TableCells.Display(named, value, _players, _teams)}]";
            var written = named.IsList ? null : TableCells.FixedText(named, value, _players, _teams);
            return $"[{name}:{written ?? RowReference(scope.Table, named, at)}]";
        }

        private string RowReference(GameTable table, TableColumn column, int row) =>
            $"{table.Name.Trim()}.{column.Name.Trim()}:{TableCells.RowTag(table, row, _players, _teams)}";
    }
}

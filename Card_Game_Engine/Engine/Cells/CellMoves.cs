using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>What moving cells gave. With <see cref="Problems"/> the game is not changed (<see cref="Game"/> is null).</summary>
/// <param name="Game">The game with its cells moved and every mention of them following.</param>
/// <param name="Problems">Why the move can't be made (a cell named by a rule would fall off the board...).</param>
/// <param name="Unsure">Places that work a cell number out or compare cells by order: for a person to check.</param>
/// <param name="Places">Every cell that is still on the board: its old number and its new one.</param>
public sealed record CellMoveResult(JsonObject? Game, List<string> Problems, List<string> Unsure, Dictionary<int, int> Places);

/// <summary>
/// Moves cells on the board (v0.43). A cell's number is its place (row x width + column), so when a cell moves,
/// everything in the game that names it by number is given the new number: the grid, merged areas, the deck's
/// start, rule settings, formulas, buttons, picks, permission lines, variables and tests. The engine and saved
/// games know nothing of this: it is a change to the game file, made while it is edited.
///
/// One list says it all: for each cell that moves, its new number. Everything in the list moves at once, so
/// - a move to an empty square is { a: x },
/// - a swap is { a: b, b: a },
/// - a shift is { 1: 2, 2: 3, 3: 4, 4: 1 },
/// - using a cell in place of another is { a: b }: b's own settings go, and what named b now means the cell that
///   sits there.
/// A new width or height moves no cell: each keeps its row and column (its number changes with the width).
///
/// Works on the JSON itself, so nothing a game file holds is lost or reordered.
/// </summary>
public static class CellMoves
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private sealed class NoPlace(string message) : Exception(message);

    /// <param name="game">A game file. It is not changed: the result holds a copy.</param>
    /// <param name="moves">Old number to new number (on the new board) for the cells that move.</param>
    public static CellMoveResult Apply(JsonObject game, IReadOnlyDictionary<int, int> moves, int? width = null, int? height = null)
    {
        var problems = new List<string>();
        var unsure = new List<string>();
        game = (JsonObject)game.DeepClone();

        var oldWidth = Int(game["width"]) ?? 0;
        var oldHeight = Int(game["height"]) ?? 0;
        var newWidth = width ?? oldWidth;
        var newHeight = height ?? oldHeight;
        if (oldWidth < 1 || oldHeight < 1 || newWidth < 1 || newHeight < 1)
            return new(null, new() { "The board needs a width and a height of at least 1." }, unsure, new());

        // ---- the board as it is
        var entries = new Dictionary<int, JsonObject>();
        foreach (var (key, value) in game["grid"] as JsonObject ?? new JsonObject())
            if (int.TryParse(key, out var id) && value is JsonObject entry && id >= 0 && id < oldWidth * oldHeight)
                entries[id] = entry;

        var spans = new Dictionary<int, (int Rows, int Columns)>();
        var covered = new HashSet<int>();
        foreach (var (id, entry) in entries)
        {
            if (Int(entry["mergeTo"]) is not { } last || last <= id || last >= oldWidth * oldHeight) continue;
            var (rows, columns) = (last / oldWidth - id / oldWidth + 1, last % oldWidth - id % oldWidth + 1);
            if (rows < 1 || columns < 1) continue;
            spans[id] = (rows, columns);
            foreach (var square in Squares(id, rows, columns, oldWidth))
                if (square != id)
                    covered.Add(square);
        }

        bool IsCell(int id) => id >= 0 && id < oldWidth * oldHeight && !covered.Contains(id) && !IsUnused(entries.GetValueOrDefault(id));
        string Called(int id) => entries.GetValueOrDefault(id)?["label"]?.ToString() is { Length: > 0 } label ? $"cell {id} ({label})" : $"cell {id}";

        int? SameSpot(int id)
        {
            var (row, column) = (id / oldWidth, id % oldWidth);
            return row < newHeight && column < newWidth ? row * newWidth + column : null;
        }

        // ---- where every cell goes
        foreach (var (from, to) in moves)
        {
            if (!IsCell(from)) problems.Add($"Cell {from} is not a cell of this board, so it can't be moved.");
            if (to < 0 || to >= newWidth * newHeight) problems.Add($"{Called(from)} can't move to {to}: the board ends at {newWidth * newHeight - 1}.");
        }

        foreach (var twice in moves.GroupBy(m => m.Value).Where(g => g.Count() > 1))
            problems.Add($"Two cells can't move to square {twice.Key}: {string.Join(" and ", twice.Select(m => Called(m.Key)))}.");
        if (problems.Count > 0) return new(null, problems, unsure, new());

        // Every cell that stays on the board: old number, new number. The cells that move go first, then the cells
        // with settings, then the plain ones (a square with no settings): each takes its square only if it is free.
        // So a cell that stays where another one moves to is replaced by it, and one past the new edge is dropped.
        var places = new Dictionary<int, int>();
        var grid = new SortedDictionary<int, JsonObject>();
        var areas = new Dictionary<int, int>(); // square: the cell that is there now, or whose area covers it
        var order = moves.Keys
            .Concat(Enumerable.Range(0, oldWidth * oldHeight).Where(id => IsCell(id) && !moves.ContainsKey(id))
                .OrderBy(id => !entries.ContainsKey(id)))
            .ToList();
        foreach (var from in order)
        {
            var isMove = moves.TryGetValue(from, out var to);
            if (!isMove)
            {
                if (SameSpot(from) is not { } spot) continue;
                to = spot;
            }

            var (rows, columns) = spans.GetValueOrDefault(from, (1, 1));
            var fits = to / newWidth + rows <= newHeight && to % newWidth + columns <= newWidth;
            var squares = fits ? Squares(to, rows, columns, newWidth).ToList() : new();
            var inTheWay = squares.Where(areas.ContainsKey).Select(square => areas[square]).Distinct().ToList();
            if (!isMove && (inTheWay.Count > 0 || !fits) && (areas.ContainsKey(to) || !entries.ContainsKey(from)))
                continue; // its square is taken (replaced), or a plain cell under another's area
            if (!fits)
            {
                problems.Add($"{Called(from)} covers {rows} x {columns} squares and does not fit on the board at square {to}.");
                continue;
            }

            foreach (var other in inTheWay) problems.Add($"{Called(from)} and {Called(other)} would overlap.");
            foreach (var square in squares) areas[square] = from;
            places[from] = to;

            if (entries.GetValueOrDefault(from) is not { } entry) continue; // a plain cell has no settings to carry
            var moved = (JsonObject)entry.DeepClone();
            moved["id"] = to;
            if (spans.ContainsKey(from)) moved["mergeTo"] = to + (rows - 1) * newWidth + columns - 1;
            grid[to] = moved;
        }

        // A square a cell left, and a square that was Not used, is Not used (unless a cell or an area is there now)
        var empty = moves.Keys.Concat(entries.Where(e => IsUnused(e.Value)).Select(e => e.Key))
            .Select(SameSpot).OfType<int>().Where(square => !areas.ContainsKey(square));
        foreach (var square in empty)
            grid[square] = new JsonObject
            {
                ["id"] = square, ["visibility"] = 3, ["visibleTo"] = new JsonArray(), ["visibleToTeams"] = new JsonArray(),
                ["unused"] = true,
            };

        // ---- every mention
        int NewNumber(int id)
        {
            if (id < 0 || id >= oldWidth * oldHeight) throw new NoPlace($"names cell {id}, which is not on the board");
            if (moves.TryGetValue(id, out var to)) return to;
            return SameSpot(id) ?? throw new NoPlace($"names {Called(id)}, which would fall off the board");
        }

        new Mentions(game, NewNumber, problems, unsure).Walk();
        if (problems.Count > 0) return new(null, problems.Distinct().ToList(), unsure, new());

        var newGrid = new JsonObject();
        foreach (var (id, entry) in grid) newGrid[id.ToString(CultureInfo.InvariantCulture)] = entry;
        game["grid"] = newGrid;
        game["width"] = newWidth;
        game["height"] = newHeight;
        return new(game, problems, unsure.Distinct().ToList(), places);
    }

    /// <summary>
    /// Where each cell is named, by cell number: "Rule 3 (Deal): Move Cards, To Positions". For showing how much
    /// hangs on a cell before it is removed.
    /// </summary>
    public static Dictionary<int, List<string>> Uses(JsonObject game) =>
        UsesAt(game).ToDictionary(u => u.Key, u => u.Value.Select(p => p.Where).Distinct().ToList());

    /// <summary>Where each cell is named, by cell number, in words and as a place in the game file (v0.48).</summary>
    public static Dictionary<int, List<Names.NamePlace>> UsesAt(JsonObject game)
    {
        var uses = new Dictionary<int, List<Names.NamePlace>>();
        Mentions? mentions = null;
        mentions = new Mentions((JsonObject)game.DeepClone(), id =>
        {
            if (!uses.TryGetValue(id, out var list)) uses[id] = list = new();
            if (!list.Any(p => p.Pointer == mentions!.Pointer)) list.Add(new Names.NamePlace(mentions!.Where, mentions.Pointer));
            return id;
        }, new(), new());
        mentions.Walk();
        return uses;
    }

    /// <summary>
    /// The moves that turn one board into another, found by the cells' labels: a cell whose label is on both
    /// boards once, at another number. For a game written apart from its base (a script, an AI) that kept the labels.
    /// </summary>
    public static Dictionary<int, int> ByLabel(JsonObject game, JsonObject other)
    {
        static Dictionary<string, List<int>> Labels(JsonObject from) =>
            (from["grid"] as JsonObject ?? new JsonObject())
            .Where(e => e.Value is JsonObject cell && !IsUnused(cell) && Text(cell["label"]) is { Length: > 0 } && int.TryParse(e.Key, out _))
            .GroupBy(e => Text(e.Value!["label"])!)
            .ToDictionary(g => g.Key, g => g.Select(e => int.Parse(e.Key, CultureInfo.InvariantCulture)).ToList());

        var theirs = Labels(other);
        return Labels(game)
            .Where(l => l.Value.Count == 1 && theirs.GetValueOrDefault(l.Key) is { Count: 1 } there && there[0] != l.Value[0])
            .ToDictionary(l => l.Value[0], l => theirs[l.Key][0]);
    }

    private static bool IsUnused(JsonObject? entry) => entry?["unused"] is JsonValue value && value.GetValueKind() == JsonValueKind.True;

    private static IEnumerable<int> Squares(int first, int rows, int columns, int width)
    {
        for (var row = 0; row < rows; row++)
        for (var column = 0; column < columns; column++)
            yield return first + row * width + column;
    }

    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>
    /// Every place a game names a cell, each given the number <c>newNumber</c> answers. The places come from
    /// <see cref="Names.GameWalker"/>; a formula function that takes a cell says so in Expression's Call.TakesCellAt.
    /// </summary>
    private sealed class Mentions : Names.GameWalker
    {
        private readonly Func<int, int> _newNumber;
        private readonly List<string> _problems, _unsure;
        private readonly FormulaCells _formulas;

        public Mentions(JsonObject game, Func<int, int> newNumber, List<string> problems, List<string> unsure) : base(game)
        {
            (_newNumber, _problems, _unsure) = (newNumber, problems, unsure);
            var notCards = VariableList.Where(v => v.Scope != VariableScopeEnum.Card).Select(v => v.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var cells = VariableList.Where(v => v.Type == VariableTypeEnum.Cell).Select(v => v.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            // A table's column (v0.45): the number after its colon names a row ([Reward:3]), not a cell, unless
            // the table's rows are found by a cell; a column of cells stands where a cell goes, like a Cell variable
            foreach (var table in TableList)
            foreach (var column in table.Columns)
            foreach (var name in new[] { column.Name.Trim(), $"{table.Name.Trim()}.{column.Name.Trim()}" })
            {
                if (table.KeyColumn?.Kind is not (Tables.ColumnTypeEnum.Cell or Tables.ColumnTypeEnum.Cells)) notCards.Add(name);
                if (column.Kind is Tables.ColumnTypeEnum.Cell or Tables.ColumnTypeEnum.Cells) cells.Add(name);
            }

            _formulas = new FormulaCells
            {
                Names = FormulaNames,
                ReadsACard = name => !notCards.Contains(name),
                HoldsACell = cells.Contains,
                NewNumber = newNumber,
            };
        }

        // ---- the kinds of value

        private int Moved(int cell)
        {
            try
            {
                return _newNumber(cell);
            }
            catch (NoPlace e)
            {
                _problems.Add($"{Where} {e.Message}.");
                return cell;
            }
        }

        /// <summary>One cell, as a number.</summary>
        protected override void Number(JsonObject holder, string key)
        {
            if (Int(holder[key]) is { } cell) holder[key] = Moved(cell);
        }

        /// <summary>A list of cells, as numbers.</summary>
        protected override void Numbers(JsonObject holder, string key)
        {
            if (holder[key] is not JsonArray list) return;
            for (var i = 0; i < list.Count; i++)
            {
                if (Int(list[i]) is { } cell) list[i] = Moved(cell);
                else if (Text(list[i]) is { Length: > 0 } written)
                {
                    // A part that is worked out (v0.45: "[Hand:me]", "from([Played])"): the cells its formula names
                    var part = new JsonObject { ["value"] = written };
                    Cells(part, "value");
                    list[i] = part["value"]?.DeepClone();
                }
            }
        }

        /// <summary>A cells setting: numbers, or formulas that give a cell, with commas between ("23, 2", "[Taken]").</summary>
        protected override void Cells(JsonObject holder, string key)
        {
            if (Int(holder[key]) is { } single)
            {
                holder[key] = Moved(single);
                return;
            }

            if (Text(holder[key]) is not { Length: > 0 } text) return;
            var result = new StringBuilder();
            var (depth, start) = (0, 0);
            for (var i = 0; i <= text.Length; i++)
            {
                var c = i < text.Length ? text[i] : ',';
                if (c is '(' or '[') depth++;
                else if (c is ')' or ']') depth--;
                if (c != ',' || (depth > 0 && i < text.Length)) continue;

                var part = text[start..i];
                var trimmed = part.Trim();
                var moved = int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var cell)
                    ? Moved(cell).ToString(CultureInfo.InvariantCulture)
                    : InFormula(trimmed, isCell: true);
                result.Append(trimmed.Length == 0 ? part : part.Replace(trimmed, moved));
                if (i < text.Length) result.Append(',');
                start = i + 1;
            }

            holder[key] = result.ToString();
        }

        /// <summary>A formula, or a plain value that names no cell (a count, a name).</summary>
        protected override void Formula(JsonObject holder, string key)
        {
            if (Text(holder[key]) is { } text && Expression.LooksLikeFormula(text)) holder[key] = InFormula(text, isCell: false);
        }

        /// <summary>A text whose {...} parts are formulas.</summary>
        protected override void Message(JsonObject holder, string key)
        {
            if (Text(holder[key]) is not { } text || !text.Contains('{')) return;
            holder[key] = System.Text.RegularExpressions.Regex.Replace(text, @"\{([^{}]*)\}",
                m => "{" + InFormula(m.Groups[1].Value, isCell: false) + "}");
        }

        private string InFormula(string text, bool isCell)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            var unsure = new List<string>();
            try
            {
                var moved = Expression.MoveCells(text, _formulas, isCell, unsure);
                _unsure.AddRange(unsure.Select(line => $"{Where}: {line}."));
                return moved;
            }
            catch (NoPlace e)
            {
                _problems.Add($"{Where} {e.Message}.");
            }
            catch (ExpressionException)
            {
                // Not a formula the engine can read: the checker says so; here it names no cell
            }

            return text;
        }
    }
}

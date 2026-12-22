using System.Text.Json.Nodes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>One change a person makes to the board on the Board page (v0.54).</summary>
public sealed class BoardChange
{
    /// <summary>"move", "replace", "resize", "merge", "split", "insertRow", "insertColumn", "removeRow", "removeColumn".</summary>
    public string Kind { get; set; } = "";

    /// <summary>The cell it is about (move, replace, resize, split).</summary>
    public int Cell { get; set; }

    /// <summary>move, replace: the square its top left corner goes to. insert / remove: the row or column (from 0).</summary>
    public int To { get; set; }

    /// <summary>resize, merge: the two corners of the squares it covers then.</summary>
    public int First { get; set; }
    public int Last { get; set; }
}

/// <summary>What a change came to: the game, a line for the person, and the cell to have selected (its new number).</summary>
/// <param name="Took">move: the cell it changed places with, so the person may let it take that one's place instead (its number now).</param>
public sealed record BoardEditResult(CellMoveResult Result, string Said, int? Selected, int? Took = null);

/// <summary>
/// The Board page's changes (v0.54): moving, resizing, merging and splitting cells, and putting rows and columns in or
/// taking them out. It plans what every square becomes; <see cref="CellMoves"/> does it, with every place that names a cell.
///
/// One rule holds for all of them: squares trade places and nothing appears or disappears by itself. The empty squares a
/// moved cell lands on go to where it was, so a square that was Not used stays Not used and a plain one stays plain.
/// </summary>
public static class BoardEdit
{
    private readonly record struct Rect(int Row, int Column, int Rows, int Columns)
    {
        public int EndRow => Row + Rows;
        public int EndColumn => Column + Columns;
        public bool Meets(Rect o) => Row < o.EndRow && o.Row < EndRow && Column < o.EndColumn && o.Column < EndColumn;
        public bool Holds(Rect o) => Row <= o.Row && Column <= o.Column && EndRow >= o.EndRow && EndColumn >= o.EndColumn;

        public Rect With(Rect o)
        {
            var (row, column) = (Math.Min(Row, o.Row), Math.Min(Column, o.Column));
            return new(row, column, Math.Max(EndRow, o.EndRow) - row, Math.Max(EndColumn, o.EndColumn) - column);
        }

        public IEnumerable<(int Row, int Column)> Squares()
        {
            for (var r = Row; r < EndRow; r++)
            for (var c = Column; c < EndColumn; c++)
                yield return (r, c);
        }

        public Rect Turned => new(Column, Row, Columns, Rows);
    }

    private sealed class Board
    {
        public required int Width { get; init; }
        public required int Height { get; init; }

        /// <summary>The cells that are something: they have settings, a rule names them, or the deck starts there.</summary>
        public required Dictionary<int, Rect> Cells { get; init; }

        /// <summary>Squares marked Not used.</summary>
        public required HashSet<int> Unused { get; init; }
        public required Func<int, string> Called { get; init; }

        public int Id((int Row, int Column) at) => at.Row * Width + at.Column;
        public int Id(Rect at) => at.Row * Width + at.Column;
        public Rect Square(int id) => new(id / Width, id % Width, 1, 1);
        public Rect At(int id) => Cells.TryGetValue(id, out var at) ? at : Square(id);

        /// <summary>The cell a square belongs to (the square itself when it is empty).</summary>
        public int Owner(int square)
        {
            var at = Square(square);
            foreach (var (id, rect) in Cells) if (rect.Meets(at)) return id;
            return square;
        }

        /// <summary>What a new empty square is: like most of the board's empty ones (Not used when there are none).</summary>
        public bool BlankIsUnused()
        {
            var taken = Cells.Values.SelectMany(r => r.Squares()).Select(Id).ToHashSet();
            var blank = Enumerable.Range(0, Width * Height).Where(i => !taken.Contains(i)).ToList();
            return blank.Count(Unused.Contains) * 2 >= blank.Count;
        }
    }

    public static BoardEditResult Apply(JsonObject file, BoardChange change)
    {
        // The game of a file with ways to play: they follow (VariantMerge)
        var withWays = file["variants"] is JsonArray { Count: > 0 };
        var board = Read(file);
        var (plan, said, selected, took, problem) = Plan(board, change);
        if (plan == null) return new(new(null, new() { problem! }, new(), new()), "", null);
        var result = withWays ? Variants.VariantMerge.MoveCells(file, plan) : CellMoves.Apply(file, plan);
        int? Now(int? cell) => cell is { } old && result.Places.TryGetValue(plan.Into.GetValueOrDefault(old, old), out var now) ? now : null;
        return new(result, said, Now(selected), Now(took));
    }

    private static Board Read(JsonObject game)
    {
        var (width, height) = (Math.Max(1, Int(game["width"]) ?? 1), Math.Max(1, Int(game["height"]) ?? 1));
        var entries = new Dictionary<int, JsonObject>();
        foreach (var (key, value) in game["grid"] as JsonObject ?? new())
            if (int.TryParse(key, out var id) && value is JsonObject entry && id >= 0 && id < width * height) entries[id] = entry;
        var cells = new Dictionary<int, Rect>();
        var unused = new HashSet<int>();
        var covered = new HashSet<int>();
        foreach (var (id, entry) in entries.OrderBy(e => e.Key))
        {
            if (entry["unused"]?.ToString() == "true") unused.Add(id);
            else if (!covered.Contains(id))
            {
                var last = Int(entry["mergeTo"]) is { } to && to > id && to < width * height && to % width >= id % width ? to : id;
                cells[id] = new(id / width, id % width, last / width - id / width + 1, last % width - id % width + 1);
                foreach (var at in cells[id].Squares()) if (at.Row * width + at.Column != id) covered.Add(at.Row * width + at.Column);
            }
        }

        foreach (var id in covered) cells.Remove(id);
        unused.ExceptWith(covered);
        // An empty square is a cell of its own when the game names it: moving something there must not take its place unseen
        foreach (var id in CellMoves.Uses(game).Keys.Append(Int(game["startingPosition"]) ?? 0))
            if (id >= 0 && id < width * height && !covered.Contains(id) && !unused.Contains(id)) cells.TryAdd(id, new(id / width, id % width, 1, 1));
        return new Board
        {
            Width = width, Height = height, Cells = cells, Unused = unused,
            Called = id => entries.GetValueOrDefault(id)?["label"]?.ToString().Trim() is { Length: > 0 } label ? label : $"cell {id}",
        };
    }

    private static (CellPlan? Plan, string Said, int? Selected, int? Took, string? Problem) Plan(Board board, BoardChange change)
    {
        switch (change.Kind)
        {
            case "move": return Move(board, change.Cell, change.To, replace: false);
            case "replace": return Move(board, change.Cell, change.To, replace: true);
            case "resize": return Cover(board, change.Cell, change.First, change.Last);
            case "merge": return Cover(board, null, change.First, change.Last);
            case "split": return Split(board, change.Cell);
            case "insertRow": case "insertColumn": case "removeRow": case "removeColumn":
                return Lines(board, change.Kind.StartsWith("insert"), change.Kind.EndsWith("Row"), change.To);
            default: return (null, "", null, null, $"\"{change.Kind}\" is not a change to a board.");
        }
    }

    private static string First(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static bool OnBoard(Board board, int square) => square >= 0 && square < board.Width * board.Height;

    // ---------------------------------------------------------------- moving

    private static (CellPlan?, string, int?, int?, string?) Move(Board board, int cell, int to, bool replace)
    {
        if (!OnBoard(board, cell) || !OnBoard(board, to)) return (null, "", null, null, "That square is not on the board.");
        if (board.Unused.Contains(cell)) return (null, "", null, null, "That square is not used: pick a cell.");
        var own = board.At(cell);
        // A cell that would stick out of the board is pushed back in
        var target = own with { Row = Math.Min(to / board.Width, board.Height - own.Rows), Column = Math.Min(to % board.Width, board.Width - own.Columns) };
        if (target == own) return (null, "", null, null, $"{First(board.Called(cell))} is there already.");
        var under = Under(board, cell, target);
        var name = board.Called(cell);

        if (replace)
        {
            var gone = under.ToDictionary(id => id, _ => cell);
            var into = Places(board, new() { [cell] = target }, gone.Keys);
            return (into with { Into = gone }, $"{First(name)} is used instead of {Names(board, under)}.", cell, null, null);
        }

        if (under.Count == 0) return (Places(board, new() { [cell] = target }), $"{First(name)} moved.", cell, null, null);
        if (Trade(board, cell, target, under) is { } traded)
            return (Places(board, traded), $"{First(name)} and {Names(board, under)} changed places.", cell, under.Count == 1 ? under[0] : null, null);

        // Onto one cell of another size: try the places beside, then the order of the row or column, then their sizes too.
        // (Onto one when only one is meant: the one under the square it was put on)
        var other = board.Owner(to);
        if (!under.Contains(other)) other = under[0];
        var theirs = board.At(other);
        var beside = Enumerable.Range(0, board.Height - own.Rows + 1).SelectMany(r => Enumerable.Range(0, board.Width - own.Columns + 1).Select(c => own with { Row = r, Column = c }))
            .Where(at => at != own && at.Meets(theirs) && Under(board, cell, at) is [var only] && only == other)
            .OrderBy(at => Far(at, target));
        foreach (var at in beside)
            if (Trade(board, cell, at, new() { other }) is { } near)
                return (Places(board, near), $"{First(name)} and {board.Called(other)} changed places.", cell, other, null);
        if (Reorder(board, cell, other) is { } order)
            return (Places(board, order.Cells, blank: order.Blank), $"{First(name)} and {board.Called(other)} changed places.", cell, other, null);
        return (Places(board, new() { [cell] = theirs, [other] = own }), $"{First(name)} and {board.Called(other)} changed places and sizes: they did not fit otherwise.",
            cell, other, null);
    }

    private static int Far(Rect a, Rect b) => Math.Abs(a.Row - b.Row) + Math.Abs(a.Column - b.Column);

    private static List<int> Under(Board board, int cell, Rect at) =>
        board.Cells.Where(c => c.Key != cell && c.Value.Meets(at)).Select(c => c.Key).Order().ToList();

    private static string Names(Board board, List<int> cells) => string.Join(" and ", cells.Select(board.Called));

    /// <summary>The cells under the new place go to the squares that come free, each as near as it can to where that puts it.</summary>
    private static Dictionary<int, Rect>? Trade(Board board, int cell, Rect target, List<int> under)
    {
        var own = board.At(cell);
        var free = own.Squares().Concat(under.SelectMany(u => board.At(u).Squares())).ToHashSet();
        free.ExceptWith(target.Squares());
        var places = new Dictionary<int, Rect> { [cell] = target };
        foreach (var id in under)
        {
            var was = board.At(id);
            var wanted = was with { Row = was.Row - target.Row + own.Row, Column = was.Column - target.Column + own.Column };
            var spot = free.Select(s => was with { Row = s.Row, Column = s.Column }).Where(at => at.Squares().All(free.Contains))
                .OrderBy(at => Far(at, wanted)).ThenBy(at => at.Row).ThenBy(at => at.Column).Cast<Rect?>().FirstOrDefault();
            if (spot is not { } at) return null;
            places[id] = at;
            free.ExceptWith(at.Squares());
        }

        return places;
    }

    /// <summary>
    /// Two cells of one row (or column) change their order: what lies between them moves up by the difference. Null when
    /// something reaches out of the row, so that it can't.
    /// </summary>
    private static (Dictionary<int, Rect> Cells, Dictionary<int, bool> Blank)? Reorder(Board board, int one, int two)
    {
        foreach (var turned in new[] { false, true })
        {
            Rect Seen(Rect r) => turned ? r.Turned : r;
            var (a, b) = (Seen(board.At(one)), Seen(board.At(two)));
            if (a.Row != b.Row || a.Rows != b.Rows) continue;
            var band = a.With(b);
            var inside = board.Cells.Where(c => Seen(c.Value).Meets(band)).ToDictionary(c => c.Key, c => Seen(c.Value));
            if (inside.Values.Any(r => !band.Holds(r) || r.Row != band.Row || r.Rows != band.Rows)) continue;
            // The row's parts in order: cells, and empty columns (null)
            var parts = new List<(int? Cell, int Column, int Columns)>();
            for (var c = band.Column; c < band.EndColumn;)
            {
                var here = inside.Where(i => i.Value.Column == c).Select(i => (int?)i.Key).FirstOrDefault();
                var wide = here is { } id ? inside[id].Columns : 1;
                parts.Add((here, c, wide));
                c += wide;
            }

            var (i1, i2) = (parts.FindIndex(p => p.Cell == one), parts.FindIndex(p => p.Cell == two));
            (parts[i1], parts[i2]) = (parts[i2], parts[i1]);
            var cells = new Dictionary<int, Rect>();
            var blank = new Dictionary<int, bool>();
            var column = band.Column;
            foreach (var part in parts)
            {
                if (part.Cell is { } id) cells[id] = Seen(inside[id] with { Column = column });
                else
                    for (var r = band.Row; r < band.EndRow; r++)
                    {
                        var (was, now) = (Seen(new Rect(r, part.Column, 1, 1)), Seen(new Rect(r, column, 1, 1)));
                        blank[board.Id(now)] = board.Unused.Contains(board.Id(was));
                    }

                column += part.Columns;
            }

            return (cells, blank);
        }

        return null;
    }

    /// <summary>
    /// Cells at new places. The empty squares they land on go, in order, to the squares that come free. With <paramref name="gone"/>
    /// (cells that are replaced) or a cell of another size the numbers differ: a square left over is like the board's others.
    /// </summary>
    private static CellPlan Places(Board board, Dictionary<int, Rect> cells, IEnumerable<int>? gone = null, Dictionary<int, bool>? blank = null)
    {
        var before = cells.Keys.Concat(gone ?? Array.Empty<int>()).SelectMany(id => board.At(id).Squares()).Select(board.Id).ToHashSet();
        var after = cells.Values.SelectMany(r => r.Squares()).Select(board.Id).ToHashSet();
        if (blank == null)
        {
            var landed = new Queue<bool>(after.Except(before).Order().Select(board.Unused.Contains));
            var other = board.BlankIsUnused();
            blank = before.Except(after).Order().ToDictionary(square => square, _ => landed.Count > 0 ? landed.Dequeue() : other);
        }

        return new CellPlan
        {
            Moves = cells.Where(c => board.Id(c.Value) != c.Key).ToDictionary(c => c.Key, c => board.Id(c.Value)),
            Sizes = cells.Where(c => (c.Value.Rows, c.Value.Columns) != (board.At(c.Key).Rows, board.At(c.Key).Columns))
                .ToDictionary(c => c.Key, c => (c.Value.Rows, c.Value.Columns)),
            New = cells.Keys.Where(board.Unused.Contains).ToHashSet(),
            Blank = blank,
        };
    }

    // ---------------------------------------------------------------- how much a cell covers

    /// <summary>A cell covers these squares now, and the cells it covers become part of it. Without a cell: the first one there does.</summary>
    private static (CellPlan?, string, int?, int?, string?) Cover(Board board, int? asked, int first, int last)
    {
        if (!OnBoard(board, first) || !OnBoard(board, last)) return (null, "", null, null, "That square is not on the board.");
        var area = board.Square(first).With(board.Square(last));
        // A cell that is only half inside comes in whole
        for (var grown = true; grown;)
        {
            grown = false;
            foreach (var (id, at) in board.Cells)
                if (id != asked && at.Meets(area) && !area.Holds(at)) (area, grown) = (area.With(at), true);
        }

        var inside = board.Cells.Where(c => c.Value.Meets(area)).Select(c => c.Key).Order().ToList();
        var cell = asked ?? (inside.Count > 0 ? inside[0] : board.Id(area));
        if (board.Unused.Contains(cell) && asked != null) return (null, "", null, null, "That square is not used: pick a cell.");
        if (area == board.At(cell) && inside.All(i => i == cell)) return (null, "", null, null, $"{First(board.Called(cell))} has that size already.");
        var parts = inside.Where(i => i != cell).ToList();
        // An empty square that is merged is a cell from then on
        var plan = Places(board, new() { [cell] = area }, parts) with { Into = parts.ToDictionary(p => p, _ => cell) };
        // What comes free is like the board's other empty squares, whatever the cell grew over at another side
        var unused = board.BlankIsUnused();
        plan = plan with { Blank = plan.Blank!.ToDictionary(b => b.Key, _ => unused) };
        var said = $"{First(board.Called(cell))} is {area.Columns} wide and {area.Rows} high now." +
                   (parts.Count > 0 ? $" {First(Names(board, parts))} {(parts.Count == 1 ? "is" : "are")} part of it: what named {(parts.Count == 1 ? "it" : "them")} names it now." : "");
        return (plan, said, cell, null, null);
    }

    private static (CellPlan?, string, int?, int?, string?) Split(Board board, int cell)
    {
        var at = board.At(cell);
        if (at.Rows * at.Columns == 1) return (null, "", null, null, $"{First(board.Called(cell))} is one square: there is nothing to split.");
        var rest = at.Squares().Select(board.Id).Where(i => i != cell).ToList();
        return (new CellPlan { Sizes = { [cell] = (1, 1) }, SeenAs = rest.ToDictionary(i => i, _ => cell), Blank = rest.ToDictionary(i => i, _ => false) },
            $"{First(board.Called(cell))} is {rest.Count + 1} cells now, seen by the same players. The first one keeps the name.", cell, null, null);
    }

    // ---------------------------------------------------------------- rows and columns

    private static (CellPlan?, string, int?, int?, string?) Lines(Board board, bool insert, bool row, int at)
    {
        var (count, what) = row ? (board.Height, "row") : (board.Width, "column");
        if (at < 0 || at > (insert ? count : count - 1)) return (null, "", null, null, $"The board has no {what} {at + 1}.");
        if (!insert && count == 1) return (null, "", null, null, $"A board keeps at least one {what}.");
        var went = Enumerable.Range(0, count).Select(i => insert ? (int?)(i < at ? i : i + 1) : i == at ? null : i < at ? i : i - 1).ToArray();
        var (width, height) = (board.Width + (row ? 0 : insert ? 1 : -1), board.Height + (row ? insert ? 1 : -1 : 0));
        var blank = new Dictionary<int, bool>();
        if (insert)
        {
            var unused = board.BlankIsUnused();
            // (a cell the new row goes through covers its squares there)
            for (var i = 0; i < (row ? width : height); i++) blank[row ? at * width + i : i * width + at] = unused;
        }

        // What only the line taken out holds goes with it; a rule that still names it stops the change (CellMoves)
        var gone = insert ? new() : board.Cells.Where(c => row ? c.Value.Row == at && c.Value.Rows == 1 : c.Value.Column == at && c.Value.Columns == 1)
            .Select(c => board.Called(c.Key)).ToList();
        var said = insert ? $"A new {what} was put in: the board is {width} wide and {height} high." :
            $"{First(what)} {at + 1} was taken out{(gone.Count > 0 ? $", with {string.Join(" and ", gone)}" : "")}: the board is {width} wide and {height} high.";
        return (new CellPlan { Width = width, Height = height, Rows = row ? went : null, Columns = row ? null : went, Blank = blank }, said, null, null, null);
    }

    private static int? Int(JsonNode? node) => int.TryParse(node?.ToString(), out var n) ? n : null;
}

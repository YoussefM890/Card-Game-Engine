using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Boards;

/// <summary>
/// v0.54, the board step: changes to a board the person was shown or edited by hand. The board as it stands is the truth,
/// so the AI sends only what changes and the program does it on that board. A change is said for one player; the same
/// cell of every other player follows, turned as that seat sees the board, unless the change says "only". (A new board
/// made from one side would lose what the person did, and can't put a shared pile beside a player's cells.)
/// </summary>
/// <param name="Board">The board with the change done; null when something is wrong.</param>
public record BoardChanged(JsonObject? Board, List<string> Problems)
{
    /// <summary>The cells (labels) whose look the change set: who sees them or how their cards lie.</summary>
    public List<string> Looks { get; init; } = new();

    /// <summary>The cells that are called something else now: the old label and the new one.</summary>
    public Dictionary<string, string> Names { get; init; } = new();
}

/// <summary>Does a change on a board (see <see cref="BoardChanged"/>).</summary>
public static class BoardChanges
{
    private const int MostSquares = 12;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>What is sent: the size when it changes, cells to change or add, cells to take off, where the deck starts.</summary>
    public class Change
    {
        public int? Rows { get; set; }
        public int? Columns { get; set; }
        public List<CellChange>? Cells { get; set; }
        public List<CellChange>? Add { get; set; }
        public List<JsonNode?>? Remove { get; set; }
        public string? Deck { get; set; }
    }

    /// <summary>One cell: its row and column (from 1, the top left one) and what else changes; what is left out stays.</summary>
    public class CellChange
    {
        public string? Cell { get; set; }
        public string? Name { get; set; }
        public int? Row { get; set; }
        public int? Column { get; set; }
        public int? Wide { get; set; }
        public int? Tall { get; set; }
        public string? Sees { get; set; }
        public string? Cards { get; set; }

        /// <summary>This player's cell alone, not the same one of the others.</summary>
        public bool Only { get; set; }
    }

    private sealed record Seat(int Id, string Role, PerspectiveEnum Sits);

    private sealed record Rect(int Row, int Column, int Wide, int Tall);

    private sealed class Area
    {
        public required JsonObject Item { get; init; }
        public required string Label { get; set; }
        public required Rect At { get; set; }
        public Seat? Owner { get; init; }
        public bool Starts { get; set; }
    }

    public static BoardChanged Apply(JsonObject board, JsonNode? change)
    {
        Change said;
        try
        {
            said = (change is JsonArray { Count: > 0 } list ? list[0] : change)?.Deserialize<Change>(Json) ?? new Change();
        }
        catch (JsonException e)
        {
            return new(null, new() { $"The change could not be read ({e.Path})." });
        }

        var problems = new List<string>();
        int width = Number(board["width"]), height = Number(board["height"]);
        var seats = (board["players"] as JsonArray ?? new()).OfType<JsonObject>()
            .Select(p => new Seat(Number(p["id"]), p["role"]?.ToString() ?? "", (PerspectiveEnum)Number(p["perspective"]))).ToList();
        var areas = Read(board, width, height, seats);
        var before = areas.ToDictionary(a => a, a => (a.Label, Look: LookOf(a.Item)));
        var (newWidth, newHeight) = (said.Columns ?? width, said.Rows ?? height);
        if (newWidth is < 1 or > MostSquares || newHeight is < 1 or > MostSquares)
            return new(null, new() { $"A board of {newHeight} rows and {newWidth} columns can't be made ({MostSquares} is the most)." });

        Area? Find(string? label)
        {
            var found = areas.FirstOrDefault(a => Same(a.Label, label));
            if (found == null) problems.Add($"There is no cell \"{label}\". The cells: {string.Join(", ", areas.Select(a => a.Label))}.");
            return found;
        }

        // The same cell of the other players: the one that lies there turned round, else the one of that name
        List<Area> Partners(Area area) => area.Owner is not { } mine ? new() : seats.Where(s => s != mine)
            .Select(s => areas.FirstOrDefault(a => a.Owner == s && a.At == Turn(area.At, mine.Sits, s.Sits, width, height))
                         ?? areas.FirstOrDefault(a => a.Owner == s && Same(OwnName(a.Label, s), OwnName(area.Label, mine))))
            .OfType<Area>().ToList();

        // ---- taken off
        var partners = areas.ToDictionary(a => a, Partners);
        var off = new List<string>();
        foreach (var node in said.Remove ?? new())
        {
            var one = node is JsonObject o ? o.Deserialize<CellChange>(Json)! : new CellChange { Cell = node?.ToString() };
            if (off.Any(label => Same(label, one.Cell))) continue; // it went with the same cell of another player
            if (Find(one.Cell) is not { } area) continue;
            foreach (var gone in one.Only ? new() { area } : partners[area].Prepend(area).ToList())
                if (areas.Remove(gone)) off.Add(gone.Label);
        }

        // ---- changed: every new place is worked out from the board as it was, so two cells may swap. What is said of a
        // cell counts for the same cell of every other player, turned, also when that one was named too: an AI that places
        // the far seat itself puts "left" above "left". So the first player's word counts, and only "only" stands alone.
        var targets = new Dictionary<Area, Rect>();
        var follows = new HashSet<Area>();
        var settled = new HashSet<(Area, string)>();
        foreach (var (one, area) in (said.Cells ?? new()).Select(c => (Said: c, Area: Find(c.Cell))).Where(x => x.Area != null)
                     .OrderBy(x => x.Said.Only ? 0 : 1).ThenBy(x => x.Area!.Owner is { } owner ? seats.IndexOf(owner) : 0).ToList())
        {
            // The cells this counts for: none when another player's word on the same thing was first
            List<Area> For(string what) => !settled.Add((area!, what)) ? new()
                : (one.Only ? Enumerable.Empty<Area>() : partners[area!].Where(p => areas.Contains(p) && settled.Add((p, what)))).Prepend(area!).ToList();

            // (only a new name or look: the others' cells stay where they are, also where the person put them)
            if (one.Row != null || one.Column != null || one.Wide != null || one.Tall != null)
            {
                var at = At(one, area!.At);
                foreach (var each in For("place"))
                {
                    targets[each] = each == area ? at : Turn(at, area.Owner!.Sits, each.Owner!.Sits, newWidth, newHeight);
                    if (each != area) follows.Add(each);
                }
            }

            if (!string.IsNullOrWhiteSpace(one.Name))
            {
                var own = area!.Owner == null ? one.Name.Trim() : OwnName(one.Name.Trim(), area.Owner);
                foreach (var each in For("name")) each.Label = each.Owner == null ? own : Labelled(each.Owner, own);
            }

            if (!string.IsNullOrWhiteSpace(one.Sees)) For("sees").ForEach(each => Sees(each.Item, one.Sees, each.Owner));
            if (!string.IsNullOrWhiteSpace(one.Cards)) For("cards").ForEach(each => Cards(each.Item, one.Cards));
        }

        foreach (var (area, at) in targets) area.At = at;

        // ---- new
        var looks = new List<Area>();
        var came = new List<string>(); // added for a player because another one's was
        foreach (var one in (said.Add ?? new()).OrderBy(a => a.Only ? 0 : 1)
                     .ThenBy(a => seats.FindIndex(s => (a.Name ?? a.Cell ?? "").Trim().StartsWith(s.Role + " ", StringComparison.OrdinalIgnoreCase))))
        {
            var name = (one.Name ?? one.Cell ?? "").Trim();
            if (name == "" || one.Row == null || one.Column == null)
            {
                problems.Add("A new cell needs \"name\", \"row\" and \"column\".");
                continue;
            }

            if (!one.Only && came.Any(label => Same(label, name))) continue;
            var owner = seats.FirstOrDefault(s => name.StartsWith(s.Role + " ", StringComparison.OrdinalIgnoreCase));
            var at = At(one, new Rect(0, 0, 1, 1));
            foreach (var seat in owner == null ? new Seat?[] { null } : one.Only ? new Seat?[] { owner } : seats.ToArray())
            {
                var label = seat == null ? name : Labelled(seat, OwnName(name, owner!));
                if (areas.Any(a => Same(a.Label, label)))
                {
                    if (seat == owner) problems.Add($"There is a cell \"{label}\" already.");
                    continue;
                }

                var item = new JsonObject { ["visibility"] = (int)GridItemVisibility.Visible };
                Sees(item, one.Sees, seat);
                Cards(item, one.Cards);
                var area = new Area { Item = item, Label = label, Owner = seat,
                    At = seat == null || seat == owner ? at : Turn(at, owner!.Sits, seat.Sits, newWidth, newHeight) };
                areas.Add(area);
                if (!string.IsNullOrWhiteSpace(one.Sees) || !string.IsNullOrWhiteSpace(one.Cards)) looks.Add(area);
                if (seat == owner) continue;
                came.Add(label);
                follows.Add(area);
            }
        }

        // ---- the deck
        if (!string.IsNullOrWhiteSpace(said.Deck) && Find(said.Deck) is { } start)
            foreach (var area in areas) area.Starts = area == start;

        // ---- does it fit
        var squares = new Dictionary<(int Row, int Column), Area>();
        string Turned(params Area[] cells) => cells.Any(follows.Contains)
            ? " (A cell of another player follows Player 1's, turned for their seat: move Player 1's to move it.)" : "";
        foreach (var area in areas)
        {
            var (row, column, wide, tall) = area.At;
            if (row < 0 || column < 0 || row + tall > newHeight || column + wide > newWidth)
            {
                problems.Add($"\"{area.Label}\" would be off the board (row {row + 1}, column {column + 1}, {wide} wide, {tall} tall; the board has " +
                             $"{newHeight} rows and {newWidth} columns). Give it a place, or make the board bigger with \"rows\" and \"columns\"." + Turned(area));
                continue;
            }

            for (var r = row; r < row + tall; r++)
            for (var c = column; c < column + wide; c++)
                if (!squares.TryAdd((r, c), area) && !problems.Any(p => p.Contains($"\"{area.Label}\" would lie on")))
                    problems.Add($"\"{area.Label}\" would lie on \"{squares[(r, c)].Label}\" at row {r + 1}, column {c + 1}: give one of them another place." + Turned(area, squares[(r, c)]));
        }

        if (areas.Count == 0) problems.Add("The board would have no cells.");
        if (problems.Count > 0) return new(null, problems.Distinct().ToList());
        var stayed = areas.Where(before.ContainsKey).ToList();
        return new(Write(board, areas, squares, newWidth, newHeight), problems)
        {
            Looks = stayed.Where(a => LookOf(a.Item) != before[a].Look).Concat(looks).Select(a => a.Label).ToList(),
            Names = stayed.Where(a => a.Label != before[a].Label).GroupBy(a => before[a].Label).ToDictionary(g => g.Key, g => g.First().Label),
        };
    }

    /// <summary>Who sees a cell and how its cards lie, to compare.</summary>
    private static string LookOf(JsonObject item)
    {
        static string List(JsonNode? node) => node is JsonArray list ? string.Join(",", list.Select(n => n?.ToString()).Order()) : "";
        return $"{item["visibility"]}|{List(item["visibleTo"])}|{List(item["visibleToTeams"])}|{item["layout"]?.ToString() ?? "pile"}";
    }

    private static Rect At(CellChange said, Rect now) =>
        new(Near(said.Row ?? now.Row + 1) - 1, Near(said.Column ?? now.Column + 1) - 1, Math.Max(1, Near(said.Wide ?? now.Wide)), Math.Max(1, Near(said.Tall ?? now.Tall)));

    /// <summary>A number far off any board is off the board all the same, and can be added to safely.</summary>
    private static int Near(int number) => Math.Clamp(number, -1000, 1000);

    private static void Sees(JsonObject item, string? said, Seat? owner)
    {
        var sees = said?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(sees)) return;
        var specific = sees.StartsWith("owner") && owner != null;
        item["visibility"] = (int)(sees.StartsWith("nobody") || sees.StartsWith("none") ? GridItemVisibility.Hidden
            : specific ? GridItemVisibility.Specific : GridItemVisibility.Visible);
        item["visibleTo"] = specific ? new JsonArray(owner!.Id) : new JsonArray();
        item["visibleToTeams"] = new JsonArray();
    }

    private static void Cards(JsonObject item, string? said)
    {
        if (string.IsNullOrWhiteSpace(said) || !CellLayouts.TryParseLayout(said, out var cards)) return;
        if (cards == CellLayoutEnum.Pile)
        {
            item.Remove("layout");
            item.Remove("take");
        }
        else item["layout"] = CellLayouts.Name(cards);
        if (cards != CellLayoutEnum.Scatter) item.Remove("lastCard");
    }

    // ---------------------------------------------------------------- the board, read and written

    private static List<Area> Read(JsonObject board, int width, int height, List<Seat> seats)
    {
        var areas = new List<Area>();
        var covered = new HashSet<int>();
        var start = Number(board["startingPosition"]);
        foreach (var (key, node) in (board["grid"] as JsonObject ?? new()).OrderBy(c => Number(c.Key)))
        {
            var id = Number(key);
            if (node is not JsonObject cell || id < 0 || id >= width * height || covered.Contains(id) || cell["unused"]?.ToString() == "true") continue;
            var label = cell["label"]?.ToString().Trim() ?? "";
            var last = cell["mergeTo"] == null ? id : Number(cell["mergeTo"]);
            if (label == "" && last == id && id != start) continue;
            var at = new Rect(id / width, id % width, Math.Max(1, last % width - id % width + 1), Math.Max(1, last / width - id / width + 1));
            for (var r = at.Row; r < at.Row + at.Tall; r++)
            for (var c = at.Column; c < at.Column + at.Wide; c++) covered.Add(r * width + c);
            var only = (cell["visibleTo"] as JsonArray)?.Select(Number).ToList();
            var owner = seats.FirstOrDefault(s => label.StartsWith(s.Role + " ", StringComparison.OrdinalIgnoreCase)) ??
                        (only is { Count: 1 } ? seats.FirstOrDefault(s => s.Id == only[0]) : null);
            areas.Add(new Area { Item = (JsonObject)cell.DeepClone(), Label = label == "" ? $"Cell {id}" : label, At = at, Owner = owner,
                Starts = covered.Contains(start) && start >= id && Inside(at, start / width, start % width) });
        }

        return areas;
    }

    private static bool Inside(Rect at, int row, int column) =>
        row >= at.Row && row < at.Row + at.Tall && column >= at.Column && column < at.Column + at.Wide;

    private static JsonObject Write(JsonObject was, List<Area> areas, Dictionary<(int Row, int Column), Area> squares, int width, int height)
    {
        var grid = new JsonObject();
        var start = areas.Min(a => a.At.Row * width + a.At.Column);
        for (var i = 0; i < width * height; i++)
        {
            if (!squares.TryGetValue((i / width, i % width), out var area))
            {
                grid[i.ToString()] = new JsonObject { ["id"] = i, ["unused"] = true, ["visibility"] = (int)GridItemVisibility.Hidden };
                continue;
            }

            if (area.At.Row * width + area.At.Column != i) continue;
            var item = area.Item;
            item["id"] = i;
            item["label"] = area.Label;
            if (area.At.Wide * area.At.Tall > 1) item["mergeTo"] = i + area.At.Wide - 1 + (area.At.Tall - 1) * width;
            else item.Remove("mergeTo");
            grid[i.ToString()] = item;
            if (area.Starts) start = i;
        }

        var board = new JsonObject
        {
            ["width"] = width, ["height"] = height, ["startingPosition"] = start, ["players"] = was["players"]?.DeepClone(), ["grid"] = grid,
        };
        if (was["board"] is { } settings) board["board"] = settings.DeepClone();
        return board;
    }

    // ---------------------------------------------------------------- one seat's place, turned for another

    /// <summary>Where the same cell of another seat lies: the same distance from its player, the same place from their left.</summary>
    private static Rect Turn(Rect at, PerspectiveEnum from, PerspectiveEnum to, int width, int height)
    {
        var corners = new[] { (at.Row, at.Column), (at.Row + at.Tall - 1, at.Column + at.Wide - 1) }
            .Select(c => Seen(from, c.Item1, c.Item2, width, height)).Select(s => OnBoard(to, s.Near, s.Column, width, height)).ToList();
        var (r1, c1) = (corners.Min(c => c.Row), corners.Min(c => c.Column));
        return new Rect(r1, c1, corners.Max(c => c.Column) - c1 + 1, corners.Max(c => c.Row) - r1 + 1);
    }

    private static (int Near, int Column) Seen(PerspectiveEnum sits, int row, int column, int width, int height) => sits switch
    {
        PerspectiveEnum.Top => (row, width - 1 - column),
        PerspectiveEnum.Left => (column, row),
        PerspectiveEnum.Right => (width - 1 - column, height - 1 - row),
        _ => (height - 1 - row, column),
    };

    private static (int Row, int Column) OnBoard(PerspectiveEnum sits, int near, int column, int width, int height) =>
        BoardMaker.OnBoard(sits, near, column, width, height);

    // ---------------------------------------------------------------- names

    private static string OwnName(string label, Seat seat) =>
        label.StartsWith(seat.Role + " ", StringComparison.OrdinalIgnoreCase) ? label[(seat.Role.Length + 1)..].Trim() : label;

    private static string Labelled(Seat seat, string own) => $"{seat.Role} {BoardMaker.LowerFirst(own)}";

    private static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static int Number(JsonNode? node) => Number(node?.ToString());

    private static int Number(string? text) => int.TryParse(text, out var n) ? n : 0;
}

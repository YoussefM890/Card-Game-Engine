using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Boards;

/// <summary>A place cards can be, as the facts of a game name it (assets/whatif/facts.md, "places").</summary>
/// <param name="Per">"table" (one for all), "player" (one each) or "team".</param>
/// <param name="Sees">Who sees the faces: "nobody", "owner", "everyone", or in words.</param>
/// <param name="Start">What is there when the game starts, in words ("all cards, shuffled", "empty").</param>
public record BoardPlace(string Name, string? Per = null, string? Sees = null, string? Start = null);

/// <summary>One item of a board's row: a place, or the same place several times side by side (count, names).</summary>
public class BoardItem
{
    public string? Place { get; set; }

    /// <summary>Squares along the row each cell takes (merged).</summary>
    public int Wide { get; set; } = 1;

    /// <summary>Squares toward the middle each cell takes (merged).</summary>
    public int Tall { get; set; } = 1;

    public int Count { get; set; } = 1;

    /// <summary>How its cards are drawn, by the builder's layout names (null: a hand of several squares is a fan, the rest piles).</summary>
    public string? Cards { get; set; }

    /// <summary>What each of them is called, from the player's own left to right.</summary>
    public List<string>? Names { get; set; }
}

/// <summary>
/// A board as it is described: one player's own side, its rows from the one nearest that player toward the middle and
/// each row from that player's left to right, and the rows in the middle, as the first player sees them.
/// </summary>
public class BoardPlan
{
    public string? Name { get; set; }
    public List<List<BoardItem>> Side { get; set; } = new();
    public List<List<BoardItem>> Middle { get; set; } = new();
}

public record BoardSeat(int Id, string Role, PerspectiveEnum Perspective);

/// <summary>A cell of a made board: its first square, how many squares it covers, and what it is for.</summary>
/// <param name="Player">Whose it is (null: the table's).</param>
/// <param name="Own">What its owner calls it ("Left lane"); the label says whose it is too ("Player 2 left lane").</param>
public record BoardCell(int Id, int Columns, int Rows, string Place, int? Player, string Own, string Label, string Sees)
{
    [JsonIgnore] public CellLayoutEnum? Cards { get; init; }
}

/// <param name="StartingPosition">The cell the whole deck lies on when the game starts.</param>
/// <param name="Plan">What the AI wrote for it, to show it again when the person asks for a change.</param>
public record MadeBoard(string Name, int Width, int Height, List<BoardSeat> Players, List<BoardCell> Cells, JsonObject Grid,
    int StartingPosition = 0, JsonNode? Plan = null);

/// <param name="Skip">The board can't be made this way at all (the build makes it instead), and why.</param>
/// <param name="Problems">What is wrong with the description, for whoever wrote it.</param>
public record BoardResult(MadeBoard? Board, List<string> Problems, string? Skip = null)
{
    [JsonIgnore] public bool Ok => Board != null;
}

/// <summary>
/// v0.54, the board step: makes a whole board from one player's side and the middle. The side is turned for every
/// seat exactly as the play screen turns the board for it, so "left" is always that player's own left, opposite seats
/// are a half turn of each other and no seat's cells can be placed wrong. (An AI that places the far seat itself
/// thinks "turned round" and gets it wrong: swapped lanes, piles that do not face each other.)
/// </summary>
public static class BoardMaker
{
    /// <summary>The most rows a seat may see: more do not fit a phone.</summary>
    public const int MaxRows = 7;

    /// <summary>The most columns of a board for one or two players.</summary>
    public const int MaxColumns = 9;

    private const int MostOfOne = 50;

    public const int MaxSeats = 4;

    /// <summary>A cell of the side or the middle as its own viewer sees it: row 0 is nearest the player.</summary>
    private sealed record Piece(BoardPlace Place, string Own, int Row, int Column, int Wide, int Tall, CellLayoutEnum? Cards);

    /// <summary>One row before it is laid out: its cells in order, and which one may grow (a hand).</summary>
    private sealed class Line
    {
        public List<(BoardPlace Place, string Own, int Wide, int Tall, CellLayoutEnum? Cards)> Cells { get; } = new();
        public int Width => Cells.Sum(c => c.Wide);
        public int Depth => Cells.Max(c => c.Tall);
        public int Grows { get; set; } = -1;
    }

    /// <param name="players">How many play (the most the game allows).</param>
    /// <param name="rightFirst">Play goes round to the right (counter-clockwise), so the second seat sits there.</param>
    public static BoardResult Make(BoardPlan? plan, IReadOnlyList<BoardPlace> places, int players, bool rightFirst = false)
    {
        if (SkipReason(places, players) is { } skip) return new(null, new(), skip);
        var problems = new List<string>();
        if (plan == null) return new(null, new() { "There is no board to make." });

        var side = Lines(plan.Side, "side", places, "player", problems);
        var middle = Lines(plan.Middle, "middle", places, "table", problems);
        foreach (var place in places)
        {
            var mine = IsPlayers(place) ? side : middle;
            if (mine.All(l => l.Cells.All(c => !Same(c.Place.Name, place.Name))) && !problems.Any(p => p.Contains($"\"{place.Name}\"")))
                problems.Add($"\"{place.Name}\" has no cell: put it in the {(IsPlayers(place) ? "side" : "middle")}.");
        }

        foreach (var twice in side.Concat(middle).SelectMany(l => l.Cells).GroupBy(c => c.Own.ToLowerInvariant()).Where(g => g.Count() > 1))
            problems.Add($"Two cells are called \"{twice.First().Own}\": give each its own name (\"names\").");
        if (problems.Count > 0) return new(null, problems);
        if (side.Count == 0 && middle.Count == 0) return new(null, new() { "The board has no cells." });

        var seats = Seats(players, rightFirst);
        return players <= 2 ? Facing(plan, side, middle, seats) : Around(plan, side, middle, seats);
    }

    /// <summary>Why a game's board can't be described this way (null: it can).</summary>
    public static string? SkipReason(IReadOnlyList<BoardPlace> places, int players)
    {
        if (places.Count == 0) return "the game names no places for cards";
        if (players < 1) return "nobody said how many play";
        if (players > MaxSeats) return $"{players} players: a side is made for up to {MaxSeats}";
        if (places.FirstOrDefault(p => Same(p.Per, "team")) is { } shared) return $"\"{shared.Name}\" belongs to a team";
        if (places.GroupBy(p => (p.Name ?? "").Trim().ToLowerInvariant()).Any(g => g.Key == "" || g.Count() > 1))
            return "two places have the same name";
        return null;
    }

    private static bool IsPlayers(BoardPlace place) => Same(place.Per, "player");

    private static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- reading the description

    private static List<Line> Lines(List<List<BoardItem>>? rows, string part, IReadOnlyList<BoardPlace> places, string per, List<string> problems)
    {
        var lines = new List<Line>();
        foreach (var row in rows ?? new())
        {
            var line = new Line();
            foreach (var item in row ?? new())
            {
                if (item == null) continue;
                if (places.FirstOrDefault(p => Same(p.Name, item.Place)) is not { } place)
                {
                    problems.Add($"The {part} names \"{item.Place}\", which is not a place of the game ({string.Join(", ", places.Select(p => p.Name))}).");
                    continue;
                }

                if (IsPlayers(place) != (per == "player"))
                {
                    problems.Add(IsPlayers(place)
                        ? $"\"{place.Name}\" is each player's own: put it in the side, not in the middle."
                        : $"\"{place.Name}\" is one for the whole table: put it in the middle, not in a player's side.");
                    continue;
                }

                var count = Math.Clamp(item.Count, 1, MostOfOne); // (more than fits in any row: told below as too wide)
                var names = item.Names ?? new();
                if (names.Count > 0 && names.Count != count && !(item.Count <= 1 && names.Count > 1))
                    problems.Add($"\"{place.Name}\" comes {count} times but has {names.Count} names.");
                if (names.Count > 1 && item.Count <= 1) count = Math.Min(names.Count, MostOfOne);
                // (a word that is no layout is only about looks: left out, never a reason to ask the AI again)
                CellLayoutEnum? cards = !string.IsNullOrWhiteSpace(item.Cards) && CellLayouts.TryParseLayout(item.Cards, out var said0) ? said0 : null;
                for (var i = 0; i < count; i++)
                {
                    var own = names.ElementAtOrDefault(i) is { } said && !string.IsNullOrWhiteSpace(said) ? said.Trim()
                        : count == 1 ? place.Name.Trim() : $"{place.Name.Trim()} {i + 1}";
                    line.Cells.Add((place, own, Math.Clamp(item.Wide, 1, MaxColumns), Math.Clamp(item.Tall, 1, MaxRows), cards));
                }
            }

            if (line.Cells.Count == 0) continue;
            // A hand drawn over several squares may take what its row leaves empty: more room for cards
            var widest = line.Cells.Where(c => SeenBy(c.Place) == "owner" && c.Wide > 1).Select(c => c.Wide).DefaultIfEmpty(0).Max();
            if (widest > 0) line.Grows = line.Cells.FindIndex(c => SeenBy(c.Place) == "owner" && c.Wide == widest);
            lines.Add(line);
        }

        return lines;
    }

    /// <summary>"nobody", "owner" or "everyone", also from words ("the owner; the others see backs").</summary>
    private static string SeenBy(BoardPlace place)
    {
        var said = (place.Sees ?? "").Trim().ToLowerInvariant();
        if (said.StartsWith("nobody") || said.StartsWith("no one") || said.StartsWith("none")) return "nobody";
        if (IsPlayers(place) && (said.Contains("owner") || said.Contains("only the player") || said.Contains("holder"))) return "owner";
        return "everyone";
    }

    /// <summary>A line's cells at their columns, in a row of this length: the hand grows into the room, the rest is centred.</summary>
    private static IEnumerable<Piece> Place(Line line, int row, int start, int length)
    {
        var spare = length - line.Width;
        var column = start + (line.Grows >= 0 ? 0 : spare / 2);
        for (var i = 0; i < line.Cells.Count; i++)
        {
            var (place, own, wide, tall, cards) = line.Cells[i];
            if (i == line.Grows) wide += spare;
            yield return new Piece(place, own, row, column, wide, tall, cards);
            column += wide;
        }
    }

    /// <summary>
    /// Rows that cannot be centred evenly on a board this wide do not face the same row of the player opposite, so the
    /// board may be one wider for them; the row nearest the middle counts most.
    /// </summary>
    private static int Uneven(IEnumerable<Line> lines, Func<int, int> length) =>
        lines.Select((l, i) => l.Grows < 0 && (length(i) - l.Width) % 2 != 0 ? i + 1 : 0).Sum();

    // ---------------------------------------------------------------- the board

    private static List<BoardSeat> Seats(int players, bool rightFirst)
    {
        const PerspectiveEnum bottom = PerspectiveEnum.Bottom, top = PerspectiveEnum.Top;
        var (second, last) = rightFirst ? (PerspectiveEnum.Right, PerspectiveEnum.Left) : (PerspectiveEnum.Left, PerspectiveEnum.Right);
        var sits = players switch
        {
            1 => new[] { bottom },
            2 => new[] { bottom, top },
            3 => new[] { bottom, second, last },
            _ => new[] { bottom, second, top, last },
        };
        return sits.Select((p, i) => new BoardSeat(-1 - i, $"Player {i + 1}", p)).ToList();
    }

    /// <summary>One or two players: a side along the bottom, its half turn along the top, the middle between them.</summary>
    private static BoardResult Facing(BoardPlan plan, List<Line> side, List<Line> middle, List<BoardSeat> seats)
    {
        var depth = side.Sum(l => l.Depth);
        var height = depth * seats.Count + middle.Sum(l => l.Depth);
        var least = side.Concat(middle).Max(l => l.Width);
        if (height > MaxRows)
            return new(null, new() { $"This board is {height} rows high and {MaxRows} is the most: put more side by side, or make cells less tall." });
        if (least > MaxColumns)
            return new(null, new() { $"This board is {least} squares wide and {MaxColumns} is the most: use fewer squares side by side." });

        var width = least < MaxColumns && Uneven(side, _ => least + 1) + Uneven(middle, _ => least + 1) < Uneven(side, _ => least) + Uneven(middle, _ => least)
            ? least + 1 : least;
        var own = new List<Piece>();
        var row = 0;
        foreach (var line in side)
        {
            own.AddRange(Place(line, row, 0, width));
            row += line.Depth;
        }

        return Build(plan, width, height, seats, own, MiddlePieces(middle, 0, seats.Count == 2 ? depth : 0, width));
    }

    /// <summary>
    /// Three or four players: each side along its own edge, its rows going inward in rings, the middle inside. A row
    /// keeps clear of the corners when it can; one that needs more room takes the corner at its own left, so the four
    /// sides go round like a pinwheel and never meet.
    /// </summary>
    private static BoardResult Around(BoardPlan plan, List<Line> side, List<Line> middle, List<BoardSeat> seats)
    {
        var depth = side.Sum(l => l.Depth);
        var middleWide = middle.Count == 0 ? 0 : middle.Max(l => l.Width);
        var middleHigh = middle.Sum(l => l.Depth);
        var top = seats.Count == 4;
        // The ring of each row's innermost square
        var inner = new List<int>();
        for (var (i, at) = (0, 0); i < side.Count; at += side[i].Depth, i++) inner.Add(at + side[i].Depth - 1);

        // The squares a row has along an edge that is this long: without its corners, and with the one at its left
        int Clear(int i, int size) => size - 2 * inner[i] - 2;
        bool Fits(int size) => side.Select((l, i) => l.Width <= Clear(i, size) + (l.Depth == 1 ? 1 : 0)).All(x => x) &&
                               size - 2 * depth >= (top ? Math.Max(middleWide, middleHigh) : middleWide);
        var least = Enumerable.Range(1, 40).First(Fits);
        if (least > MaxRows)
            return new(null, new() { $"This board is {least} squares wide for {seats.Count} players and {MaxRows} is the most (who sits at the side " +
                                     "sees them as rows): use fewer rows in the side, or fewer squares side by side." });

        int Bad(int size) => Uneven(side, i => Clear(i, size)) + Uneven(middle, _ => size - 2 * depth);
        var width = least < MaxRows && Bad(least + 1) < Bad(least) ? least + 1 : least;
        var height = width;
        if (!top)
        {
            // Nobody sits along the top, so the sides only need the rows they and the middle use
            height = side.Select((l, i) => l.Width + inner[i] + 1).Append(middleHigh + depth).Max();
            height = Math.Min(Math.Max(height, 1), width);
        }

        // A row as its own player sees it: columns from their left. Along a side edge of a three-seat board the row is
        // shorter: it ends at the open edge, which the left player has at their left and the right player at their right.
        List<Piece> Own(PerspectiveEnum sits)
        {
            var pieces = new List<Piece>();
            var row = 0;
            for (var i = 0; i < side.Count; i++)
            {
                var ring = inner[i];
                var length = sits == PerspectiveEnum.Bottom || top ? width : height;
                var (start, room) = (ring + 1, length - 2 * ring - 2);
                if (!top && sits != PerspectiveEnum.Bottom)
                {
                    room = height - ring - 1;
                    start = sits == PerspectiveEnum.Left ? 0 : ring + 1;
                }

                if (side[i].Width > room) (start, room) = (start - 1, room + 1);
                pieces.AddRange(Place(side[i], row, start, room));
                row += side[i].Depth;
            }

            return pieces;
        }

        var inside = height - depth - (top ? depth : 0);
        return Build(plan, width, height, seats, null,
            MiddlePieces(middle, depth, (top ? depth : 0) + (inside - middleHigh) / 2, width - 2 * depth), Own);
    }

    /// <summary>The middle's cells in board rows and columns (row 0 the top one).</summary>
    private static List<Piece> MiddlePieces(List<Line> middle, int column, int row, int room)
    {
        var pieces = new List<Piece>();
        foreach (var line in middle)
        {
            pieces.AddRange(Place(line, row, column, room));
            row += line.Depth;
        }

        return pieces;
    }

    /// <summary>A square of the board from where its player sees it: the play screen's own turning, backwards.</summary>
    internal static (int Row, int Column) OnBoard(PerspectiveEnum sits, int fromNear, int column, int width, int height) => sits switch
    {
        PerspectiveEnum.Top => (fromNear, width - 1 - column),
        PerspectiveEnum.Left => (column, fromNear),
        PerspectiveEnum.Right => (height - 1 - column, width - 1 - fromNear),
        _ => (height - 1 - fromNear, column),
    };

    private static BoardResult Build(BoardPlan plan, int width, int height, List<BoardSeat> seats, List<Piece>? own, List<Piece> middle,
        Func<PerspectiveEnum, List<Piece>>? ownOf = null)
    {
        var cells = new List<BoardCell>();
        var used = new Dictionary<int, string>();
        var clash = new List<string>();

        void Add(Piece piece, int? player, string label, IEnumerable<(int Row, int Column)> squares)
        {
            var list = squares.ToList();
            var (r1, c1) = (list.Min(s => s.Row), list.Min(s => s.Column));
            var (r2, c2) = (list.Max(s => s.Row), list.Max(s => s.Column));
            foreach (var (r, c) in list)
                if (r < 0 || c < 0 || r >= height || c >= width || !used.TryAdd(r * width + c, label)) clash.Add(label);
            cells.Add(new(r1 * width + c1, c2 - c1 + 1, r2 - r1 + 1, piece.Place.Name.Trim(), player, piece.Own, label, SeenBy(piece.Place))
                { Cards = piece.Cards });
        }

        static IEnumerable<(int Row, int Column)> Squares(Piece p) =>
            from r in Enumerable.Range(p.Row, p.Tall) from c in Enumerable.Range(p.Column, p.Wide) select (r, c);

        foreach (var seat in seats)
        foreach (var piece in own ?? ownOf!(seat.Perspective))
            Add(piece, seat.Id, $"{seat.Role} {LowerFirst(piece.Own)}",
                Squares(piece).Select(s => OnBoard(seat.Perspective, s.Row, s.Column, width, height)));
        foreach (var piece in middle) Add(piece, null, piece.Own, Squares(piece));
        if (clash.Count > 0)
            return new(null, new() { $"The sides do not leave room for each other ({string.Join(", ", clash.Distinct().Take(4))}): use fewer rows in the side." });

        cells = cells.OrderBy(c => c.Id).ToList();
        return new(new(string.IsNullOrWhiteSpace(plan.Name) ? "The board" : plan.Name.Trim(), width, height, seats, cells,
            Grid(cells, used, width, height), StartOf(cells, own != null ? own.Concat(middle) : ownOf!(PerspectiveEnum.Bottom).Concat(middle))), new());
    }

    private static readonly string[] HoldsAll = { "all", "shuffled", "rest", "remaining", "whole", "deck", "full" };
    private static readonly string[] DeckNames = { "deck", "draw", "stock", "stack", "pile" };

    /// <summary>
    /// The cell the deck lies on at the start: the place the facts say holds the cards then, else the one that sounds
    /// like a deck, else the first face-down one. Of a place each player has, the first player's.
    /// </summary>
    private static int StartOf(List<BoardCell> cells, IEnumerable<Piece> pieces)
    {
        int Score(BoardPlace place)
        {
            var said = (place.Start ?? "").Trim().ToLowerInvariant();
            var name = place.Name.ToLowerInvariant();
            var hidden = SeenBy(place) == "nobody";
            var holds = !said.StartsWith("dealt") && !said.StartsWith("empty") && !said.StartsWith("none") &&
                        HoldsAll.Any(w => said.Split(' ', ',', '.', ';', ':').Contains(w));
            return (holds ? 8 : 0) + (hidden ? 4 : 0) + (DeckNames.Any(name.Contains) ? 2 : 0) + (IsPlayers(place) ? 0 : 1);
        }

        var best = pieces.Select(p => p.Place).Distinct().OrderByDescending(Score).First();
        return cells.Where(c => c.Place == best.Name.Trim()).OrderByDescending(c => c.Player ?? 0).ThenBy(c => c.Id).First().Id;
    }

    /// <summary>"Left lane" after a name is "left lane"; "HQ" and "A pile" stay.</summary>
    internal static string LowerFirst(string name) =>
        name.Length > 1 && char.IsUpper(name[0]) && char.IsLower(name[1]) ? char.ToLowerInvariant(name[0]) + name[1..] : name;

    /// <summary>The cells as a game file holds them.</summary>
    private static JsonObject Grid(List<BoardCell> cells, Dictionary<int, string> used, int width, int height)
    {
        var grid = new JsonObject();
        for (var i = 0; i < width * height; i++)
        {
            if (cells.FirstOrDefault(c => c.Id == i) is { } cell)
            {
                var item = new JsonObject { ["id"] = i, ["label"] = cell.Label };
                var hand = cell.Sees == "owner";
                item["visibility"] = (int)(cell.Sees switch
                {
                    "nobody" => GridItemVisibility.Hidden,
                    "owner" => GridItemVisibility.Specific,
                    _ => GridItemVisibility.Visible,
                });
                if (hand) item["visibleTo"] = new JsonArray(cell.Player!.Value);
                var cards = cell.Cards ?? (hand && cell.Columns * cell.Rows > 1 ? CellLayoutEnum.Fan : CellLayoutEnum.Pile);
                if (cards != CellLayoutEnum.Pile) item["layout"] = CellLayouts.Name(cards);
                if (hand && cards != CellLayoutEnum.Pile) item["take"] = "any";

                if (cell.Columns * cell.Rows > 1) item["mergeTo"] = i + cell.Columns - 1 + (cell.Rows - 1) * width;
                grid[i.ToString()] = item;
            }
            else if (!used.ContainsKey(i))
            {
                grid[i.ToString()] = new JsonObject { ["id"] = i, ["unused"] = true, ["visibility"] = (int)GridItemVisibility.Hidden };
            }
        }

        return grid;
    }
}

using Card_Game_Engine.Models.Global.Classes;
using CreateNamespace = Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Engine.Cells;

// A cell has three separate settings (v0.35). Keep them apart:
// - Area: how much of the board it covers (merged rectangle). Drawing only: it is still one cell, one card list.
// - Layout: how its cards are drawn (pile, scatter, fan, ...). Drawing only; it also says how many cards players
//   receive, never which ones they may see (that stays the visibility rules).
// - Take: whether a player may take only the top card or any card. The one setting the rules see.
// The defaults (1x1, pile, top) are exactly how every cell worked before.

/// <summary>How a cell's cards are drawn. Looks only: rules never see it.</summary>
public enum CellLayoutEnum
{
    /// <summary>A neat pile: only the top card shows (the default).</summary>
    Pile = 0,

    /// <summary>A messy pile: every card a little off-centre and turned, the newest on top.</summary>
    Scatter = 1,

    /// <summary>A hand held in an arc along the longer side.</summary>
    Fan = 2,

    /// <summary>A neat line along the longer side, overlapping when crowded.</summary>
    Row = 3,

    /// <summary>Neat rows filling the area.</summary>
    Grid = 4,

    /// <summary>A column stepping down, every card's top edge showing (solitaire).</summary>
    Cascade = 5,
}

/// <summary>Which cards a player may take from a cell by hand.</summary>
public enum CellTakeEnum
{
    /// <summary>Only the top card (the default).</summary>
    Top = 0,

    /// <summary>Any card in the cell: the hand move names the card.</summary>
    Any = 1,
}

/// <summary>v0.55: whether a cell draws its outline and name while it holds no card. Looks only.</summary>
public enum CellOutlineEnum
{
    /// <summary>On the cells players use themselves (<see cref="PlayerCells"/>), the default.</summary>
    Auto = 0,
    Always = 1,
    Never = 2,
}

/// <summary>v0.61: where the last card of a messy pile (<see cref="CellLayoutEnum.Scatter"/>) lies. Looks only.</summary>
public enum CellLastCardEnum
{
    /// <summary>In the middle of the cell, nearly straight (the default).</summary>
    Middle = 0,

    /// <summary>Anywhere in the cell, somewhere else each time another card becomes the last one (<see cref="CardSpots"/>).</summary>
    Anywhere = 1,
}

public static class CellLayouts
{
    /// <summary>How many of a cell's cards players receive for a layout (from the top).</summary>
    public static int ShownCount(CellLayoutEnum layout) => layout switch
    {
        CellLayoutEnum.Pile => 1,
        // Every spread-out layout gets all its cards: a scattered pile keeps the cards under the newest ones.
        _ => MaxShown,
    };

    /// <summary>The most cards a spread-out cell sends (a sane cap for a whole deck dropped in one).</summary>
    public const int MaxShown = 60;

    /// <summary>Shows more than its top card.</summary>
    public static bool ShowsSeveral(CellLayoutEnum layout) => ShownCount(layout) > 1;

    /// <summary>A layout from its JSON name (any case); null or empty is the default, Pile.</summary>
    public static bool TryParseLayout(string? text, out CellLayoutEnum layout)
    {
        layout = CellLayoutEnum.Pile;
        if (string.IsNullOrWhiteSpace(text)) return true;
        return Enum.TryParse(text.Trim(), true, out layout) && Enum.IsDefined(layout);
    }

    /// <summary>A take setting from its JSON name (any case); null or empty is the default, Top.</summary>
    public static bool TryParseTake(string? text, out CellTakeEnum take)
    {
        take = CellTakeEnum.Top;
        if (string.IsNullOrWhiteSpace(text)) return true;
        return Enum.TryParse(text.Trim(), true, out take) && Enum.IsDefined(take);
    }

    /// <summary>An outline setting from its JSON name (any case); null or empty is the default, Auto.</summary>
    public static bool TryParseOutline(string? text, out CellOutlineEnum outline)
    {
        outline = CellOutlineEnum.Auto;
        if (string.IsNullOrWhiteSpace(text)) return true;
        return Enum.TryParse(text.Trim(), true, out outline) && Enum.IsDefined(outline);
    }

    /// <summary>Where the last card lies, from its JSON name (any case); null or empty is the default, Middle.</summary>
    public static bool TryParseLastCard(string? text, out CellLastCardEnum lastCard)
    {
        lastCard = CellLastCardEnum.Middle;
        if (string.IsNullOrWhiteSpace(text)) return true;
        return Enum.TryParse(text.Trim(), true, out lastCard) && Enum.IsDefined(lastCard);
    }

    public static string Name(CellLayoutEnum layout) => layout.ToString().ToLowerInvariant();
    public static string Name(CellTakeEnum take) => take.ToString().ToLowerInvariant();
    public static string Name(CellLastCardEnum lastCard) => lastCard.ToString().ToLowerInvariant();
}

/// <summary>One merged area: the cell that keeps its id and the rectangle it covers.</summary>
public record CellArea(int Cell, int Columns, int Rows, List<int> Covered);

/// <summary>
/// Works out the merged areas of a grid: a cell with <c>MergeTo</c> covers the rectangle from itself (top-left
/// corner) to that cell (bottom-right corner). Used by the room (to build the board) and by the checker, so both
/// accept and refuse exactly the same areas.
/// </summary>
public static class CellAreas
{
    public record Result(List<CellArea> Areas, List<string> Problems);

    public static Result Resolve(int width, int height, IReadOnlyDictionary<int, CreateNamespace.GridItem> grid)
    {
        var areas = new List<CellArea>();
        var problems = new List<string>();
        var taken = new Dictionary<int, int>(); // square -> the merged cell that covers it
        if (width <= 0 || height <= 0) return new Result(areas, problems);

        foreach (var (id, item) in grid.OrderBy(kv => kv.Key))
        {
            if (item.MergeTo is not { } last || last == id) continue;
            var size = width * height;
            var name = $"Merged cell {id} (to {last})";
            if (id < 0 || id >= size || last < 0 || last >= size)
            {
                problems.Add($"{name}: both corners must be cells on the {width}x{height} board.");
                continue;
            }

            int row = id / width, column = id % width, lastRow = last / width, lastColumn = last % width;
            if (lastRow < row || lastColumn < column)
            {
                problems.Add($"{name}: the first cell must be the top-left corner and the second the " +
                             $"bottom-right one (cell {last} is {(lastRow < row ? "above" : "left of")} cell {id}).");
                continue;
            }

            var squares = new List<int>();
            for (var r = row; r <= lastRow; r++)
            for (var c = column; c <= lastColumn; c++)
                squares.Add(r * width + c);

            if (squares.Any(s => taken.ContainsKey(s)))
            {
                var s = squares.First(sq => taken.ContainsKey(sq));
                problems.Add($"{name} overlaps merged cell {taken[s]} at cell {s}.");
                continue;
            }

            foreach (var s in squares) taken[s] = id;
            areas.Add(new CellArea(id, lastColumn - column + 1, lastRow - row + 1, squares.Where(s => s != id).ToList()));
        }

        return new Result(areas, problems);
    }
}

using System.Text;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Engine.Cells;
using CreateNamespace = Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Services;

public class CardContainerService
{
    private List<GridItem> _grid;
    private int _height;
    private int _width;

    public CardContainerService(Room room)
    {
        _grid = room.Grid;
    }

    /// <summary>
    /// Puts the starting deck on its cell: card ids 1, 2, 3... in deck order. A card whose value or suit isn't one
    /// of the game's choices is refused (ArgumentException, in words).
    /// </summary>
    public void SetStartingDeck(List<CreateNamespace.Card> startingDeck, int startingPosition = 0,
        Card_Game_Engine.Engine.Variables.CardColumns? columns = null)
    {
        // Validate that the grid has been initialized and position is valid
        if (_grid == null || _grid.Count == 0)
        {
            throw new InvalidOperationException(
                "Grid must be initialized before setting starting deck. Call ClearAndCreateEmptyGrid first.");
        }

        if (startingPosition < 0 || startingPosition >= _grid.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(startingPosition),
                $"Starting position {startingPosition} is out of range. Grid has {_grid.Count} items.");
        }

        columns ??= Card_Game_Engine.Engine.Variables.CardColumns.Standard;
        foreach (var (card, index) in startingDeck.Select((c, i) => (c, i)))
        {
            if (columns.Rank is { } rank && rank.Options.All(o => o.Id != card.Value))
                throw new ArgumentException(
                    $"Card {index + 1} of the deck has the value {card.Value}, which isn't one of this game's " +
                    $"{rank.Name} choices ({string.Join(", ", rank.Options.Select(o => $"{o.Id} {o.Name}"))}).");
            if (columns.Suit is { } suit && suit.Options.All(o => o.Id != card.Suit))
                throw new ArgumentException(
                    $"Card {index + 1} of the deck has the suit {card.Suit}, which isn't one of this game's " +
                    $"{suit.Name} choices ({string.Join(", ", suit.Options.Select(o => $"{o.Id} {o.Name}"))}).");
        }

        _grid[startingPosition].Cards = startingDeck
            .Select((createCard, index) => createCard.ToGlobalCard(index + 1, columns, CardVisibilityEnum.Cell))
            .ToList();
    }

    public List<GridItem> DeepCopy()
    {
        return _grid.Select(item => item.DeepCopy()).ToList();
    }

    /// <summary>The copies <see cref="Frozen"/> made last.</summary>
    private List<GridItem>? _frozen;

    /// <summary>
    /// v0.58: the table as it is now, to look back at and never to change: cells that didn't change since the last time
    /// are the same copies.
    /// </summary>
    public List<GridItem> Frozen()
    {
        var last = _frozen?.Count == _grid.Count ? _frozen : null;
        var now = new List<GridItem>(_grid.Count);
        for (var i = 0; i < _grid.Count; i++)
            now.Add(last != null && last[i].Same(_grid[i]) ? last[i] : _grid[i].DeepCopy());
        return _frozen = now;
    }

    /// <summary>v0.61: some cell's last card lies anywhere (<see cref="GridItem.Spots"/>); most games have none.</summary>
    public bool HasSpots { get; private set; }

    /// <summary>
    /// Builds the empty board: every cell with its visibility, label, layout and take setting, then the merged
    /// areas (a merged cell spans its rectangle, the squares it covers become unused). Returns the setup problems
    /// to report to the host (a bad layout name, an area off the board or overlapping another); the cell then
    /// keeps the default.
    /// </summary>
    public List<string> ClearAndCreateEmptyGrid(int width, int height, Dictionary<int, CreateNamespace.GridItem> createGrid)
    {
        var problems = new List<string>();
        _width = width;
        _height = height;
        _grid.Clear();
        foreach (var i in Enumerable.Range(1, height))
        {
            foreach (var j in Enumerable.Range(1, width))
            {
                var gridItem = createGrid.GetValueOrDefault(_grid.Count);
                var cell = new GridItem(_grid.Count, gridItem?.Visibility, gridItem?.VisibleTo,
                    gridItem?.VisibleToTeams) { Label = gridItem?.Label, Unused = gridItem?.Unused ?? false };
                if (CellLayouts.TryParseLayout(gridItem?.Layout, out var layout)) cell.Layout = layout;
                else problems.Add($"Cell {cell.Id}: \"{gridItem!.Layout}\" is not a layout (pile, scatter, fan, row, grid, cascade).");
                if (CellLayouts.TryParseLastCard(gridItem?.LastCard, out var lastCard)) cell.LastCard = lastCard;
                else problems.Add($"Cell {cell.Id}: lastCard is \"{gridItem!.LastCard}\"; it can be middle or anywhere.");
                if (cell is { Layout: CellLayoutEnum.Scatter, LastCard: CellLastCardEnum.Anywhere }) cell.Spots = new CardSpots();
                if (CellLayouts.TryParseTake(gridItem?.Take, out var take)) cell.Take = take;
                else problems.Add($"Cell {cell.Id}: take is \"{gridItem!.Take}\"; it can be top or any.");
                cell.Reorder = gridItem?.Reorder == true;
                if (CellLayouts.TryParseOutline(gridItem?.Outline, out var outline)) cell.Outline = outline;
                else problems.Add($"Cell {cell.Id}: outline is \"{gridItem!.Outline}\"; it can be always or never (leave it out for automatic).");
                cell.ShownWhen = string.IsNullOrWhiteSpace(gridItem?.ShownWhen) ? null : gridItem.ShownWhen.Trim();
                _grid.Add(cell);
            }
        }

        HasSpots = _grid.Any(cell => cell.Spots != null);
        var areas = CellAreas.Resolve(width, height, createGrid);
        problems.AddRange(areas.Problems);
        foreach (var area in areas.Areas)
        {
            _grid[area.Cell].SpanColumns = area.Columns;
            _grid[area.Cell].SpanRows = area.Rows;
            foreach (var square in area.Covered)
            {
                _grid[square].Unused = true;
                _grid[square].CoveredBy = area.Cell;
            }
        }

        return problems;
    }

    public override string ToString()
    {
        var builder = new StringBuilder();
        foreach (var item in _grid)
        {
            builder.AppendLine(
                $"{item.Id}: [{string.Join(", ", item.Cards.Select(card => $"Id: {card.Id}"))}]");
        }

        return builder.ToString();
    }

    /// <summary>v0.58: the board's size as another room has it (a pretend room, whose cells come from a saved state).</summary>
    internal void SizeOf(CardContainerService other) => (_width, _height) = (other._width, other._height);

    public int GetWidth()
    {
        return _width;
    }

    public int GetHeight()
    {
        return _height;
    }
}
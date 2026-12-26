namespace Card_Game_Engine.Models.Global.Classes;

public class GridTransferItem
{
    public int Id { get; set; }

    /// <summary>
    /// v0.39, Fill the table: this viewer's board draws the cell's cards bigger than the table's one card size (the
    /// game's board.biggerCards: by default a cell only this viewer may see, their hand).
    /// </summary>
    public bool Mine { get; set; }

    /// <summary>
    /// v0.42: the player this cell belongs to: the one player (or the one member of a team) who may see its cards
    /// while the others may not (a hand). Null for every other cell. The table puts that player's plate beside it.
    /// </summary>
    public int? OwnerId { get; set; }
    public CardTransfer? TopCard { get; set; } // Holds the top card at this grid position

    /// <summary>
    /// For layouts that show several cards (scatter, fan, row, grid, cascade): the cards from the top down, as many
    /// as the layout shows, each face up or face down for this viewer. Null for a pile (only TopCard).
    /// </summary>
    public List<CardTransfer>? Cards { get; set; }

    /// <summary>How many cards the cell holds (everyone may know a pile's size, as on a real table).</summary>
    public int Count { get; set; }

    /// <summary>The cell's label, if the creator gave it one.</summary>
    public string? Label { get; set; }

    /// <summary>The game doesn't use this cell: the board leaves it empty and blank.</summary>
    public bool Unused { get; set; }

    /// <summary>Area: the board columns and rows this cell is drawn over (1x1 unless merged).</summary>
    public int SpanColumns { get; set; } = 1;

    public int SpanRows { get; set; } = 1;

    /// <summary>The merged cell drawn over this square (the board doesn't draw the square itself).</summary>
    public int? CoveredBy { get; set; }

    /// <summary>Layout name (scatter, fan, row, grid, cascade); null = pile.</summary>
    public string? Layout { get; set; }

    /// <summary>"any" when a player may take any card (the board lets them pick one); null = top card.</summary>
    public string? Take { get; set; }

    /// <summary>v0.39: this viewer may drag the cell's cards into their own order (the cell's Reorder, and they see it).</summary>
    public bool CanReorder { get; set; }

    /// <summary>v0.55: while it holds no card the board draws neither its outline nor its name (its Outline setting).</summary>
    public bool Quiet { get; set; }

    /// <summary>v0.59: this viewer's board doesn't show the cell now (its ShownWhen); its place stays empty.</summary>
    public bool Hidden { get; set; }
}

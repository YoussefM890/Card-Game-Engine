using System.Text.Json.Serialization;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// One square of the board as one viewer sees it. What is nothing special (no card, no label, not hidden) isn't sent: a game that
/// goes on by itself sends the whole board several times a second, and most of a big one is empty squares.
/// </summary>
public class GridTransferItem
{
    public int Id { get; set; }

    /// <summary>
    /// v0.39, Fill the table: this viewer's board draws the cell's cards bigger than the table's one card size (the
    /// game's board.biggerCards: by default a cell only this viewer may see, their hand).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Mine { get; set; }

    /// <summary>
    /// v0.42: the player this cell belongs to: the one player (or the one member of a team) who may see its cards
    /// while the others may not (a hand). Null for every other cell. The table puts that player's plate beside it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? OwnerId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CardTransfer? TopCard { get; set; } // Holds the top card at this grid position

    /// <summary>
    /// For layouts that show several cards (scatter, fan, row, grid, cascade): the cards from the top down, as many
    /// as the layout shows, each face up or face down for this viewer. Null for a pile (only TopCard).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public List<CardTransfer>? Cards { get; set; }

    /// <summary>
    /// v0.61: of a pile, the cards this viewer sees under its top one, from the top down: what lies on them has nothing behind it
    /// (<see cref="Card_Game_Engine.Engine.Cells.SeeThrough"/>). Each face up or face down for this viewer; null: none.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<CardTransfer>? Under { get; set; }

    /// <summary>How many cards the cell holds (everyone may know a pile's size, as on a real table).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Count { get; set; }

    /// <summary>The cell's label, if the creator gave it one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Label { get; set; }

    /// <summary>The game doesn't use this cell: the board leaves it empty and blank.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Unused { get; set; }

    /// <summary>Area: the board columns and rows this cell is drawn over (1x1 unless merged).</summary>
    [JsonIgnore]
    public int SpanColumns { get; set; } = 1;

    [JsonIgnore]
    public int SpanRows { get; set; } = 1;

    [JsonPropertyName("spanColumns"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WiderThanOne => SpanColumns > 1 ? SpanColumns : null;

    [JsonPropertyName("spanRows"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? HigherThanOne => SpanRows > 1 ? SpanRows : null;

    /// <summary>The merged cell drawn over this square (the board doesn't draw the square itself).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? CoveredBy { get; set; }

    /// <summary>Layout name (scatter, fan, row, grid, cascade); null = pile.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Layout { get; set; }

    /// <summary>v0.61: "anywhere" when the last card of a messy pile lies anywhere in the cell (each card then says where, CardTransfer.At); null = in the middle.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LastCard { get; set; }

    /// <summary>"any" when a player may take any card (the board lets them pick one); null = top card.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Take { get; set; }

    /// <summary>v0.39: this viewer may drag the cell's cards into their own order (the cell's Reorder, and they see it).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanReorder { get; set; }

    /// <summary>v0.55: while it holds no card the board draws neither its outline nor its name (its Outline setting).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Quiet { get; set; }

    /// <summary>v0.59: this viewer's board doesn't show the cell now (its ShownWhen); its place stays empty.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hidden { get; set; }
}

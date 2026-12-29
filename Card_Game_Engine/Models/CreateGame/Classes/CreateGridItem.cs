using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.CreateGame.Classes;

public class GridItem
{
    public int Id { get; set; }
    /// <summary>Who sees the cell's cards. A cell that doesn't say is seen by everyone.</summary>
    private GridItemVisibility? _visibility;

    /// <summary>Who sees the cards here. A cell that says nothing is face up for everyone.</summary>
    public GridItemVisibility Visibility
    {
        get => _visibility ?? GridItemVisibility.Visible;
        set => _visibility = value;
    }

    /// <summary>Whether the game said who sees this cell (the checker asks for it on cells the game uses).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool VisibilitySet => _visibility.HasValue;
    public List<int> VisibleTo { get; set; } = new();

    /// <summary>Teams whose members see this cell (Specific visibility), besides the VisibleTo players.</summary>
    public List<int> VisibleToTeams { get; set; } = new();

    /// <summary>A short name shown on the cell, e.g. "Draw pile" or "Alice's hand".</summary>
    public string? Label { get; set; }

    /// <summary>
    /// v0.54: the cell's name in code (one word), when it is not the one worked out from its label or place (see
    /// Engine/Code). Never shown to people; left out of the file when empty.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>A cell the game doesn't use: hidden on the board and never a place to move cards to.</summary>
    public bool Unused { get; set; }

    /// <summary>
    /// Area: this cell covers the rectangle from itself (top-left) to this cell (bottom-right) and is drawn over
    /// all of it. Still one cell; the other squares are covered (unused). JSON shortcut: "60-72": {"merged": true}.
    /// </summary>
    public int? MergeTo { get; set; }

    /// <summary>Layout: how the cards are drawn: pile (default), scatter, fan, row, grid, cascade. Looks only.</summary>
    public string? Layout { get; set; }

    /// <summary>
    /// v0.61, The last card (only a Scatter has one): middle (default), or anywhere: it lies somewhere in the cell, somewhere
    /// else each time another card becomes the last one, and at the same spot for everybody. Looks only.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LastCard { get; set; }

    /// <summary>Take: which cards a player may take by hand: top (default) or any.</summary>
    public string? Take { get; set; }

    /// <summary>
    /// Reorder (v0.39): the players who see this cell's cards may drag them into their own order. Saved on the
    /// server and seen by everyone (as backs, where they can't see the faces). Not a move: no rule sees it.
    /// </summary>
    public bool? Reorder { get; set; }

    /// <summary>
    /// v0.55, Outline when empty: whether the empty cell shows its outline and name. Left out = by itself (only where
    /// players take, put or pick cards), always, or never. Looks only.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Outline { get; set; }

    /// <summary>
    /// v0.59, Shown: a formula; a player's board shows the cell only while it is true (game.Phase = Vault). "me" is the
    /// player who looks. Left out = always. Looks only: its place stays empty, moves and who sees its cards stay as they are.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ShownWhen { get; set; }
}

using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.CreateGame.Classes;

public class GridItem
{
    public int Id { get; set; }
    public GridItemVisibility Visibility { get; set; }
    public List<int> VisibleTo { get; set; } = new();

    /// <summary>Teams whose members see this cell (Specific visibility), besides the VisibleTo players.</summary>
    public List<int> VisibleToTeams { get; set; } = new();

    /// <summary>A short name shown on the cell, e.g. "Draw pile" or "Alice's hand".</summary>
    public string? Label { get; set; }

    /// <summary>A cell the game doesn't use: hidden on the board and never a place to move cards to.</summary>
    public bool Unused { get; set; }
}
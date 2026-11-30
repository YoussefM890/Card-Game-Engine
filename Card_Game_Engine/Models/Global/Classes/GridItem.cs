using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class GridItem
{
    public GridItem(int id, GridItemVisibility? visibility = null, List<int>? visibleTo = null,
        List<int>? visibleToTeams = null)
    {
        Id = id;
        Cards = new List<Card>();
        Visibility = visibility ?? GridItemVisibility.Visible;
        VisibleTo = visibleTo ?? new List<int>();
        VisibleToTeams = visibleToTeams ?? new List<int>();
    }

    public int Id { get; set; }
    public List<Card> Cards { get; set; } // Holds the cards at this grid position
    public GridItemVisibility Visibility { get; set; } // Is this grid item visible to the player
    public List<int> VisibleTo { get; set; }

    /// <summary>Teams whose members see this cell (Specific visibility), besides the VisibleTo players.</summary>
    public List<int> VisibleToTeams { get; set; }

    /// <summary>A short name shown on the cell, e.g. "Draw pile".</summary>
    public string? Label { get; set; }

    /// <summary>A cell the game doesn't use: hidden on the board and never a place to move cards to.</summary>
    public bool Unused { get; set; }


    public GridItem DeepCopy()
    {
        var newGridItem = new GridItem(Id, Visibility, new List<int>(VisibleTo), new List<int>(VisibleToTeams))
        {
            Label = Label,
            Unused = Unused,
        };
        foreach (var card in Cards)
        {
            newGridItem.Cards.Add(new Card(card.Id, card.FaceValue, card.Suit, card.Name, card.Visibility,
                card.IsPlayable)
            {
                VisibleTo = new List<int>(card.VisibleTo),
                VisibleToTeams = new List<int>(card.VisibleToTeams),
                PinnedValues = card.PinnedValues, // fixed for the whole game: shared, never changed
            });
        }

        return newGridItem;
    }
}
using Card_Game_Engine.Engine.Cells;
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

    /// <summary>
    /// A cell the game doesn't use: hidden on the board and never a place to move cards to. Squares covered by a
    /// merged cell are unused too (see <see cref="CoveredBy"/>).
    /// </summary>
    public bool Unused { get; set; }

    /// <summary>Area: how many board columns and rows this cell is drawn over (1x1 unless merged).</summary>
    public int SpanColumns { get; set; } = 1;

    public int SpanRows { get; set; } = 1;

    /// <summary>The merged cell that covers this square (it is then unused), or null.</summary>
    public int? CoveredBy { get; set; }

    /// <summary>How the cards are drawn (looks only).</summary>
    public CellLayoutEnum Layout { get; set; }

    /// <summary>Which cards a player may take by hand.</summary>
    public CellTakeEnum Take { get; set; }

    /// <summary>The players who see the cards may drag them into their own order (v0.39).</summary>
    public bool Reorder { get; set; }

    /// <summary>Whether it shows its outline and name while empty (v0.55, looks only).</summary>
    public CellOutlineEnum Outline { get; set; }

    public GridItem DeepCopy()
    {
        var newGridItem = new GridItem(Id, Visibility, new List<int>(VisibleTo), new List<int>(VisibleToTeams))
        {
            Label = Label,
            Unused = Unused,
            SpanColumns = SpanColumns,
            SpanRows = SpanRows,
            CoveredBy = CoveredBy,
            Layout = Layout,
            Take = Take,
            Reorder = Reorder,
            Outline = Outline,
        };
        foreach (var card in Cards)
        {
            newGridItem.Cards.Add(new Card(card.Id, card.FaceValue, card.Suit, card.Name, card.Visibility,
                card.IsPlayable)
            {
                VisibleTo = new List<int>(card.VisibleTo),
                VisibleToTeams = new List<int>(card.VisibleToTeams),
                PinnedValues = card.PinnedValues, // fixed for the whole game: shared, never changed
                Face = card.Face,
                Behind = card.Behind,
                ShowName = card.ShowName,
                Info = card.Info,
                Shows = card.Shows, // written new each time, never changed in place
            });
        }

        return newGridItem;
    }
}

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

    /// <summary>Where the last card of a messy pile lies (v0.61, looks only).</summary>
    public CellLastCardEnum LastCard { get; set; }

    /// <summary>
    /// v0.61: where each card lies when the last one lies anywhere; null: the layout says it. Part of the table (an undo
    /// brings the same spots back), but no rule reads it.
    /// </summary>
    public CardSpots? Spots { get; set; }

    /// <summary>Which cards a player may take by hand.</summary>
    public CellTakeEnum Take { get; set; }

    /// <summary>The players who see the cards may drag them into their own order (v0.39).</summary>
    public bool Reorder { get; set; }

    /// <summary>Whether it shows its outline and name while empty (v0.55, looks only).</summary>
    public CellOutlineEnum Outline { get; set; }

    /// <summary>A player's board shows it only while this formula is true (v0.59, looks only); null: always.</summary>
    public string? ShownWhen { get; set; }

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
            LastCard = LastCard,
            Spots = Spots?.Copy(),
            Take = Take,
            Reorder = Reorder,
            Outline = Outline,
            ShownWhen = ShownWhen,
        };
        newGridItem.Cards.Capacity = Cards.Count;
        foreach (var card in Cards) newGridItem.Cards.Add(card.Copy());

        return newGridItem;
    }

    /// <summary>
    /// v0.58: whether a copy still is what <see cref="DeepCopy"/> would make now. What the table was before an action is
    /// kept for the rules; most actions touch one or two cells, so the copies of the others are used again.
    /// </summary>
    public bool Same(GridItem other)
    {
        if (Cards.Count != other.Cards.Count || Id != other.Id || Visibility != other.Visibility || Unused != other.Unused ||
            SpanColumns != other.SpanColumns || SpanRows != other.SpanRows || CoveredBy != other.CoveredBy ||
            Layout != other.Layout || LastCard != other.LastCard || !CardSpots.Same(Spots, other.Spots) || Take != other.Take || Reorder != other.Reorder || Outline != other.Outline || ShownWhen != other.ShownWhen ||
            Label != other.Label || !Same(VisibleTo, other.VisibleTo) || !Same(VisibleToTeams, other.VisibleToTeams))
            return false;
        for (var i = 0; i < Cards.Count; i++)
            if (!Cards[i].Same(other.Cards[i]))
                return false;
        return true;
    }

    internal static bool Same(List<int> a, List<int> b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (a[i] != b[i])
                return false;
        return true;
    }
}

using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;

namespace Card_Game_Engine.Models.Global.Classes.Actions;

public class MoveCardAction
{
    public MoveCardAction(int? fromPosition, List<int>? fromPositions, int? toPosition, List<int>? toPositions,
        int cardCount, VisibilityOptionEnum cardVisibility)
    {
        FromPosition = fromPosition;
        FromPositions = fromPositions;
        ToPosition = toPosition;
        ToPositions = toPositions;
        CardCount = cardCount;
        CardVisibility = cardVisibility;
    }

    public List<int>? FromPositions { get; set; }
    public int? FromPosition { get; set; }
    public int? ToPosition { get; set; }
    public List<int>? ToPositions { get; set; }
    public int CardCount { get; set; }
    public VisibilityOptionEnum CardVisibility { get; set; }

    /// <summary>v0.56: how the cards leave, travel and land on the board (looks only).</summary>
    public Card_Game_Engine.Engine.Looks.MoveLook Look { get; set; } = Card_Game_Engine.Engine.Looks.MoveLook.Automatic;

    /// <summary>
    /// v0.56: the cards of one step are moved cell by cell (the cards of a pick): every cell they come from, and whether these
    /// are its first ones. Null and true: this is all of the step.
    /// </summary>
    public List<int>? AllFrom { get; set; }

    public bool First { get; set; } = true;

    /// <summary>v0.56: a card dropped by hand at a chosen place of the one To cell (0 = the top). Null = on top.</summary>
    public int? Place { get; set; }

    /// <summary>When set (either list), the cards become visible only to these players and teams.</summary>
    public List<int>? VisibleTo { get; set; }

    public List<int>? VisibleToTeams { get; set; }

    /// <summary>Move exactly this card (by id) from the one From cell; set by hand moves. Null = from the top.</summary>
    public int? CardId { get; set; }

    /// <summary>
    /// Move exactly these cards (by id, in this order) from the one From cell: the cards of a pick (v0.38). Cards
    /// that are no longer there are left out.
    /// </summary>
    public List<int>? CardIds { get; set; }

    /// <summary>The top cards that stay where they are: the cards moved are taken from under them.</summary>
    public int Leave { get; set; }

    /// <summary>
    /// Only cards this says yes to are moved (card, the cell it is in), from the top down; others stay where they
    /// are. Null = every card, from the top (as before v0.35).
    /// </summary>
    public Func<Card_Game_Engine.Models.Global.Classes.Card, int, bool>? Which { get; set; }
}
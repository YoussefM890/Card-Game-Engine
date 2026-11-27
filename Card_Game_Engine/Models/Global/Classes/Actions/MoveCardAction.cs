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

    /// <summary>When set (either list), the cards become visible only to these players and teams.</summary>
    public List<int>? VisibleTo { get; set; }

    public List<int>? VisibleToTeams { get; set; }
}
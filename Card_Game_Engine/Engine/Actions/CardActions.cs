using Card_Game_Engine.Models.Global.Classes.Actions;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

public class ShuffleDeckAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ShuffleDeck, Key = "shuffleDeck", Display = "Shuffle Deck", Sentence = "Shuffle the cards at {atPositions}",
        Description = "Shuffles the cards at the given positions.",
        Parameters = new()
        {
            new() { Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions", Type = ParameterTypeEnum.Positions },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var grid = context.Room.Grid;
        var positionsString = RetrievalUtils.GetStringParameterValue(action.Parameters, P.AtPositions);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Invalid ShuffleDeck action parameters.",
            positionsString);
        var positions = ParsingUtils.CsvToIntList(positionsString, "Shuffle Deck At Positions");
        ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid ShuffleDeck action parameters.", grid,
            positions!.ToArray());
        context.Functions.ShuffleDeck(positions!);
    }
}

public class MoveCardActionHandler : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.MoveCard, Key = "moveCard", Display = "Move Cards", Sentence = "Move {cardCount} card(s) from {fromPosition}{fromPositions} to {toPosition}{toPositions}[, {visibility}][, visible to {visibleTo}][ {visibleToTeams}]",
        Description = "Moves cards from one or more positions to one or more positions.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.FromPosition, Key = "fromPosition", Display = "From Position",
                CannotBeUsedWith = new() { (int)P.FromPositions },
            },
            new()
            {
                Id = (int)P.FromPositions, Key = "fromPositions", Display = "From Positions",
                Type = ParameterTypeEnum.Positions,
                CannotBeUsedWith = new() { (int)P.FromPosition, (int)P.ToPositions },
            },
            new()
            {
                Id = (int)P.ToPosition, Key = "toPosition", Display = "To Position",
                CannotBeUsedWith = new() { (int)P.ToPositions },
            },
            new()
            {
                Id = (int)P.ToPositions, Key = "toPositions", Display = "To Positions",
                Type = ParameterTypeEnum.Positions,
                CannotBeUsedWith = new() { (int)P.ToPosition, (int)P.FromPositions },
            },
            new()
            {
                Id = (int)P.CardCount, Key = "cardCount", Display = "Card Count (default is 1)",
                Description = "Number of cards to move (0 to move all)", Default = "1",
            },
            new()
            {
                Id = (int)P.Visibility, Key = "visibility", Display = "Visibility (default is Cell)",
                Type = ParameterTypeEnum.Select, Default = "1",
                CannotBeUsedWith = new() { (int)P.VisibleTo, (int)P.VisibleToTeams },
                Options = new()
                {
                    new("0", "Keep", "Keep the same visibility as the card had before the action"),
                    new("1", "Cell", "Set the visibility of the card to the visibility of the cell"),
                    new("2", "Visible", "Visible to all players"),
                    new("3", "Hidden", "Hidden from all players"),
                    new("4", "Only the mover", "Visible only to the player who moved it"),
                    new("5", "Mover's team", "Visible to everyone on the mover's team"),
                },
            },
            new()
            {
                Id = (int)P.VisibleTo, Key = "visibleTo", Display = "Visible To",
                Description = "Players who can see the card after the action (hidden to others)",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
                CannotBeUsedWith = new() { (int)P.Visibility },
            },
            new()
            {
                Id = (int)P.VisibleToTeams, Key = "visibleToTeams", Display = "Visible To Teams",
                Description = "Teams whose members can see the card after the action (hidden to others)",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams,
                CannotBeUsedWith = new() { (int)P.Visibility }, Module = Modules.Teams,
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var grid = context.Room.Grid;
        var parameters = action.Parameters;
        var fromPosition = RetrievalUtils.GetIntParameterValue(parameters, P.FromPosition);
        var fromPositionsString = RetrievalUtils.GetStringParameterValue(parameters, P.FromPositions);
        var toPosition = RetrievalUtils.GetIntParameterValue(parameters, P.ToPosition);
        var toPositionsString = RetrievalUtils.GetStringParameterValue(parameters, P.ToPositions);
        var cardCount = RetrievalUtils.GetIntParameterValue(parameters, P.CardCount, 1);
        var visibility = RetrievalUtils.GetIntParameterValue(parameters, P.Visibility,
            (int)VisibilityOptionEnum.Cell);

        ExceptionHandlingUtils.ThrowExceptionIfAllFalse(
            "Specify either FromPosition or FromPositions for MoveCard action.",
            fromPosition.HasValue, !string.IsNullOrEmpty(fromPositionsString));
        ExceptionHandlingUtils.ThrowExceptionIfAllFalse("Specify either ToPosition or ToPositions for MoveCard action.",
            toPosition.HasValue, !string.IsNullOrEmpty(toPositionsString));

        var fromPositions = ParsingUtils.CsvToIntList(fromPositionsString, "FromPositions");
        var toPositions = ParsingUtils.CsvToIntList(toPositionsString, "ToPositions");

        if (fromPosition.HasValue)
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid FromPosition for MoveCard action.",
                grid, fromPosition.Value);
        else
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid FromPositions for MoveCard action.",
                grid, fromPositions!.ToArray());

        if (toPosition.HasValue)
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid ToPosition for MoveCard action.",
                grid, toPosition.Value);
        else
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid ToPositions for MoveCard action.",
                grid, toPositions!.ToArray());

        var actionParams = new MoveCardAction(fromPosition, fromPositions, toPosition, toPositions,
            cardCount!.Value, (VisibilityOptionEnum)visibility!)
        {
            VisibleTo = ParsingUtils.CsvToIntList(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleTo)),
            VisibleToTeams =
                ParsingUtils.CsvToIntList(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleToTeams)),
        };
        context.Functions.MoveCards(actionParams, context.UserId);
    }
}

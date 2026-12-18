using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// Changes who sees cards where they lie (v0.38): flip a card face up or down, show it to one player, peek
/// (Turn Cards for the mover, Pause, Turn Cards back). The cards don't move and keep their order. At takes cells
/// (every card there) or Cards variables (game.Played: exactly those cards, a player action's pick). On the board each
/// card turns over in place, for the viewers whose view of it changes.
/// </summary>
public class TurnCardsAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.TurnCards, Key = "turnCards", Display = "Turn Cards",
        Sentence = "Turn the cards at {atPositions}[ where {which}]: {visibility}[visible to {visibleTo}][, visible to team {visibleToTeams}]",
        Required = new() { new[] { (int)P.AtPositions } },
        Description = "Changes who sees cards where they lie: flip them face up or face down, or show them to " +
                      "some players only. The cards don't move. A peek is Turn Cards (Only the mover), Pause, " +
                      "Turn Cards (Cell).",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions",
                Description = "Cells (every card there), or Cards variables such as game.Played (exactly those cards).",
                Type = ParameterTypeEnum.Positions,
            },
            new()
            {
                Id = (int)P.Which, Key = "which", Display = "Which Cards",
                Description = "Only cards this condition holds for are turned; this is each card (this.rank, " +
                              "this.suit, this.Strength). Empty: every card.",
                Type = ParameterTypeEnum.Formula,
            },
            new()
            {
                Id = (int)P.Visibility, Key = "visibility", Display = "Visibility (default is Visible)",
                Type = ParameterTypeEnum.Select, Default = "2",
                CannotBeUsedWith = new() { (int)P.VisibleTo, (int)P.VisibleToTeams },
                Options = new()
                {
                    new("2", "Visible", "Face up for all players"),
                    new("3", "Hidden", "Face down for all players"),
                    new("1", "Cell", "As the cell says (turns a card back after a peek)"),
                    new("4", "Only the mover", "Visible only to the player who did it"),
                    new("5", "Mover's team", "Visible to everyone on that player's team"),
                },
            },
            new()
            {
                Id = (int)P.VisibleTo, Key = "visibleTo", Display = "Visible To Players",
                Description = "Players who see the cards afterwards (hidden to others): ids, names, me, or a Player " +
                              "variable such as game.Player. Adds up with Visible To " +
                              "Teams; both replace Visibility.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
                CannotBeUsedWith = new() { (int)P.Visibility },
            },
            new()
            {
                Id = (int)P.VisibleToTeams, Key = "visibleToTeams", Display = "Visible To Teams",
                Description = "Teams whose members see the cards afterwards (hidden to others).",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams,
                CannotBeUsedWith = new() { (int)P.Visibility }, Module = Modules.Teams,
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var grid = room.Grid;
        var parameters = action.Parameters;
        var at = RetrievalUtils.GetStringParameterValue(parameters, P.AtPositions);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Turn Cards needs At Positions.", at);
        var formulas = VariableActionParams.Formulas(context);
        var visibility = (VisibilityOptionEnum)(RetrievalUtils.GetIntParameterValue(parameters, P.Visibility,
            (int)VisibilityOptionEnum.Visible) ?? (int)VisibilityOptionEnum.Visible);
        if (visibility == VisibilityOptionEnum.Keep) visibility = VisibilityOptionEnum.Cell;
        // v0.46: ids, names, "me" or worked out (game.Player, a table's column), as Set Variable's players
        var visibleTo = VariableActionParams.PlayerIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleTo), room, context);
        var visibleToTeams = VariableActionParams.TeamIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleToTeams), context);
        var which = RetrievalUtils.GetStringParameterValue(parameters, P.Which);
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;

        // Every card first (a broken setting stops the action before anything turns)
        var cards = new List<(Card Card, int Cell)>();
        var (numbers, given) = PickCells.Mixed(at, formulas, "Turn Cards: At Positions");
        // v0.47: cards a formula answered with turn wherever they lie now
        cards.AddRange(given.Select(c => (c, CardLists.CellOf(c.Id, grid))));
        foreach (var number in numbers)
        {
            if (CardLists.IsNumber(number))
            {
                cards.AddRange(formulas.CardsAt(number, "Turn Cards").Select(c => (c, CardLists.CellOf(c.Id, grid))));
                continue;
            }

            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId(
                $"Turn Cards: At Positions \"{at}\" has a cell that is not on the board.", grid, number);
            cards.AddRange(grid[number].Cards.Select(c => (c, number)));
        }

        cards = cards.Where(x => x.Cell >= 0).DistinctBy(x => x.Card.Id).ToList();
        if (!string.IsNullOrWhiteSpace(which))
        {
            cards = cards.Where(x =>
            {
                try
                {
                    return Expression.Evaluate(which, new ExpressionContext(room, formulas.State, me, cell: x.Cell, taking: x.Card)).AsBool();
                }
                catch (ExpressionException e)
                {
                    throw new ArgumentException($"Turn Cards: Which Cards \"{which}\": {e.Message}");
                }
            }).ToList();
        }

        foreach (var (card, cellId) in cards)
        {
            var cell = grid[cellId];
            var before = room.PlayersWhoSee(card, cell);
            var beforeSpectators = room.CanSee(card, cell, null);
            context.Functions.SetVisibility(card, visibility, cell, me, visibleTo, visibleToTeams);
            var after = room.PlayersWhoSee(card, cell);
            var afterSpectators = room.CanSee(card, cell, null);
            if (before.SetEquals(after) && beforeSpectators == afterSpectators) continue;
            room.PendingMotions.Add(new RecordedMotion
            {
                Kind = CardMotionKindEnum.Flip, Step = room.MotionStep, From = cellId, To = cellId, Count = 1,
                Index = cell.Cards.IndexOf(card), TopCard = CardTransfer.Of(card),
                SeenBy = after, SeenBySpectators = afterSpectators,
                SeenBefore = before, SeenBeforeBySpectators = beforeSpectators,
            });
        }
    }
}

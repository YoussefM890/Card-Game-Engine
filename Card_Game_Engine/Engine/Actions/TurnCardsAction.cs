using Card_Game_Engine.Engine.Cells;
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
                      "Turn Cards (Cell). The others see that somebody looked, never the card.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions",
                Description = "Cells (every card there), or Cards variables such as game.Played (exactly those cards).",
                Type = ParameterTypeEnum.Positions,
            },
            ChosenCards.Which("are turned"),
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
            new()
            {
                Id = (int)P.OthersNotice, Key = "othersNotice", Display = "Others Notice", Look = true,
                Description = "When only some players get to see a card, whether the others see that it was looked at (an eye on " +
                              "the card, never its face). No keeps the look a secret. Looks only: the rules don't change.",
                Type = ParameterTypeEnum.Select, Default = "1",
                Options = new()
                {
                    new("1", "Yes", "The others see that somebody looked at the card"),
                    new("0", "No", "The others notice nothing"),
                },
            },
            Looks.MoveLooks.AnimationParameter(), Looks.MoveLooks.SoundParameter("Heard as the cards turn over"),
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
        var notice = RetrievalUtils.GetIntParameterValue(parameters, P.OthersNotice) != 0;
        var look = Looks.MoveLooks.Of(action, context, "Turn Cards");

        // Cells somebody looked into without the others being told at which cards, and who sees what was looked at anyway
        var lookedInto = new Dictionary<int, (HashSet<int> Knows, bool Spectators)>();

        // Every card first (a broken setting stops the action before anything turns)
        var cards = ChosenCards.Of(at, which, formulas, me, "Turn Cards: At Positions");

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
                SeenBefore = before, SeenBeforeBySpectators = beforeSpectators, Look = look,
                Under = (beforeSpectators || afterSpectators) && cell.Cards.IndexOf(card) is > 0 and var lies &&
                        room.Players.Select(p => (int?)p.Id).Append(null).Any(viewer => lies >= room.ShownPlaces(cell, viewer)),
            });
            // v0.56: somebody sees it now who did not, and others still don't: they see that it was looked at
            if (!notice || after.All(before.Contains)) continue;
            var (knows, spectators) = (before.Union(after).ToHashSet(), beforeSpectators || afterSpectators);
            var place = cell.Cards.IndexOf(card);
            if (which == null && (place == 0 || CellLayouts.ShowsSeveral(cell.Layout))) Peek(place, cellId, knows, spectators);
            // Which cards a condition picked would tell what they are, and of a pile only the top card shows
            else if (lookedInto.TryGetValue(cellId, out var other)) lookedInto[cellId] = (other.Knows.Intersect(knows).ToHashSet(), other.Spectators && spectators);
            else lookedInto[cellId] = (knows, spectators);
        }

        foreach (var (cellId, (knows, spectators)) in lookedInto)
            if (!room.PendingMotions.Any(m => m.Kind == CardMotionKindEnum.Peek && m.Step == room.MotionStep && m.From == cellId))
                Peek(null, cellId, knows, spectators);
        return;

        void Peek(int? place, int cellId, HashSet<int> knows, bool spectators) => room.PendingMotions.Add(new RecordedMotion
        {
            Kind = CardMotionKindEnum.Peek, Step = room.MotionStep, From = cellId, To = cellId, Count = 1, Index = place,
            SeenBy = knows, SeenBySpectators = spectators, Look = look,
        });
    }
}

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
/// Changes who sees cards where they lie (v0.38): flip a card face up or down, show it to one
/// player, peek (visible to the player who did it, Pause, as the cell says). The cards don't move and keep their order. At takes cells
/// (every card there) or Cards variables (game.Played: exactly those cards, a player action's pick). On the board each
/// card turns over in place, for the viewers whose view of it changes.
/// </summary>
public class ChangeVisibilityAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ChangeVisibility, Key = "changeVisibility", Display = "Change Visibility",
        Sentence = "Change visibility of the cards at {atPositions}[ where {which}]: {visibleTo}",
        OneFields = new() { VisibleTo.Field },
        Required = new() { new[] { (int)P.AtPositions } },
        ComesWith = new() { VisibleTo.Field.Settings },
        Description = "Changes who sees cards where they lie: all players (face up), no players (face down), or only some. " +
                      "The cards don't move. A peek is three steps: visible to the player who did it, Pause, visible as the " +
                      "cell says. The others see that somebody looked, never the card.",
        Parameters = new List<ParameterDefinition>
        {
            new()
            {
                Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions",
                Description = "Cells (every card there), or Cards variables such as game.Played (exactly those cards).",
                Type = ParameterTypeEnum.Positions,
            },
            ChosenCards.Which("change"),
        }.Concat(VisibleTo.Parameters(VisibleTo.AllPlayers, keeps: false)).Concat(new ParameterDefinition[]
        {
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
        }).ToList(),
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var grid = room.Grid;
        var parameters = action.Parameters;
        var at = RetrievalUtils.GetStringParameterValue(parameters, P.AtPositions);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Change Visibility needs At Positions.", at);
        var formulas = VariableActionParams.Formulas(context);
        var (visibility, visibleTo, visibleToTeams) = VisibleTo.Of(action, context, VisibleTo.AllPlayers);
        if (visibility == VisibilityOptionEnum.Keep) visibility = VisibilityOptionEnum.Cell;
        var which = RetrievalUtils.GetStringParameterValue(parameters, P.Which);
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;
        var notice = RetrievalUtils.GetIntParameterValue(parameters, P.OthersNotice) != 0;
        var look = Looks.MoveLooks.Of(action, context, "Change Visibility");

        // Cells somebody looked into without the others being told at which cards, and who sees what was looked at anyway
        var lookedInto = new Dictionary<int, (HashSet<int> Knows, bool Spectators)>();

        // Every card first (a broken setting stops the action before anything turns)
        var cards = ChosenCards.Of(at, which, formulas, me, "Change Visibility: At Positions");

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

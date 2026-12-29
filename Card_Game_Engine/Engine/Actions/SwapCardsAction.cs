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
/// Two cards change places (v0.56), from any two cells: each takes the other's very place, so a hand keeps its order. A
/// side is a cell (its top card, or so many from the top) or cards themselves (game.Picked, a player action's pick). On
/// the board they pass each other in one step, which two Move Cards could never show.
/// </summary>
public class SwapCardsAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.SwapCards, Key = "swapCards", Display = "Swap Cards",
        Sentence = "Swap {first} with {second}[, {cardCount} of each][, {visibility}]",
        Required = new() { new[] { (int)P.First }, new[] { (int)P.Second } },
        Description = "Two cards change places, wherever they lie: each takes the other's place. A side is a cell (its top " +
                      "card) or cards such as game.Picked. With as many cards on each side as Card Count says; a side with " +
                      "fewer cards swaps only those. No cell gets more or fewer cards, so a swap starts no Card Moved rule.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.First, Key = "first", Display = "First", Type = ParameterTypeEnum.Positions,
                Description = "A cell (from its top card down), or cards such as game.Picked (those very cards).",
            },
            new()
            {
                Id = (int)P.Second, Key = "second", Display = "Second", Type = ParameterTypeEnum.Positions,
                Description = "What they change places with: another cell, or other cards.",
            },
            new()
            {
                Id = (int)P.CardCount, Key = "cardCount", Code = "count", Display = "Card Count",
                CodeWords = new() { ["0"] = "all" },
                Description = "How many cards of each side, from the top (0: all that have one to change places with). Left out: " +
                              "one card of a cell, and all of the cards when both sides are cards such as game.Picked.",
            },
            new()
            {
                Id = (int)P.Visibility, Key = "visibility", Display = "Visibility (default is Cell)",
                Type = ParameterTypeEnum.Select, Default = "1",
                Options = new()
                {
                    new("0", "Keep", "Each card stays seen by whoever saw it"),
                    new("1", "Cell", "Each card is seen as the cell it lands in says"),
                    new("2", "Visible", "Visible to all players"),
                    new("3", "Hidden", "Hidden from all players"),
                },
            },
            Looks.MoveLooks.AnimationParameter(), Looks.MoveLooks.SoundParameter("Heard while the cards change places"),
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var parameters = action.Parameters;
        string? Read(P id) => RetrievalUtils.GetStringParameterValue(parameters, id);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Swap Cards needs First and Second.", Read(P.First), Read(P.Second));
        var formulas = VariableActionParams.Formulas(context);
        var me = context.UserId != null ? context.Room.GetPlayerIdForUser(context.UserId) : null;
        var (firstNamed, secondNamed) = (PickCells.Mixed(Read(P.First), formulas, "Swap Cards: First"), PickCells.Mixed(Read(P.Second), formulas, "Swap Cards: Second"));
        var first = ChosenCards.Of(firstNamed, Read(P.First), null, formulas, me, "Swap Cards: First");
        var second = ChosenCards.Of(secondNamed, Read(P.Second), null, formulas, me, "Swap Cards: Second");

        // Without a number: one card of a cell, but all of the cards a side names itself
        var text = Read(P.CardCount);
        var count = !string.IsNullOrWhiteSpace(text)
            ? MoveCardActionHandler.CardCount(text, context)
            : NamesCells(firstNamed) || NamesCells(secondNamed) ? 1 : 0;
        if (count == null) return; // a formula that gives 0: nothing to swap
        var pairs = Math.Min(first.Count, second.Count);
        if (count > 0) pairs = Math.Min(pairs, count.Value);
        if (first.Take(pairs).Select(c => c.Card.Id).Intersect(second.Take(pairs).Select(c => c.Card.Id)).Any())
            throw new ArgumentException("Swap Cards: First and Second name the same cards.");
        var visibility = (VisibilityOptionEnum)(RetrievalUtils.GetIntParameterValue(parameters, P.Visibility) ?? (int)VisibilityOptionEnum.Cell);
        context.Functions.SwapCards(first.Take(pairs).ToList(), second.Take(pairs).ToList(), visibility, me,
            Looks.MoveLooks.Of(action, context, "Swap Cards"));
    }

    /// <summary>The side names a cell, not cards themselves.</summary>
    private static bool NamesCells((List<int> Numbers, List<Card> Cards) side) =>
        side.Cards.Count == 0 && side.Numbers.Any(n => !CardLists.IsNumber(n));
}

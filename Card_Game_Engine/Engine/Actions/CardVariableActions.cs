using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// The cards a step works on (v0.51, shared by Change Visibility and the card variable steps): cells (every card there),
/// Cards variables (game.Played: exactly those cards) or a formula that gives cards (moved, changed), each with the
/// cell it lies in now, and only those the Which Cards condition holds for (this = the card, here = its cell).
/// </summary>
internal static class ChosenCards
{
    public static List<(Card Card, int Cell)> Of(string? at, string? which, ExpressionContext formulas, int? me, string label) =>
        Of(PickCells.Mixed(at, formulas, label), at, which, formulas, me, label);

    /// <param name="named">What the setting names, worked out already (once: it may ask chance).</param>
    public static List<(Card Card, int Cell)> Of((List<int> Numbers, List<Card> Cards) named, string? at, string? which, ExpressionContext formulas, int? me, string label)
    {
        var room = formulas.Room;
        var grid = room.Grid;
        var cards = new List<(Card Card, int Cell)>();
        var (numbers, given) = named;
        // v0.47: cards a formula answered with, wherever they lie now
        cards.AddRange(given.Select(c => (c, CardLists.CellOf(c.Id, grid))));
        foreach (var number in numbers)
        {
            if (CardLists.IsNumber(number))
            {
                cards.AddRange(formulas.CardsAt(number, label).Select(c => (c, CardLists.CellOf(c.Id, grid))));
                continue;
            }

            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId(
                $"{label} \"{at}\" has a cell that is not on the board.", grid, number);
            cards.AddRange(grid[number].Cards.Select(c => (c, number)));
        }

        cards = cards.Where(x => x.Cell >= 0).DistinctBy(x => x.Card.Id).ToList();
        if (string.IsNullOrWhiteSpace(which)) return cards;
        return cards.Where(x =>
        {
            try
            {
                return Expression.Evaluate(which, About(x.Card, x.Cell, formulas, me)).AsBool();
            }
            catch (ExpressionException e)
            {
                throw new ArgumentException($"{label}: Which Cards \"{which}\": {e.Message}");
            }
        }).ToList();
    }

    /// <summary>
    /// Formulas about one card: this = the card, here = its cell, me = the player who acted. A condition as it stands (Which
    /// Cards); a value worked out once for the card may ask chance (<see cref="ExpressionContext.Drawing"/>).
    /// </summary>
    public static ExpressionContext About(Card card, int cell, ExpressionContext formulas, int? me) =>
        new(formulas.Room, formulas.State, me, cell: cell, taking: card);

    public static ParameterDefinition Which(string what) => new()
    {
        Id = (int)P.Which, Key = "which", Display = "Which Cards",
        Description = $"Only cards this condition holds for {what}; this is each card (this.rank, this.suit, " +
                      "this.Strength). Empty: every card.",
        Type = ParameterTypeEnum.Formula,
    };
}

/// <summary>
/// v0.51 (layer 1b): rules change card variables. Set Variable and Add To Variable take the cards On Cards; the value
/// is worked out for each card (this = the card: this.Points + 1). A changed value is kept with the game's other
/// values (one per card), so it follows the card wherever it moves, until Reset Card Variables gives the card its own
/// value back.
/// </summary>
internal static class CardVariables
{
    public static ParameterDefinition OnCards => new()
    {
        Id = (int)P.AtPositions, Key = "atPositions", Display = "On Cards (card variables)",
        Description = "Card variables only: the cards whose value changes. Cells (every card there), Cards variables " +
                      "such as game.Played, or a formula such as moved.",
        Type = ParameterTypeEnum.Positions,
        AppliesToScopes = new() { VariableScopeEnum.Card }, // v0.53
    };

    /// <summary>v0.63: a card variable's step needs On Cards: else nobody knows whose value changes.</summary>
    public static NeededWith WhoseChanges => new((int)P.Variable, (int)P.AtPositions);

    public static ParameterDefinition Which =>
        ChosenCards.Which("change (card variables only)") with { AppliesToScopes = new() { VariableScopeEnum.Card } };

    /// <summary>Sets (or adds to) a card variable on the chosen cards; every value is worked out before any changes.</summary>
    public static void Change(VariableDefinition def, Action action, ActionContext context, string label, bool add)
    {
        var room = context.Room;
        var at = RetrievalUtils.GetStringParameterValue(action.Parameters, P.AtPositions);
        if (string.IsNullOrWhiteSpace(at))
            throw new ArgumentException($"{label}: {def.Name} is a card variable: say on which cards (On Cards), e.g. moved or a cell.");
        var raw = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value) ?? (add ? "1" : null);
        var which = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Which);
        var formulas = VariableActionParams.Formulas(context);
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;

        var updates = ChosenCards.Of(at, which, formulas, me, $"{label}: On Cards").Select(x =>
        {
            var value = Expression.ValueFor(def, raw, ChosenCards.About(x.Card, x.Cell, formulas, me).Drawing());
            if (add)
            {
                var current = int.TryParse(room.CardValues.Get(x.Card, def), out var n) ? n : 0;
                value = (current + int.Parse(value)).ToString();
            }

            return (x.Card, x.Cell, value);
        }).ToList();
        var changed = !Card_Game_Engine.Engine.Effects.EffectSettings.Plays(action, room) ? new()
            : updates.Select(u => new Card_Game_Engine.Engine.Effects.Changed(u.Card, u.Cell, u.Card.Id, room.CardValues.Get(u.Card, def), u.value)).ToList();
        foreach (var (card, _, value) in updates) room.VariableValues.Set(def.Id, card.Id, value);
        if (updates.Count > 0) room.SetCardInfo();
        Card_Game_Engine.Engine.Effects.EffectSettings.Play(action, context, def, label, changed);
    }
}

/// <summary>
/// v0.51 (layer 1b): gives cards back their own values (from the Deck page) of the card variables rules changed:
/// every card variable, or one. A new round that deals the same cards again starts them afresh this way.
/// </summary>
public class ResetCardVariablesAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ResetCardVariables, Key = "resetCardVariables", Display = "Reset Card Variables",
        Feature = BuilderFeatures.CardValues,
        Sentence = "Reset[ {variable} of] the cards at {atPositions}[ where {which}]",
        Required = new() { new[] { (int)P.AtPositions } },
        Description = "Gives cards back their own values of the card variables rules changed (all of them, or one).",
        Module = Modules.Variables,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions",
                Description = "Cells (every card there), Cards variables such as game.Played, or a formula such as moved.",
                Type = ParameterTypeEnum.Positions,
            },
            ChosenCards.Which("are reset"),
            new()
            {
                Id = (int)P.Variable, Key = "variable", Display = "Variable (default all)", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                VariableScopes = new() { VariableScopeEnum.Card },
                Description = "One card variable; empty: every card variable.",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var at = RetrievalUtils.GetStringParameterValue(action.Parameters, P.AtPositions);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Reset Card Variables needs At Positions.", at);
        var which = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Which);
        var defs = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Variable) is { } id
            ? new List<VariableDefinition>
            {
                room.GetVariable(id) is { Scope: VariableScopeEnum.Card } one
                    ? one
                    : throw new ArgumentException($"Reset Card Variables: variable {id} is not a card variable of this game."),
            }
            : room.Variables.Where(v => v.Scope == VariableScopeEnum.Card).ToList();
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;

        var cards = ChosenCards.Of(at, which, VariableActionParams.Formulas(context), me, "Reset Card Variables: At Positions");
        foreach (var (card, _) in cards)
        foreach (var def in defs)
            room.VariableValues.Remove(def.Id, card.Id);
        if (cards.Count > 0) room.SetCardInfo();
    }
}

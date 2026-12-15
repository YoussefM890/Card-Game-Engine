using Card_Game_Engine.Models.Filter.Enums;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Classes.Triggers;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using Card_Game_Engine.Utils;

namespace Card_Game_Engine.Functions;

public static class TriggerFunctions
{
    /// <param name="cardCount">How many cards moved; 0 = any number (at least one).</param>
    public static bool IsCardMoved(List<GridItem> before, List<GridItem> after, int? from, int? to, int? cardCount) =>
        IsCardMoved(before, after, from == null ? null : new List<int> { from.Value }, to == null ? null : new List<int> { to.Value }, cardCount);

    /// <summary>
    /// Several cells (v0.45): that many cards left any one of the "from" cells, and that many arrived on any one
    /// of the "to" cells. A list that is null is not asked; an empty one never matches.
    /// </summary>
    public static bool IsCardMoved(List<GridItem> before, List<GridItem> after, List<int>? from, List<int>? to, int? cardCount)
    {
        bool Matches(int moved) => cardCount == 0 ? moved > 0 : moved == cardCount;

        var fromCondition = from == null || from.Any(cell => Matches(before[cell].Cards.Count - after[cell].Cards.Count));
        var toCondition = to == null || to.Any(cell => Matches(after[cell].Cards.Count - before[cell].Cards.Count));
        return fromCondition && toCondition;
    }

    public static bool IsDeckCardCountMatching(DeckCardCountTrigger triggerParams, List<GridItem> after,
        Engine.Variables.CardValueTable? cardValues = null)
    {
        // Apply the filter to each GridItem's Cards collection
        var gridAfterFilter = after;
        if (!string.IsNullOrEmpty(triggerParams.Filter))
        {
            gridAfterFilter = after.Select(gridItem => new GridItem(gridItem.Id)
            {
                Cards = FilterUtils.ApplyFilter(gridItem.Cards, triggerParams.Filter, FilterEnum.Card,
                    cardValues == null ? null : cardValues.Matches).ToList()
            }).ToList();
        }

        switch (triggerParams.PositionsRelation)
        {
            case PositionsRelationOptionEnum.Sum:
                int sum = triggerParams.Positions.Sum(pos =>
                    gridAfterFilter.FirstOrDefault(gridItem => gridItem.Id == pos)?.Cards.Count ?? 0);
                return CheckConditions(sum, triggerParams);

            case PositionsRelationOptionEnum.All:
                return triggerParams.Positions.All(pos =>
                    CheckConditions(gridAfterFilter.FirstOrDefault(gridItem => gridItem.Id == pos)?.Cards.Count ?? 0,
                        triggerParams));

            case PositionsRelationOptionEnum.Any:
                return triggerParams.Positions.Any(pos =>
                    CheckConditions(gridAfterFilter.FirstOrDefault(gridItem => gridItem.Id == pos)?.Cards.Count ?? 0,
                        triggerParams));

            default:
                throw new ArgumentException("Invalid PositionsRelation parameter.");
        }
    }

    private static bool CheckConditions(int cardCount, DeckCardCountTrigger triggerParams)
    {
        if (triggerParams.EqualTo.HasValue && cardCount != triggerParams.EqualTo.Value)
            return false;
        if (triggerParams.LessThan.HasValue && cardCount >= triggerParams.LessThan.Value)
            return false;
        if (triggerParams.GreaterThan.HasValue && cardCount <= triggerParams.GreaterThan.Value)
            return false;
        if (triggerParams.NotEqualTo.HasValue && cardCount == triggerParams.NotEqualTo.Value)
            return false;
        return true;
    }

    public static bool IsFormulaMatching(string condition, List<GridItem> afterActionCardContainer,
        List<Player> afterActionPlayers)
    {
        RootType root = new(afterActionCardContainer, afterActionPlayers);
        return EvaluateChain(condition, root) is bool result
            ? result
            : throw new InvalidOperationException($"\"{condition}\" doesn't give true or false.");
    }

    /// <summary>An old-style {...} formula chain (anything else is a formula for the expression engine).</summary>
    public static bool IsLegacyChain(string condition) =>
        condition.Trim().StartsWith("{") && condition.Trim().EndsWith("}");


    public static object EvaluateChain(string chain, RootType root)
    {
        if (!(chain.Trim().StartsWith("{") && chain.Trim().EndsWith("}")))
        {
            return chain;
        }

        // Remove the outer braces.
        chain = chain.Substring(2, chain.Length - 3).Trim();

        // Tokenize the chain using our custom delimiters: '(' as group open, ')' as group close, and ';' as separator.
        List<string> tokens = FormulaUtils.Tokenize(chain, '(', ')', ';');

        // Convert the token list into a structured chain (list of ChainStep).
        List<ChainStep> chainSteps = FormulaUtils.ConvertChainListToObject(tokens);

        object? current = root;
        foreach (var step in chainSteps)
        {
            // Recursively evaluate each parameter.
            List<object> evaluatedParams = new List<object>();
            foreach (var param in step.Parameters)
            {
                evaluatedParams.Add(EvaluateChain(param, root));
            }

            // Invoke the action for the current chain step.
            current = FormulaUtils.InvokeMethod(current, step.MethodName, evaluatedParams.ToArray());
            if (current == null)
            {
                return false;
            }
        }

        return current;
    }
}
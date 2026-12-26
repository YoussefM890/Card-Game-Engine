using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.59: a question with a Back button that can never show, and why (<see cref="WayBack"/> says when it is gone). Only what is
/// certain: what may or may not happen before the question isn't said. The builder shows it under the setting itself (At).
/// </summary>
public static partial class GameChecker
{
    private static void CheckWayBack(Context c, List<GameCheck> checks)
    {
        foreach (var (rule, number, at) in RuleItems.Placed(c.File.Rules).Where(r => !r.Number.Contains('.')))
        {
            if (!RuleItems.AllSteps(rule).Any(AskAction.HasBack)) continue;
            var starts = rule.Triggers ?? new();
            var why = starts.Count > 0 && starts.All(t => t.Id is (int)TriggerEnum.GameStart or (int)TriggerEnum.SeatChanges or (int)TriggerEnum.TimerEnds)
                ? "no button or move of a player starts this rule, so there is nothing to go back to. Leave Back out" : null;
            var pressed = starts.Select(t => c.Game.ManualTriggers.FirstOrDefault(b => b.Id == t.Id)).OfType<Models.CreateGame.Classes.ManualTrigger>().ToList();
            WayBackOf(c, rule.Actions, at, string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {number}" : $"Rule {number} ({rule.Description})", why,
                pressed.SelectMany(b => UnreadIn(c, b.AvailableWhen).Concat(UnreadIn(c, b.ShownWhen))).Select(v => v.Id).ToHashSet(), checks);
        }
    }

    /// <param name="why">What before this list already took the way back away (null: nothing that surely did).</param>
    /// <param name="known">The hidden values the player knows here: the action's own condition told them, or a step gave them.</param>
    /// <returns>The same after the list.</returns>
    private static string? WayBackOf(Context c, List<Action>? items, string at, string name, string? why, HashSet<int> known, List<GameCheck> checks)
    {
        for (var i = 0; i < (items?.Count ?? 0); i++)
        {
            var (item, place) = (items![i], $"{at}/actions/{i}");
            if (item?.Rule is { } inner)
            {
                // (whether it runs isn't known: what it does takes nothing away for sure)
                var told = (inner.Triggers ?? new()).SelectMany(t => t.Parameters ?? new()).SelectMany(p => UnreadIn(c, p.Value)).FirstOrDefault(v => !known.Contains(v.Id));
                WayBackOf(c, inner.Actions, $"{place}/rule", name, why ?? (told == null ? null :
                    $"it is asked depending on {told.Name.Trim()}, which players can't read, so going back would tell them for free. Let them read {told.Name.Trim()}"), new(known), checks);
            }
            else if (item is { IsBlock: true })
            {
                var after = WayBackOf(c, item.Actions, place, name, why, new(known), checks);
                if (string.IsNullOrWhiteSpace(item.Each) && string.IsNullOrWhiteSpace(item.Where)) why = after;
            }
            else if (item is { IsStep: true })
            {
                var variable = c.StepVariables(c.VariableBox(item.Parameters)).FirstOrDefault();
                if (AskAction.HasBack(item) && (why ?? NeverItself(c, item, known)) is { } because)
                {
                    var setting = item.Parameters!.FindIndex(p => p.Id == (int)P.Back);
                    checks.Add(new(CheckSeverityEnum.Warning, $"{name}: Ask{(variable == null ? "" : $" ({variable.Name.Trim()})")}: the Back button never shows: {because}.", $"{place}/parameters/{setting}"));
                }

                why ??= TakesTheWay(item, variable);
                if (variable != null) known.Add(variable.Id);
            }
        }

        return why;
    }

    /// <summary>The variables a condition surely reads (one with "or" may stop before) that nobody may read.</summary>
    private static IEnumerable<VariableDefinition> UnreadIn(Context c, string? formula)
    {
        if (string.IsNullOrWhiteSpace(formula) || Split(formula, "or").Count > 1) return Array.Empty<VariableDefinition>();
        var names = Expression.NamesRead(formula, c.FormulaNames);
        return (c.Game.Variables ?? new()).Where(v => NobodyReads(v) && v.Scope != VariableScopeEnum.Card && names.Contains(v.Name.Trim()));
    }

    private static bool NobodyReads(VariableDefinition variable) => variable.Visibility.Audiences.Count == 0;

    /// <summary>Why the question itself would show or tell something that going back gives for free.</summary>
    private static string? NeverItself(Context c, Action ask, HashSet<int> known)
    {
        if (Given(ask, P.Cards) is { } cards)
        {
            var cells = cards.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var id) ? id : -1).ToList();
            return Given(ask, P.VisibleTo) != null && cells.All(id => c.File.Grid?.GetValueOrDefault(id)?.Visibility == GridItemVisibility.Hidden)
                ? "the question shows cards that lie face down, and Back would make that a free look" : null;
        }

        return UnreadIn(c, Given(ask, P.Default)).FirstOrDefault(v => !known.Contains(v.Id)) is { } told
            ? $"its Default shows {told.Name.Trim()}, which players can't read, so going back would tell them for free. Write another Default" : null;
    }

    /// <summary>What a step does that ends the way back for sure (null: maybe nothing).</summary>
    private static string? TakesTheWay(Action step, VariableDefinition? variable)
    {
        if (step.Id == NothingChosen.Id) return null;
        var display = EngineRegistry.GetAction(step.Id)?.Definition.Display;
        if (display == null) return null;
        const string First = "Put the question first";
        switch ((ActionEnum)step.Id)
        {
            case ActionEnum.Ask:
                return Given(step, P.AnsweredBy) == AskAction.EveryPlayer ? $"every player answered the question before it. {First}" : null;
            case ActionEnum.SetVariable or ActionEnum.ChangeVariable or ActionEnum.AdvanceVariable or ActionEnum.ChangePlayerList:
                if (variable == null) return null;
                if (variable.Scope == VariableScopeEnum.Card) return $"\"{display}\" ({variable.Name.Trim()}) before it changes cards, and Back can only take back what nobody saw. {First}";
                return variable.Visibility.Audiences.Contains(AudienceEnum.All)
                    ? $"\"{display}\" ({variable.Name.Trim()}) before it changes a value the others read, and Back can only take back what nobody saw. {First}" : null;
            default:
                return $"\"{display}\" comes before it, and Back can only take back what nobody saw. {First}";
        }
    }
}

using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.52: a rule's list, read top to bottom: actions, inner rules (each checked when the list reaches it) and
/// "for each row" blocks (run for the rows their where lets through).
/// </summary>
public static partial class GameChecker
{
    private static void CheckLists(Context c, List<GameCheck> checks)
    {
        var numbers = RuleItems.Numbered(c.Game.Rules).ToDictionary(r => r.Rule, r => r.Number, ReferenceEqualityComparer.Instance);
        // A where reads what the steps inside its block read: moved and changed, who acts, the picks of the action
        var words = c.AllRuleWords();
        var picks = c.AllRulesWithPicks().ToDictionary(r => r.Rule, r => r.Picks, ReferenceEqualityComparer.Instance);
        var said = new HashSet<string>();
        void Say(CheckSeverityEnum severity, string message, string? place = null)
        {
            if (said.Add(message)) checks.Add(new(severity, message, place));
        }

        string Name(Rule rule) =>
            $"Rule {numbers.GetValueOrDefault(rule, "?")}{(string.IsNullOrWhiteSpace(rule.Description) ? "" : $" ({rule.Description.Trim()})")}";

        void Walk(Rule owner, List<Action>? items)
        {
            Action? above = null;
            foreach (var item in items ?? new())
            {
                if (item.Rule is { } inner)
                {
                    if (inner.Otherwise && above?.Rule == null)
                        Say(CheckSeverityEnum.Error,
                            $"{Name(inner)} is \"Otherwise\", but {(above == null ? "it is first in its list" : "the item above it is not an inner rule")}. " +
                            "\"Otherwise\" runs an inner rule only when the inner rule right above it did not run: put it under one, or turn \"Otherwise\" off.");
                    if (inner.Triggers.Count == 0 && !inner.Otherwise)
                        Say(CheckSeverityEnum.Error,
                            $"{Name(inner)} has no condition, so it never runs. Give it a condition, make it \"Otherwise\" " +
                            "(it runs when the inner rule above it did not), or put its actions straight into the list.");
                    Walk(inner, inner.Actions);
                }
                else if (item.Actions != null)
                {
                    var block = $"{Name(owner)}: the \"{(item.Each == null && item.Family == null && item.AtOnce == true ? "at the same time" : "for each row")}\" block";
                    if (item.Actions.Count == 0)
                        Say(CheckSeverityEnum.Warning, $"{block} is empty: give it actions or inner rules, or take it out.");
                    if (!string.IsNullOrWhiteSpace(item.Where))
                    {
                        var where = item.Where.Trim();
                        var before = checks.Count;
                        c.Words = words.GetValueOrDefault(owner) ?? Running.RuleWords.None;
                        c.Picks = picks.GetValueOrDefault(owner) ?? new();
                        c.InRule = true;
                        CheckFormula(c, $"{block} (where)", where, checks);
                        // One row's copy of a block names the same mistake as every other row's
                        for (var i = checks.Count - 1; i >= before; i--)
                            if (!said.Add(checks[i].Message)) checks.RemoveAt(i);
                        if (ReadsMe(where) && !c.Words.Acts)
                            Say(CheckSeverityEnum.Error, $"{block}: its where reads \"me\", {NobodyActs}"); // (one row's copy of the text: not quoted, said once)
                        var type = Expression.TypeOf(where, c.Schema, c.FormulaNames, words: c.Words);
                        if (type.Kind is not (FormulaKind.YesNo or FormulaKind.Unknown))
                            Say(CheckSeverityEnum.Error,
                                $"{block}: its where \"{where}\" gives {type.Words}, not yes or no. It picks the rows the " +
                                $"block runs for: write a condition, such as {(string.IsNullOrWhiteSpace(item.As) ? "row" : item.As.Trim())}.Player = game.Turn."); // v0.53: the block's own name for its row
                        if (item.Each == null && item.Family == null && item.AtOnce == true)
                            Say(CheckSeverityEnum.Warning, $"{block} has a where, but no rows to pick from. Put the block into an inner rule with that condition.");
                    }

                    Walk(owner, item.Actions);
                }

                above = item;
            }
        }

        foreach (var rule in c.Game.Rules ?? new()) Walk(rule, rule.Actions);
        c.Words = Running.RuleWords.None;
        c.Picks = new();
        c.InRule = false;
    }
}

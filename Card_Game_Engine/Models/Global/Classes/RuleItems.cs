namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// v0.52: walking a rule's one list of items (actions, inner rules, "for each row" blocks), so every reader agrees on
/// what belongs to a rule: a block is part of its rule's list; an inner rule's own list is the inner rule's.
/// </summary>
public static class RuleItems
{
    /// <summary>The inner rules of a list, in order, inside its blocks too.</summary>
    public static IEnumerable<Rule> InnerRules(IEnumerable<Action>? items)
    {
        foreach (var item in items ?? Enumerable.Empty<Action>())
        {
            if (item.Rule != null) yield return item.Rule;
            else if (item.Actions != null)
                foreach (var inner in InnerRules(item.Actions))
                    yield return inner;
        }
    }

    /// <summary>The actions of a list, in order, inside its blocks too (not inside its inner rules).</summary>
    public static IEnumerable<Action> Steps(IEnumerable<Action>? items)
    {
        foreach (var item in items ?? Enumerable.Empty<Action>())
        {
            if (item.IsStep) yield return item;
            else if (item.Rule == null)
                foreach (var step in Steps(item.Actions))
                    yield return step;
        }
    }

    /// <summary>The blocks of a list, in order, nested ones too (not inside its inner rules).</summary>
    public static IEnumerable<Action> Blocks(IEnumerable<Action>? items)
    {
        foreach (var item in items ?? Enumerable.Empty<Action>())
        {
            if (!item.IsBlock) continue;
            yield return item;
            foreach (var inner in Blocks(item.Actions)) yield return inner;
        }
    }

    /// <summary>A rule and every inner rule under it, at any depth, the rule first.</summary>
    public static IEnumerable<Rule> WithInner(Rule rule)
    {
        yield return rule;
        foreach (var inner in rule.InnerRules)
        foreach (var deeper in WithInner(inner))
            yield return deeper;
    }

    /// <summary>Every action of a rule at any depth: its own, its blocks' and its inner rules'.</summary>
    public static IEnumerable<Action> AllSteps(Rule rule) => WithInner(rule).SelectMany(r => r.Steps);

    /// <summary>
    /// Every rule with its number in the game file, in order, inner rules after their rule: "15", "15.9" (the 9th inner
    /// rule of rule 15's list, inside its blocks too), and where it is in the file (a JSON pointer: "/rules/14",
    /// "/rules/14/actions/3/rule", "/rules/14/actions/2/actions/0/rule"). The copies of one rule or block written "for
    /// each row" (opened per row, sharing a Family) carry the number of the one part written in the file.
    /// </summary>
    public static List<(Rule Rule, string Number)> Numbered(List<Rule>? rules) =>
        Placed(rules).Select(r => (r.Rule, r.Number)).ToList();

    /// <inheritdoc cref="Numbered"/>
    public static List<(Rule Rule, string Number, string Pointer)> Placed(List<Rule>? rules, string at = "")
    {
        var result = new List<(Rule, string, string)>();
        var number = 0;
        for (var i = 0; i < (rules?.Count ?? 0); i++)
        {
            var rule = rules![i];
            if (rule == null) continue;
            if (i == 0 || string.IsNullOrEmpty(rule.Family) || rule.Family != rules[i - 1]?.Family) number++;
            result.Add((rule, $"{number}", $"{at}/rules/{i}"));
            result.AddRange(InnerPlaced(rule.Actions, $"{number}.", $"{at}/rules/{i}"));
        }

        return result;
    }

    private static List<(Rule Rule, string Number, string Pointer)> InnerPlaced(List<Action>? items, string prefix, string at)
    {
        var result = new List<(Rule, string, string)>();
        var counter = 0;
        var families = new Dictionary<string, int>();

        void Walk(List<Action>? list, string listAt)
        {
            for (var k = 0; k < (list?.Count ?? 0); k++)
            {
                var item = list![k];
                if (item == null) continue;
                var itemAt = $"{listAt}/actions/{k}";
                if (item.Rule != null)
                {
                    var number = prefix + ++counter;
                    result.Add((item.Rule, number, itemAt + "/rule"));
                    result.AddRange(InnerPlaced(item.Rule.Actions, number + ".", itemAt + "/rule"));
                }
                else if (item.Actions != null)
                {
                    if (item.Family != null && families.TryGetValue(item.Family, out var start))
                    {
                        var reached = counter;
                        counter = start;
                        Walk(item.Actions, itemAt);
                        counter = Math.Max(reached, counter);
                    }
                    else
                    {
                        if (item.Family != null) families[item.Family] = counter;
                        Walk(item.Actions, itemAt);
                    }
                }
            }
        }

        Walk(items, at);
        return result;
    }

    /// <summary>
    /// The actions of a list with where each is in the file (inside its blocks too, not inside its inner rules), and its
    /// number among them as people count it (1, 2, 3 down the list).
    /// </summary>
    public static IEnumerable<(Action Step, int Number, string Pointer)> PlacedSteps(List<Action>? items, string at)
    {
        var number = 0;
        IEnumerable<(Action, int, string)> Walk(List<Action>? list, string listAt)
        {
            for (var k = 0; k < (list?.Count ?? 0); k++)
            {
                var item = list![k];
                if (item == null) continue;
                if (item.IsStep) yield return (item, ++number, $"{listAt}/actions/{k}");
                else if (item.Rule == null)
                    foreach (var inner in Walk(item.Actions, $"{listAt}/actions/{k}"))
                        yield return inner;
            }
        }

        return Walk(items, at);
    }

    /// <summary>
    /// An older shape read into the one list: an action or inner rule with "each" becomes a block holding it (the
    /// block takes the "each"); a block's own list likewise.
    /// </summary>
    public static List<Action> Upgrade(List<Action> items)
    {
        var result = new List<Action>(items.Count);
        foreach (var item in items)
        {
            if (item == null) continue;
            if (item.Actions != null && item.Rule == null) item.Actions = Upgrade(item.Actions);
            if (item.IsStep && !string.IsNullOrWhiteSpace(item.Each))
            {
                var each = item.Each;
                item.Each = null;
                result.Add(new Action { Each = each, Actions = new List<Action> { item } });
            }
            else if (item.Rule is { Each: { } ruleEach } && !string.IsNullOrWhiteSpace(ruleEach))
            {
                item.Rule.Each = null;
                result.Add(new Action { Each = ruleEach, Actions = new List<Action> { new() { Rule = item.Rule } } });
            }
            else result.Add(item);
        }

        return result;
    }
}

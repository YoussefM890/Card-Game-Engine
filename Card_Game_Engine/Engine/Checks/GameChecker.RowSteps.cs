using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.53: two things a game maker meets when writing for each row, said where the game maker can fix them.
/// A Choice variable whose choices share a name (a formula naming one reaches only one of them), and a step that
/// changes a player's or a team's variable with For players (For teams) left empty inside a "for each row": empty
/// means everyone, so every row changes everyone (2 rows: everyone +2).
/// </summary>
public static partial class GameChecker
{
    private static void CheckChoiceNames(Context c, List<GameCheck> checks)
    {
        foreach (var variable in c.Game.Variables ?? new())
        {
            if (variable.Type != VariableTypeEnum.Enum) continue;
            foreach (var same in (variable.Options ?? new()).Where(o => !string.IsNullOrWhiteSpace(o.Name))
                         .GroupBy(o => o.Name.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Variable \"{variable.Name.Trim()}\": {same.Count()} of its choices are called \"{same.Key}\". A value is kept by its " +
                    $"place in the list, so a formula naming \"{same.Key}\" reaches only one of them. Give each choice a name of its own."));
        }
    }

    private static void CheckPerRowSteps(Context c, List<GameCheck> checks)
    {
        var tables = c.File.Tables ?? new();
        var variables = (c.Game.Variables ?? new()).ToDictionary(v => v.Id, v => v);
        var numbers = RuleItems.Placed(c.File.Rules).ToDictionary(r => r.Rule, r => (r.Number, r.Pointer), ReferenceEqualityComparer.Instance);
        var said = new HashSet<string>();

        // The row names around a list, the nearest last: (what it calls its row, its table)
        void WalkRule(Rule rule, List<(string Name, GameTable Table)> around)
        {
            var inside = With(around, rule.Each, rule.As);
            Walk(rule, rule.Actions, inside, rule);
        }

        List<(string, GameTable)> With(List<(string Name, GameTable Table)> around, string? each, string? called)
        {
            if (string.IsNullOrWhiteSpace(each) ||
                tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), each.Trim(), StringComparison.OrdinalIgnoreCase)) is not { } table)
                return around;
            return around.Append((string.IsNullOrWhiteSpace(called) ? "row" : called.Trim(), table)).ToList();
        }

        void Walk(Rule owner, List<Action>? items, List<(string Name, GameTable Table)> around, Rule scopeRule)
        {
            foreach (var item in items ?? new())
            {
                if (item.Rule is { } inner) WalkRule(inner, around);
                else if (item.Actions != null) Walk(owner, item.Actions, With(around, item.Each, item.As), scopeRule);
                else if (around.Count > 0) Step(owner, item, around);
            }
        }

        void Step(Rule owner, Action step, List<(string Name, GameTable Table)> around)
        {
            var picked = step.Parameters.FirstOrDefault(p => p.Id == (int)P.Variable)?.Value;
            if (!int.TryParse(picked, out var id) || !variables.TryGetValue(id, out var variable)) return;
            var (key, kind, word) = variable.Scope switch
            {
                VariableScopeEnum.Player => ((int)P.Players, ColumnTypeEnum.Player, "player"),
                VariableScopeEnum.Team => ((int)P.Teams, ColumnTypeEnum.Team, "team"),
                _ => (0, ColumnTypeEnum.Player, ""),
            };
            if (key == 0 || !string.IsNullOrWhiteSpace(step.Parameters.FirstOrDefault(p => p.Id == key)?.Value)) return;
            // The nearest row whose table has a Player (Team) column is the one to name
            foreach (var (name, table) in Enumerable.Reverse(around))
            {
                if (table.Columns.FirstOrDefault(col => col.Kind == kind)?.Name.Trim() is not { } column || table.Rows.Count < 2) continue;
                var (number, pointer) = numbers.TryGetValue(owner, out var n) ? n : ("?", "");
                var ruleName = $"Rule {number}{(string.IsNullOrWhiteSpace(owner.Description) ? "" : $" ({owner.Description.Trim()})")}";
                var action = EngineRegistry.GetAction(step.Id)?.Definition.Display ?? "A step";
                var namesRow = Regex.IsMatch(string.Join(" ", step.Parameters.Select(p => p.Value ?? "")), $@"(?<![\w.]){Regex.Escape(name)}\b", RegexOptions.IgnoreCase);
                var message = $"{ruleName}: {action} on {variable.Name.Trim()} has \"For {word}s\" left empty inside a \"for each row of {table.Name.Trim()}\", " +
                              $"and empty means every {word}, so it runs once per row for every {word} ({table.Rows.Count} rows: everyone changes " +
                              $"{table.Rows.Count} times). Set For {word}s to {name}.{column} so each row changes its own.";
                if (said.Add(message)) checks.Add(GameCheck.Guess(namesRow ? CheckSeverityEnum.Tip : CheckSeverityEnum.Warning, message, pointer));
                return;
            }
        }

        foreach (var rule in c.File.Rules ?? new()) WalkRule(rule, new());
    }
}

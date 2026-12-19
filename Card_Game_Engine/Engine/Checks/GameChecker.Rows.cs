using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.51 (the PO's note 34): a rule for each row whose "when" judges a value (a Condition, a Variable trigger, a
/// count of cards) but never names the row is true for every row at once, so all rows run together: Frontline's
/// "You Won" and "You Lost" both went to each player. Event triggers (the game starts, a card moved) are left
/// alone: there every row reacting together is the usual meaning (deal to each row.Hand).
/// </summary>
public static partial class GameChecker
{
    private static readonly HashSet<int> ValueTriggers =
        new() { (int)TriggerEnum.Condition, (int)TriggerEnum.Formula, (int)TriggerEnum.Variable, (int)TriggerEnum.DeckCardCount };

    private static void CheckRowsFiringTogether(Context c, List<GameCheck> checks)
    {
        var tables = c.File.Tables ?? new();

        void Walk(List<Rule>? rules, string number, string at)
        {
            for (var i = 0; i < (rules?.Count ?? 0); i++)
            {
                var rule = rules![i];
                if (rule == null) continue;
                var path = number.Length == 0 ? $"{i + 1}" : $"{number}.{i + 1}";
                var place = $"{at}/rules/{i}";
                var triggers = (rule.Triggers ?? new()).Where(t => t != null).ToList();
                if (!string.IsNullOrWhiteSpace(rule.Each) && triggers.Count > 0 && triggers.All(t => ValueTriggers.Contains(t.Id)) &&
                    !triggers.Any(t => (t.Parameters ?? new()).Any(p => Regex.IsMatch(p.Value ?? "", @"\brow\b", RegexOptions.IgnoreCase))) &&
                    tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), rule.Each.Trim(), StringComparison.OrdinalIgnoreCase)) is { Rows.Count: > 1 } table)
                {
                    var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";
                    var player = table.Columns.FirstOrDefault(col => col.Kind == ColumnTypeEnum.Player)?.Name.Trim();
                    var how = triggers.Any(t => t.Id == (int)TriggerEnum.Variable) && player != null
                        ? $"Set the Variable trigger's For players to row.{player}, so each row waits for its own player"
                        : $"Name the row in its \"when\" (row.{table.Columns.FirstOrDefault()?.Name.Trim() ?? "X"}...), so each row waits for its own";
                    checks.Add(new(CheckSeverityEnum.Warning,
                        $"{name} runs for every row of {table.Name.Trim()}, but its \"when\" never uses row, so when it comes true it is " +
                        $"true for all {table.Rows.Count} rows at once and each row's steps run, one after the other. {how}; " +
                        "leave it if every row should react together.", $"{place}/triggers/0"));
                }

                Walk(rule.Rules, path, place);
            }
        }

        Walk(c.File.Rules, "", "");
    }
}

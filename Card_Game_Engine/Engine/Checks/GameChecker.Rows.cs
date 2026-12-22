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
///
/// v0.54: the same with a button or player action that is not itself made for each row: one press runs every row's
/// copy, so "Draw" gave the opponent a card too (Opus 5.6's Golf). Bots finish such a game, so only this says it. Said
/// only of a button about whoever presses it ("game.Turn = me"): "Count" may well make every seat count its own.
/// </summary>
public static partial class GameChecker
{
    private static readonly HashSet<int> ValueTriggers =
        new() { (int)TriggerEnum.Condition, (int)TriggerEnum.Formula, (int)TriggerEnum.Variable, (int)TriggerEnum.DeckCardCount };

    private static void CheckRowsFiringTogether(Context c, List<GameCheck> checks)
    {
        var tables = c.File.Tables ?? new();

        foreach (var (rule, path, place) in RuleItems.Placed(c.File.Rules))
        {
            {
                var triggers = (rule.Triggers ?? new()).Where(t => t != null).ToList();
                // v0.53: the rule may call its row something else ("as": "player"): that is the word to look for and to write
                var row = string.IsNullOrWhiteSpace(rule.As) ? "row" : rule.As.Trim();
                if (!string.IsNullOrWhiteSpace(rule.Each) && triggers.Count > 0 && triggers.All(t => ValueTriggers.Contains(t.Id)) &&
                    !triggers.Any(t => (t.Parameters ?? new()).Any(p => Regex.IsMatch(p.Value ?? "", $@"(?<![\w.]){Regex.Escape(row)}\b", RegexOptions.IgnoreCase))) &&
                    tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), rule.Each.Trim(), StringComparison.OrdinalIgnoreCase)) is { Rows.Count: > 1 } table)
                {
                    var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";
                    var player = table.Columns.FirstOrDefault(col => col.Kind == ColumnTypeEnum.Player)?.Name.Trim();
                    var how = triggers.Any(t => t.Id == (int)TriggerEnum.Variable) && player != null
                        ? $"Set the Variable trigger's For players to {row}.{player}, so each row waits for its own player"
                        : $"Name the row in its \"when\" ({row}.{table.Columns.FirstOrDefault()?.Name.Trim() ?? "X"}...), so each row waits for its own";
                    checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                        $"{name} runs for every row of {table.Name.Trim()}, but its \"when\" never uses {row}, so when it comes true it is " +
                        $"true for all {table.Rows.Count} rows at once and each row's steps run, one after the other. {how}; " +
                        "leave it if every row should react together.", $"{place}/triggers/0"));
                }
                else if (!string.IsNullOrWhiteSpace(rule.Each) &&
                         tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), rule.Each.Trim(), StringComparison.OrdinalIgnoreCase)) is { Rows.Count: > 1 } own &&
                         triggers.FindIndex(t => c.File.ManualTriggers?.FirstOrDefault(b => b.Id == t.Id) is { } pressed &&
                                                 !string.Equals(pressed.Each?.Trim(), rule.Each.Trim(), StringComparison.OrdinalIgnoreCase) &&
                                                 Regex.IsMatch($"{pressed.AvailableWhen} {pressed.ShownWhen}", @"(?<![\w.])me\b", RegexOptions.IgnoreCase)) is >= 0 and var at)
                {
                    var button = c.File.ManualTriggers!.First(b => b.Id == triggers[at].Id);
                    var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";
                    var tableName = own.Name.Trim();
                    checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                        $"{name} runs for every row of {tableName}, but \"{button.Name}\" is not made for each row of {tableName}: one press runs " +
                        $"all {own.Rows.Count} rows' steps, not only those of the player who pressed. Make \"{button.Name}\" for each row of {tableName} " +
                        $"too (each row's player gets their own); if every row is meant, take \"for each row\" off the rule and put " +
                        "its steps in a \"for each row\" block.", $"{place}/triggers/{at}"));
                }

            }
        }
    }
}

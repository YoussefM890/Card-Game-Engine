using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.54 (PO's testing round 1, item 10): "me" in a rule's condition where nobody acts. In a rule a button, a player
/// action or Card Moved starts (and the rules inside it) "me" is the player who acted; in a rule the game itself
/// starts (Game Start) or a condition starts, nobody acts, so the condition never holds the way it reads. What starts a
/// rule is worked out before it runs, so there "me" is known only from the rule it is inside.
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex MeWord = new(@"(?<![\p{L}\p{N}_.])me(?![\p{L}\p{N}_])", RegexOptions.IgnoreCase);

    /// <summary>"me" stands in the formula as a word of its own (not in a text in quotes, not a name like me_score).</summary>
    internal static bool ReadsMe(string? formula) =>
        !string.IsNullOrWhiteSpace(formula) && MeWord.IsMatch(Regex.Replace(formula, "\"[^\"]*\"", "\"\""));

    private const string NobodyActs = "but nobody acts here (no button, player action, Card Moved, change of a seat or timer starts this rule or a rule it is inside), " +
                                      "so \"me\" is nobody: name the player.";

    private const string NobodyActsYet = "but who acts is known only once the rule runs, not in what starts it, so \"me\" is nobody here: " +
                                         "name the player, or ask it in the condition of an inner rule.";

    /// <summary>A rule's own conditions and the settings of its other triggers (a row block's where: CheckLists).</summary>
    private static void CheckMeWhereNobodyActs(Context c, List<GameCheck> checks)
    {
        var words = c.AllRuleWords();
        var around = c.AllRuleWords(around: true);
        foreach (var (rule, path) in c.AllRules())
        {
            if (around.GetValueOrDefault(rule) is { Acts: true }) continue;
            var why = words.GetValueOrDefault(rule) is { Acts: true } ? NobodyActsYet : NobodyActs;
            foreach (var trigger in rule.Triggers ?? new())
            {
                if (EngineRegistry.GetTrigger(trigger.Id)?.Definition is not { } definition) continue;
                foreach (var setting in trigger.Parameters ?? new())
                {
                    if (!ReadsMe(setting.Value) || IsPlainValue(c, trigger, setting)) continue;
                    if (setting.Id == (int)TriggerParameterEnum.TimeLeft) continue; // v0.60: the player the timer runs for
                    var name = setting.Id == (int)TriggerParameterEnum.Condition
                        ? "its condition"
                        : $"its setting \"{definition.Parameters.FirstOrDefault(p => p.Id == setting.Id)?.Display ?? $"{setting.Id}"}\"";
                    checks.Add(new(CheckSeverityEnum.Error, $"{path}: {name} \"{setting.Value!.Trim()}\" reads \"me\", {why}"));
                }
            }
        }
    }

    /// <summary>A choice named Me that a choice variable is compared with, no formula around it: a plain word.</summary>
    private static bool IsPlainValue(Context c, Trigger trigger, Parameter setting) =>
        trigger.Id == (int)TriggerEnum.Variable &&
        setting.Id is (int)TriggerParameterEnum.EqualTo or (int)TriggerParameterEnum.NotEqualTo &&
        setting.Value!.IndexOfAny(new[] { '.', '(' }) < 0 &&
        c.Game.Variables?.FirstOrDefault(v => v.Id.ToString() == trigger.Parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Variable)?.Value?.Trim())
            is { Type: Variables.VariableTypeEnum.Enum };
}

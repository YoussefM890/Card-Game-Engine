using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.54 (PO's testing round 1, item 10): "me" in a rule's condition where nobody acts. In a rule a button, a player
/// action or Card Moved starts (and the rules inside it) "me" is the player who acted; in a rule the game itself
/// starts (Game Start) or a condition starts, nobody acts, so the condition never holds the way it reads.
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex MeWord = new(@"(?<![\p{L}\p{N}_.])me(?![\p{L}\p{N}_])", RegexOptions.IgnoreCase);

    /// <summary>"me" stands in the formula as a word of its own (not in a text in quotes, not a name like me_score).</summary>
    internal static bool ReadsMe(string? formula) =>
        !string.IsNullOrWhiteSpace(formula) && MeWord.IsMatch(Regex.Replace(formula, "\"[^\"]*\"", "\"\""));

    private static void CheckMeWhereNobodyActs(Context c, List<GameCheck> checks)
    {
        var words = c.AllRuleWords();
        foreach (var (rule, path) in c.AllRules())
        {
            if (words.GetValueOrDefault(rule) is { Acts: true }) continue;
            foreach (var trigger in rule.Triggers ?? new())
            {
                if (trigger.Id is not ((int)TriggerEnum.Condition or (int)TriggerEnum.Formula)) continue;
                var condition = trigger.Parameters?.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Condition)?.Value;
                if (!ReadsMe(condition)) continue;
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: its condition \"{condition!.Trim()}\" reads \"me\", but nobody acts here (no button, player action " +
                    "or Card Moved starts this rule or a rule it is inside), so \"me\" is nobody: name the player."));
            }
        }
    }
}

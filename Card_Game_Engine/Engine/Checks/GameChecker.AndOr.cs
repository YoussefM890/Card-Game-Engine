using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.54 (PO's testing round 1, item 11): a formula that mixes and and or at one level without brackets. It reads as
/// (A and B) or C, which is often not what was meant ("me = P1 and A or B"), so it is a warning, a guess that may be
/// marked as safe; brackets either way settle it.
/// </summary>
public static partial class GameChecker
{
    private static void CheckAndOr(Context c, List<GameCheck> checks)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (text, pointer) in c.Formulas)
        {
            if (!seen.Add(text) || !Expression.MixesAndOr(text, c.FormulaNames)) continue;
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                $"The formula \"{text}\" mixes and with or: this reads as (A and B) or C. Put brackets around the part you mean.",
                pointer));
        }
    }
}

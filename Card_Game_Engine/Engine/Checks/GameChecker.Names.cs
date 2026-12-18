using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.49: one name, one thing (<see cref="OneName"/>), and rule steps saved with nothing chosen
/// (<see cref="NothingChosen"/>). Both read the game as written (<see cref="Context.File"/>), so every finding
/// says where it is (At) in the file the builder holds.
/// </summary>
public static partial class GameChecker
{
    /// <summary>
    /// An error for every thing that has the name of another (a player Score and a game Score, a function and a
    /// variable), on the one met second, naming both. Pairs older checks already name are left to them, in their
    /// words: two tables, two functions, two columns of one table, a column and a variable, a variable and Rank,
    /// Suit, Color or Name. A choice, player or side word that is also one of those names: a warning, because the
    /// word and the [name] are written differently, but a reader may still take one for the other.
    /// </summary>
    private static void CheckOneName(Context c, List<GameCheck> checks)
    {
        var (holders, words) = OneName.Of(c.File);
        // v0.50: a name is one word of letters, digits and _ that formulas don't use themselves (the cards' own
        // Rank, Suit and Color are the game's words for them, renamed on the Deck page)
        // (tables and columns are said by CheckTables, with their table)
        // (a game variable is never read from every item of a list, so count or first may be its name)
        foreach (var holder in holders.Where(h => h.Kind is NameKinds.Variable or NameKinds.Function))
            if (Expressions.Expression.NameProblem(holder.Name, holder is { Kind: NameKinds.Variable, Scoped: true }) is { } problem)
                checks.Add(new(CheckSeverityEnum.Error, $"{Capital(holder.Called)}: {problem}", holder.At));

        foreach (var (first, second) in OneName.Clashes(holders))
        {
            if (SaidElsewhere(first, second)) continue;
            checks.Add(new(CheckSeverityEnum.Error,
                $"{Capital(second.Called)} has the name of {first.Called}. A name means one thing in the whole game: give one of them another name.",
                second.At));
        }

        foreach (var word in words)
        {
            if (holders.FirstOrDefault(h => OneName.Same(h.Name, word.Name)) is not { } holder) continue;
            // Pointing at the game's own thing: a card's Hearts or Ace can't be renamed from where it is
            var at = word.At.StartsWith("/cardColumns", StringComparison.Ordinal) ? holder.At : word.At;
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{Capital(word.Called)} is also the name of {holder.Called}: written on its own, {word.Name} means the " +
                $"{word.Kind switch { NameKinds.Player => "player", NameKinds.Team => "side", _ => "choice" }}, and after a dot " +
                "the other. Another name is clearer.", at));
        }
    }

    /// <summary>Whether an older check already names this pair (they compare names without their outer spaces).</summary>
    private static bool SaidElsewhere(NameHolder first, NameHolder second)
    {
        if (!string.Equals(first.Name.Trim(), second.Name.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        var kinds = new[] { first.Kind, second.Kind };
        bool Both(string kind) => kinds.All(k => k == kind);
        bool OneOf(string a, string b) => kinds.Contains(a) && kinds.Contains(b);
        var builtIn = first.At.StartsWith("/cardColumns", StringComparison.Ordinal) || second.At.StartsWith("/cardColumns", StringComparison.Ordinal);
        return Both(NameKinds.Table) || Both(NameKinds.Function) || Both(NameKinds.Column) ||
               OneOf(NameKinds.Column, NameKinds.Variable) || (Both(NameKinds.Variable) && builtIn);
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>
    /// A warning for every trigger or step saved with nothing chosen yet: it does nothing when playing, and the
    /// person most likely meant to finish it ("Rule 1 (Deal), step 2 has nothing chosen: pick what it does or remove it").
    /// </summary>
    private static void CheckNothingChosen(Context c, List<GameCheck> checks)
    {
        void Walk(List<Rule>? rules, string number, string at)
        {
            for (var i = 0; i < (rules?.Count ?? 0); i++)
            {
                var rule = rules![i];
                if (rule == null) continue;
                var path = number.Length == 0 ? $"{i + 1}" : $"{number}.{i + 1}";
                var place = $"{at}/rules/{i}";
                var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";
                var triggers = rule.Triggers ?? new();
                for (var t = 0; t < triggers.Count; t++)
                    if (triggers[t]?.Id == NothingChosen.Id)
                        checks.Add(new(CheckSeverityEnum.Warning,
                            $"{name}, \"when\" {t + 1} has nothing chosen: pick when the rule runs or remove it.", $"{place}/triggers/{t}"));
                var actions = rule.Actions ?? new();
                for (var a = 0; a < actions.Count; a++)
                    if (actions[a]?.Id == NothingChosen.Id)
                        checks.Add(new(CheckSeverityEnum.Warning,
                            $"{name}, step {a + 1} has nothing chosen: pick what it does or remove it.", $"{place}/actions/{a}"));
                Walk(rule.Rules, path, place);
            }
        }

        Walk(c.File.Rules, "", "");
    }
}

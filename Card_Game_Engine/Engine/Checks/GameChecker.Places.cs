using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.51 (layer 4, the Checks page in groups): a finding that says where it is in its first words ("Rule 3.2 (Deal):",
/// "Button \"Pass\"", "Table \"Seats\"", "Move permission 4", "The board ...") gets that place as its At, so the page
/// groups it with the others of that place and offers Go to. Findings that set their own At keep it; one about the
/// whole game (a variant, the formula language) has none.
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex RulePlace = new(@"^(?:Inner rules|Rule) (\d+(?:\.\d+)*)\b");
    private static readonly Regex NamedPlace = new(@"^(Button|Player action|Table|Variable|Card variable|Function) ""([^""]+)""");
    private static readonly Regex PermissionPlace = new(@"^Move permission (\d+)\b");
    private static readonly Regex BoardPlace = new(
        @"^(The board\b|Nothing uses the|Cells? \d|Several cards are dealt|A formula reads one card of cell|\d+ cells? )");
    private static readonly Regex PlayersPlace = new(@"^(Player( \d+)? (sits|has no cell|always sees)|\d+ players\b|Two players|A player\b|Team\b|Two teams|A team\b)");
    private static readonly Regex RulesPlace = new(@"^\d+ (Move Cards actions|parameters are set)");

    private static List<GameCheck> WithPlaces(List<GameCheck> checks, CreateGame file) =>
        checks.Select(c => c.At != null ? c : c with { At = PlaceOf(c.Message, file) }).ToList();

    /// <summary>Where a finding is, read from how it starts; null: the whole game.</summary>
    public static string? PlaceOf(string message, CreateGame file)
    {
        static int IndexOf<T>(IEnumerable<T>? items, Func<T, string?> name, string wanted) =>
            (items ?? Enumerable.Empty<T>()).Select((item, i) => (Name: name(item)?.Trim(), i))
            .FirstOrDefault(x => string.Equals(x.Name, wanted.Trim(), StringComparison.OrdinalIgnoreCase), (null, -1)).i;

        if (RulePlace.Match(message) is { Success: true } rule)
        {
            // "Rule 3.2" is the second inner rule of the third rule, as written in the file
            // v0.52: the rule's place in the file (an inner rule sits in its rule's list), or the nearest rule above it
            var placed = RuleItems.Placed(file.Rules);
            var wanted = rule.Groups[1].Value;
            while (true)
            {
                var found = placed.FirstOrDefault(p => p.Number == wanted);
                if (found.Rule != null) return found.Pointer;
                var dot = wanted.LastIndexOf('.');
                if (dot < 0) return "/rules";
                wanted = wanted[..dot];
            }
        }

        if (NamedPlace.Match(message) is { Success: true } named)
        {
            var (kind, name) = (named.Groups[1].Value, named.Groups[2].Value);
            var (list, index) = kind switch
            {
                "Button" or "Player action" => ("manualTriggers", IndexOf(file.ManualTriggers, b => b.Name, name)),
                "Table" => ("tables", IndexOf(file.Tables, t => t.Name, name)),
                "Function" => ("functions", IndexOf(file.Functions, f => f.Name, name)),
                _ => ("variables", IndexOf(file.Variables, v => v.Name, name)),
            };
            return index >= 0 ? $"/{list}/{index}" : $"/{list}";
        }

        if (PermissionPlace.Match(message) is { Success: true } line) return $"/permissions/entries/{int.Parse(line.Groups[1].Value) - 1}";
        if (message.StartsWith("Move permissions", StringComparison.Ordinal) || message.StartsWith("The game has no move permissions", StringComparison.Ordinal))
            return "/permissions";
        if (message.StartsWith("Two tables", StringComparison.Ordinal) || message.StartsWith("A table", StringComparison.Ordinal)) return "/tables";
        if (BoardPlace.IsMatch(message)) return "/grid";
        if (PlayersPlace.Match(message) is { Success: true } who) return who.Value.Contains("eam") ? "/teams" : "/players";
        if (RulesPlace.IsMatch(message)) return "/rules";
        return null;
    }
}

using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.56: what plays together and what a refused card says. In an "at the same time" block a card can't be taken from
/// where a step of the same block is only bringing it; a reason on a line or a pick that never refuses is never read; and
/// Swap Cards needs two different places. v0.61: ways to leave, travel and land on a step whose cards don't fly.
/// </summary>
public static partial class GameChecker
{
    private static void CheckTogether(Context c, List<GameCheck> checks)
    {
        var said = new HashSet<string>();
        foreach (var (rule, number, pointer) in RuleItems.Placed(c.Game.Rules))
        {
            var name = $"Rule {number}{(string.IsNullOrWhiteSpace(rule.Description) ? "" : $" ({rule.Description.Trim()})")}";
            foreach (var step in RuleItems.Steps(rule.Actions).Where(s => s.Id == (int)ActionEnum.SwapCards))
            {
                var (first, second) = (Value(step, P.First), Value(step, P.Second));
                if (first.Length > 0 && string.Equals(first, second, StringComparison.OrdinalIgnoreCase) && said.Add($"{number} swap {first}"))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: Swap Cards has {first} on both sides, so it can't run. Name another cell, or other cards, as Second."));
            }

            foreach (var step in RuleItems.Steps(rule.Actions).Where(s => s.Id == (int)ActionEnum.MoveCard))
                if (Looks.MoveLooks.Of(step.Parameters) is { } look && Looks.MoveLooks.IsInstant(look.Animation) &&
                    (look.Leaves != 0 || look.Travels != 0 || look.Lands != 0) && said.Add($"{number} still"))
                    checks.Add(new(CheckSeverityEnum.Tip,
                        $"{name}: a Move Cards that is shown with None, Glow or Glide also says how its cards leave, travel or land, which nobody sees then. Take that out, or choose Normal or Fast."));

            foreach (var block in RuleItems.Blocks(rule.Actions).Where(b => b.AtOnce == true))
            {
                // Steps of every copy of the block count: its rows play together too (one row's pass may land where the next row's starts)
                var steps = RuleItems.Steps(block.Actions).Concat(
                    RuleItems.Blocks(rule.Actions).Where(b => !ReferenceEquals(b, block) && b.Family != null && b.Family == block.Family)
                        .SelectMany(b => RuleItems.Steps(b.Actions))).Where(s => s.Id == (int)ActionEnum.MoveCard).ToList();
                var reached = new HashSet<string>();
                foreach (var step in steps)
                {
                    var from = Cells(step, P.FromPosition, P.FromPositions);
                    if (from.FirstOrDefault(reached.Contains) is { } twice && said.Add($"{number} together {twice}"))
                        checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                            $"{name}: in the \"at the same time\" part, one step puts cards on {CellCalled(c, twice)} and another takes cards from there. " +
                            "They play together, so a card would leave before it has come. Take that step out of the part, or move the cards " +
                            "straight to where they end.", pointer));
                    reached.UnionWith(Cells(step, P.ToPosition, P.ToPositions));
                }
            }
        }

        static string Value(Action step, P id) => step.Parameters.FirstOrDefault(p => p.Id == (int)id)?.Value?.Trim() ?? "";
        static List<string> Cells(Action step, P one, P several) =>
            new[] { Value(step, one), Value(step, several) }.SelectMany(PickCells.Parts).Where(part => int.TryParse(part, out _)).ToList();
    }

    private static string CellCalled(Context c, string number) =>
        c.Game.Grid.GetValueOrDefault(int.Parse(number))?.Label is { } label && !string.IsNullOrWhiteSpace(label) ? $"\"{label.Trim()}\"" : $"cell {number}";

    /// <summary>What a move permission line or a pick says when it refuses a card: its formulas, and whether it is ever read.</summary>
    private static void CheckReason(Context c, string name, string? reason, List<GameCheck> checks, string? never = null, string? at = null)
    {
        if (string.IsNullOrWhiteSpace(reason)) return;
        foreach (Match m in Regex.Matches(reason, @"\{([^{}]*)\}"))
            if (m.Groups[1].Value.Trim().Length > 0)
                CheckFormula(c, $"{name} (when it can't be played)", m.Groups[1].Value.Trim(), checks, hereAllowed: true);
        if (never != null)
            checks.Add(new(CheckSeverityEnum.Tip, $"{name}: nobody ever reads \"{reason.Trim()}\": {never}", at));
    }

    /// <summary>Why this line never refuses a card a player taps (null: it can).</summary>
    private static string? NeverRefuses(MovePermission entry) =>
        !entry.Covers(PermissionDirectionEnum.TakeFrom) ? "the line is only about putting cards down. Write it on the line about taking cards."
        : entry.Effect == PermissionEffectEnum.Allow && string.IsNullOrWhiteSpace(entry.When)
            ? "an Allow line with no \"Only when\" refuses no card. Give the line its condition, or take the words out."
            : null;
}

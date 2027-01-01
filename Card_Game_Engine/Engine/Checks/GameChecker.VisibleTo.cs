using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.63: a step that shows cards to somebody who can never be there, so nobody sees them without anybody having said so: a
/// player variable nothing ever fills, or the player who did it where the game itself does it. Only what is sure is said.
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex OwnedName = new(@"^\s*[\p{L}_][\p{L}\p{N}_]*\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*$");

    private static void CheckSeenByNobody(Context c, List<GameCheck> checks)
    {
        // What the game's start sets off: nobody pressed or moved anything, in its rule and in all inside it. (A rule that a
        // condition starts may follow from what a player did.)
        var atStart = new HashSet<Rule>(ReferenceEqualityComparer.Instance);
        void Mark(Rule rule)
        {
            atStart.Add(rule);
            foreach (var inner in rule.InnerRules) Mark(inner);
        }

        foreach (var rule in c.Game.Rules ?? new())
            if (rule.Triggers is { Count: > 0 } triggers && triggers.All(t => t.Id == (int)TriggerEnum.GameStart)) Mark(rule);

        foreach (var (rule, path) in c.AllRules())
        foreach (var step in rule.Steps)
        {
            if (EngineRegistry.GetAction(step.Id)?.Definition is not { } definition || definition.Parameters.Find(p => p.Id == (int)P.VisibleTo) is not { } list) continue;
            var where = $"{path}: \"{Regex.Replace(definition.NameOf(list), @"\s*\(default[^)]*\)", "")}\" of {definition.Display}";
            var players = PickCells.Parts(Given(step, P.VisibleTo) ?? "").ToList();
            if (players.Count == 0)
            {
                var field = definition.OneFields.Find(f => f.Lists.Contains(list.Id));
                if (field == null || !atStart.Contains(rule) || Given(step, P.VisibleToTeams) != null) continue;
                var choice = definition.Parameters.First(p => p.Id == field.Choice).Options.Find(o => o.Value.ToString() == Given(step, P.Visibility));
                if (choice != null && (choice == Actions.VisibleTo.WhoDidIt || choice == Actions.VisibleTo.TheirTeam))
                    checks.Add(new(CheckSeverityEnum.Tip, $"{where} is \"{choice.Display}\", but the start of the game is nobody's doing, so no player sees the cards. Pick the players."));
                continue;
            }

            if (Given(step, P.VisibleToTeams) != null) continue;
            var missing = players.Select(part => Missing(c, part, atStart.Contains(rule))).ToList();
            if (missing.All(m => m != null))
                checks.Add(new(CheckSeverityEnum.Tip, $"{where}: {string.Join(", and ", missing.Distinct())}, so no player sees the cards. Pick the players."));
        }
    }

    /// <summary>Why this part of a list of players names nobody, ever. Null: it may name somebody.</summary>
    private static string? Missing(Context c, string part, bool atStart)
    {
        if (string.Equals(part.Trim(), "me", StringComparison.OrdinalIgnoreCase))
            return atStart ? "the start of the game is nobody's doing, so \"me\" is nobody" : null;
        if (OwnedName.Match(part) is not { Success: true } named) return null;
        var variable = (c.Game.Variables ?? new()).Find(v => v.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList && Names.OneName.SameWords(v.Name, named.Groups[1].Value));
        if (variable == null || !string.IsNullOrWhiteSpace(variable.InitialValue) || variable.AskAtStart || c.FilledBy(variable.Id).Count > 0) return null;
        // (every step with a box for a variable may change the one that stands there)
        var changed = c.AllRules().SelectMany(r => r.Rule.Steps).Any(step => (EngineRegistry.GetAction(step.Id)?.Definition.Parameters ?? new())
            .Any(p => p.OptionSource == OptionSources.Variables && c.StepVariables(Given(step, (P)p.Id)).Any(v => v.Id == variable.Id)));
        return changed ? null : $"no rule ever puts a player in {part.Trim()}";
    }
}

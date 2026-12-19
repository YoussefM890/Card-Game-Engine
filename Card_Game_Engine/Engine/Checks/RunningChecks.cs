using System.Text.Json;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Triggers;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// Checks for the rule-order mistakes the Haiku and Sonnet runs made (v0.31), found before playing. While playing,
/// the trap detector reports the same mistakes when they actually happen (see Running/TrapDetector).
/// </summary>
internal static class RunningChecks
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static void Run(CreateGame game, List<GameCheck> checks)
    {
        var variables = game.Variables ?? new();
        var rules = game.Rules ?? new();
        StartSetsStartingValue(game, variables, rules, checks);
        OnChangeWaitsForStartingValue(game, variables, rules, checks);
        VariableTriggerComparisons(variables, rules, checks);
        var maybe = new List<string>();
        InnerRulesReadSiblings(game, variables, rules, "", checks, maybe);
        if (maybe.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"Inner rule{(maybe.Count == 1 ? "" : "s")} {string.Join(", ", maybe.Take(6))}" +
                $"{(maybe.Count > 6 ? $" and {maybe.Count - 6} more" : "")} check a variable an earlier inner rule of " +
                "the same rule may change. Inner rules are all decided when their rule fires, so they see the value " +
                "from before. Fine for either/or branches; if one is meant to see the new value, make it a rule of its " +
                "own with a Condition trigger."));
        PlayerValues(game, variables, rules, checks);
    }

    /// <summary>
    /// Game Start sets a variable to the value it starts with, and a rule waits for a condition on it to become
    /// true: the condition was already true before the start, so it never "becomes" true and the rule never runs.
    /// </summary>
    private static void StartSetsStartingValue(CreateGame game, List<VariableDefinition> variables, List<Rule> rules,
        List<GameCheck> checks)
    {
        var players = game.Players ?? new();
        var noOps = new List<VariableDefinition>();
        foreach (var start in rules.Where(r => r.Triggers?.Any(t => t.Id == (int)TriggerEnum.GameStart) == true))
        foreach (var set in (start.Actions ?? new()).Where(a => a.Id == (int)ActionEnum.SetVariable))
        {
            var def = VariableOf(set, variables);
            var value = ValueOf(set);
            if (def != null && def.Scope != VariableScopeEnum.Card && IsReset(def, value, players)) noOps.Add(def);
        }

        if (noOps.Count == 0) return;

        // The starting values, as the rules see them before Game Start.
        Room room;
        try
        {
            room = new Room("check");
            room.LoadGame(JsonSerializer.Deserialize<CreateGame>(JsonSerializer.Serialize(game), Json)!);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or JsonException)
        {
            return;
        }

        var before = GameSnapshot.LiveOf(room);
        for (var i = 0; i < rules.Count; i++)
        foreach (var trigger in (rules[i].Triggers ?? new()).Where(t => t.Id == (int)TriggerEnum.Condition))
        {
            if (!ConditionTrigger.IsOnChange(trigger) || ConditionTrigger.ConditionOf(trigger) is not { } condition) continue;
            var read = noOps.FirstOrDefault(v => Reads(condition, v));
            if (read == null) continue;
            var holds = false;
            room.Quietly(() => holds = ConditionTrigger.Holds(condition, room, before));
            if (!holds) continue;
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{RuleName(rules[i], No(rules, i))} waits for \"{condition}\" to become true, but it is already " +
                $"true before the game starts: {read.Name} starts as {Shown(read, players)} and Game Start sets it to " +
                "that again, which changes nothing, so the rule never runs. Give the variable a different starting " +
                "value, or do that part in the Game Start rule itself."));
        }
    }

    /// <summary>
    /// v0.50: a Variable trigger set to "On change" that waits for the value the variable starts with ("Turn = Player 1"
    /// while Turn starts as Player 1) never fires at the start of the game: a starting value is not a change. A tip,
    /// not a new setting: starting the variable as nobody (or 0) and setting it at Game Start does the same.
    /// Left alone when a Game Start rule sets the variable to something else, as that is a change.
    /// </summary>
    private static void OnChangeWaitsForStartingValue(CreateGame game, List<VariableDefinition> variables,
        List<Rule> rules, List<GameCheck> checks)
    {
        var players = game.Players ?? new();
        var startChanges = new HashSet<int>();
        foreach (var start in rules.Where(r => r.Triggers?.Any(t => t.Id == (int)TriggerEnum.GameStart) == true))
            startChanges.UnionWith(Changed(game, start.Actions, variables));

        foreach (var (rule, path) in Walk(rules, ""))
        foreach (var trigger in (rule.Triggers ?? new()).Where(t => t.Id == (int)TriggerEnum.Variable))
        {
            var parameters = trigger.Parameters ?? new();
            if (!int.TryParse(parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Variable)?.Value, out var id)
                || variables.FirstOrDefault(v => v.Id == id) is not { Scope: not VariableScopeEnum.Card } def
                || startChanges.Contains(def.Id))
                continue;
            var behaviour = parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.TriggerBehavior)?.Value;
            if (int.TryParse(behaviour, out var b) && b != (int)TriggerBehaviourOptionEnum.OnChange) continue;
            var wanted = parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.EqualTo)?.Value;
            if (string.IsNullOrWhiteSpace(wanted) || Expression.LooksLikeFormula(wanted) || !IsReset(def, wanted, players))
                continue;
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{RuleName(rule, path)} waits for {def.Name} to become {Shown(def, players)}, but {def.Name} starts as " +
                $"{Shown(def, players)}, so this doesn't fire at the start of the game. Start it as nobody (or 0) and set " +
                "it at Game Start."));
        }
    }

    /// <summary>
    /// v0.51: a Variable trigger needs a comparison, except Whenever it changes, which takes none (one it has is not
    /// used, so it says so instead of leaving the creator to wonder why "Score = 5" fires on every change).
    /// </summary>
    private static void VariableTriggerComparisons(List<VariableDefinition> variables, List<Rule> rules, List<GameCheck> checks)
    {
        var compares = new[] { TriggerParameterEnum.EqualTo, TriggerParameterEnum.NotEqualTo, TriggerParameterEnum.LessThan, TriggerParameterEnum.GreaterThan };
        foreach (var (rule, path) in Walk(rules, ""))
        foreach (var trigger in (rule.Triggers ?? new()).Where(t => t.Id == (int)TriggerEnum.Variable))
        {
            var parameters = trigger.Parameters ?? new();
            if (!int.TryParse(parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Variable)?.Value, out var id)
                || variables.FirstOrDefault(v => v.Id == id) is not { } def)
                continue;
            var whenever = parameters.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.TriggerBehavior)?.Value?.Trim() ==
                           ((int)TriggerBehaviourOptionEnum.WheneverItChanges).ToString();
            var compared = parameters.Any(p => compares.Contains((TriggerParameterEnum)p.Id) && !string.IsNullOrWhiteSpace(p.Value));
            if (whenever && compared)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{RuleName(rule, path)}: {def.Name} is watched \"whenever it changes\", so its comparison is not used. " +
                    "Take the comparison out, or choose On Change to fire only when it becomes that value."));
            else if (!whenever && !compared)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{RuleName(rule, path)}: the Variable trigger on {def.Name} has no comparison, so it never fires. " +
                    "Add one (Equal To, Less Than...), or choose Whenever It Changes."));
        }
    }

    /// <summary>
    /// Inner rules are decided when their rule fires, before any of its actions run. One that reads a variable the
    /// rule (or an earlier inner rule) sets sees the old value: "add 1 to Cards played", then "Cards played = 4".
    /// Sure cases are warnings: the rule's own actions or an inner rule that always runs set it, or the reader looks
    /// at nothing else (it waits for that result). An inner rule that sets it only sometimes may be an either/or
    /// branch ("the first card sets the lead suit" / "a later card compares with it"), so those are one tip.
    /// Setting a variable back to its starting value (clean-up at the end of a branch) doesn't count.
    /// </summary>
    private static void InnerRulesReadSiblings(CreateGame game, List<VariableDefinition> variables, List<Rule> rules,
        string prefix, List<GameCheck> checks, List<string> maybe)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            var path = $"{prefix}{No(rules, i)}";
            var inner = rule.Rules ?? new();
            var byRule = Changed(game, rule.Actions, variables);
            var always = new HashSet<int>(byRule);
            var sometimes = new HashSet<int>();
            for (var j = 0; j < inner.Count; j++)
            {
                var innerPath = $"{path}.{No(inner, j)}";
                var reads = variables.Where(v => StateTriggersRead(inner[j], v)).ToList();
                var sure = reads.FirstOrDefault(v => always.Contains(v.Id))
                           ?? (reads.Count > 0 && reads.All(v => sometimes.Contains(v.Id)) && !ReadsCards(inner[j])
                               ? reads[0]
                               : null);
                if (sure != null)
                    checks.Add(new(CheckSeverityEnum.Warning,
                        $"{RuleName(inner[j], innerPath)} checks {sure.Name}, which " +
                        $"{(byRule.Contains(sure.Id) ? $"rule {path}" : "an earlier inner rule")} changes. Inner rules " +
                        $"are decided when rule {path} fires, before its actions run, so it sees the old {sure.Name}. " +
                        "To react to the new value, make it a rule of its own with a Condition trigger."));
                else if (reads.FirstOrDefault(v => sometimes.Contains(v.Id)) is { } read)
                    maybe.Add($"{innerPath} ({read.Name})");

                // What this inner rule (and its own inner rules) changes is unseen by the inner rules after it.
                var changes = Changed(game, Flatten(inner[j]).SelectMany(r => r.Actions ?? new()), variables);
                (AlwaysRuns(inner[j]) ? always : sometimes).UnionWith(changes);
            }

            InnerRulesReadSiblings(game, variables, inner, path + ".", checks, maybe);
        }
    }

    /// <summary>A Player variable set to a plain value that is no player, e.g. 0 to mean "nobody".</summary>
    private static void PlayerValues(CreateGame game, List<VariableDefinition> variables, List<Rule> rules,
        List<GameCheck> checks)
    {
        var players = game.Players ?? new();
        foreach (var (rule, path) in Walk(rules, ""))
        foreach (var set in (rule.Actions ?? new()).Where(a => a.Id == (int)ActionEnum.SetVariable))
        {
            if (VariableOf(set, variables) is not { Type: VariableTypeEnum.Player or VariableTypeEnum.PlayerList } def)
                continue;
            var value = ValueOf(set)?.Trim() ?? "";
            string? wrong = null;
            if (!Expression.LooksLikeFormula(value))
            {
                try
                {
                    VariableValues.Parse(def, value, players);
                }
                catch (ArgumentException)
                {
                    wrong = $"\"{value}\" is not a player";
                }
            }
            else if (System.Text.RegularExpressions.Regex.Match(value, @"^(?:[\p{L}_][\p{L}\p{N}_]*\s*\.\s*)+([\p{L}_][\p{L}\p{N}_]*)$") is { Success: true } m
                     && variables.FirstOrDefault(v => string.Equals(v.Name.Trim(), m.Groups[1].Value.Trim(),
                         StringComparison.OrdinalIgnoreCase)) is { Type: not (VariableTypeEnum.Player or VariableTypeEnum.PlayerList) } other)
            {
                wrong = $"{other.Name} is not a player variable";
            }

            if (wrong != null)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{RuleName(rule, path)} sets Player variable {def.Name} to {value}, but {wrong}. Use a player " +
                    "(a seat name, \"me\" or a Player variable), or leave the value empty for nobody."));
        }
    }

    // ---- Helpers ----

    private static VariableDefinition? VariableOf(Models.Global.Classes.Action action, List<VariableDefinition> variables) =>
        int.TryParse(action.Parameters?.FirstOrDefault(p => p.Id == (int)P.Variable)?.Value, out var id)
            ? variables.FirstOrDefault(v => v.Id == id)
            : null;

    private static string? ValueOf(Models.Global.Classes.Action action) =>
        action.Parameters?.FirstOrDefault(p => p.Id == (int)P.Value)?.Value;

    /// <summary>The variables actions change, leaving out setting one back to its starting value (a reset).</summary>
    private static HashSet<int> Changed(CreateGame game, IEnumerable<Models.Global.Classes.Action>? actions,
        List<VariableDefinition> variables)
    {
        var players = game.Players ?? new();
        var resets = (actions ?? Enumerable.Empty<Models.Global.Classes.Action>())
            .Where(a => a.Id == (int)ActionEnum.SetVariable && VariableOf(a, variables) is { } def && IsReset(def, ValueOf(a), players))
            .ToHashSet();
        return SetBy(actions?.Where(a => !resets.Contains(a)), variables);
    }

    private static bool IsReset(VariableDefinition def, string? value, IReadOnlyList<Player> players)
    {
        if (Expression.LooksLikeFormula(value)) return false;
        try
        {
            return VariableValues.Parse(def, value, players) == VariableValues.Initial(def, players);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>An inner rule with no condition of its own (or "true") runs every time its rule fires.</summary>
    private static bool AlwaysRuns(Rule rule) =>
        (rule.Triggers ?? new()).Count == 0 ||
        rule.Triggers!.Any(t => t.Id == (int)TriggerEnum.Condition &&
                                string.Equals(ConditionTrigger.ConditionOf(t)?.Trim(), "true", StringComparison.OrdinalIgnoreCase));

    /// <summary>Its conditions look at cards too (cards(), or a card's value like cell(82).top.Rank).</summary>
    private static bool ReadsCards(Rule rule) =>
        (rule.Triggers ?? new()).Any(t => t.Id != (int)TriggerEnum.Condition && t.Id != (int)TriggerEnum.Variable ||
                                          ConditionTrigger.ConditionOf(t) is { } c &&
                                          System.Text.RegularExpressions.Regex.IsMatch(c, @"\(|\.\s*(top|cards|first|last)\b"));

    /// <summary>The variables Set / Add To / Advance Variable actions change.</summary>
    private static HashSet<int> SetBy(IEnumerable<Models.Global.Classes.Action>? actions, List<VariableDefinition> variables) =>
        (actions ?? Enumerable.Empty<Models.Global.Classes.Action>())
        .Where(a => a.Id is (int)ActionEnum.SetVariable or (int)ActionEnum.ChangeVariable or (int)ActionEnum.AdvanceVariable)
        .Select(a => VariableOf(a, variables)?.Id).Where(id => id != null).Select(id => id!.Value).ToHashSet();

    /// <summary>Whether a rule's own Condition or Variable triggers look at the variable.</summary>
    private static bool StateTriggersRead(Rule rule, VariableDefinition variable) =>
        (rule.Triggers ?? new()).Any(t => t.Id switch
        {
            (int)TriggerEnum.Condition => ConditionTrigger.ConditionOf(t) is { } c && Reads(c, variable),
            (int)TriggerEnum.Variable => EngineRegistry.GetTrigger(t.Id)?.Definition.Parameters
                .Where(d => d.OptionSource == OptionSources.Variables)
                .Any(d => t.Parameters?.Any(p => p.Id == d.Id && p.Value == variable.Id.ToString()) == true) == true,
            _ => false,
        });

    /// <summary>A formula reads the variable: its name after a dot (game.Turn, me.Score).</summary>
    private static bool Reads(string formula, VariableDefinition variable) =>
        Expression.NamesRead(formula).Contains(variable.Name.Trim());

    private static string Shown(VariableDefinition def, IReadOnlyList<Player> players) =>
        VariableValues.Display(def, VariableValues.Initial(def, players), players) is { Length: > 0 } shown
            ? shown
            : "empty";

    private static string RuleName(Rule rule, string path) =>
        string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";

    private static IEnumerable<Rule> Flatten(Rule rule) =>
        new[] { rule }.Concat((rule.Rules ?? new()).SelectMany(Flatten));

    /// <summary>
    /// A rule's number as the builder shows it: the copies a part for each row of a table became (one family) are
    /// the one rule they were written as (v0.50 review: Frontline's second rule was called Rule 3).
    /// </summary>
    private static string No(List<Rule> rules, int index)
    {
        var number = 0;
        for (var i = 0; i <= index; i++)
            if (i == 0 || string.IsNullOrEmpty(rules[i].Family) || rules[i].Family != rules[i - 1].Family) number++;
        return number.ToString();
    }

    private static IEnumerable<(Rule Rule, string Path)> Walk(List<Rule> rules, string prefix)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            yield return (rules[i], $"{prefix}{No(rules, i)}");
            foreach (var inner in Walk(rules[i].Rules ?? new(), $"{prefix}{No(rules, i)}."))
                yield return inner;
        }
    }
}


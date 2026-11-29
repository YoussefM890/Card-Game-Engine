using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>How serious a finding is: it won't work, it is probably wrong, or it could be tidier.</summary>
public enum CheckSeverityEnum
{
    Error = 0,
    Warning = 1,
    Tip = 2,
}

/// <summary>One finding about a game setup, written for creators (and fed back to the AI on request).</summary>
public record GameCheck(CheckSeverityEnum Severity, string Message);

/// <summary>
/// Checks a game setup against fixed rules without running it (and without any AI): limits, unknown or
/// removed ids, positions, players, formulas, private cells, board symmetry and tidiness. New checks are
/// added as methods called from <see cref="Check"/>.
/// </summary>
public static class GameChecker
{
    private const int MaxPlayers = 6;
    private const int MaxButtons = 6;

    public static List<GameCheck> Check(CreateGame game)
    {
        var checks = new List<GameCheck>();
        var context = new Context(game);

        CheckLimits(context, checks);
        foreach (var (rule, path) in context.AllRules())
            CheckRule(context, rule, path, checks);
        CheckButtons(context, checks);
        CheckPrivateCells(context, checks);
        CheckPermissions(context, checks);
        CheckUnusedCells(context, checks);
        CheckSymmetry(context, checks);
        CheckClutter(context, checks);

        return checks
            .GroupBy(c => c)               // the same finding once
            .Select(g => g.Key)
            .OrderBy(c => c.Severity)
            .ToList();
    }

    /// <summary>The game plus things several checks need.</summary>
    private class Context
    {
        public Context(CreateGame game)
        {
            Game = game;
            CellCount = Math.Max(0, game.Width * game.Height);
            VariableNames = (game.Variables ?? new()).Select(v => v.Name.Trim().ToLowerInvariant()).ToHashSet();
        }

        public CreateGame Game { get; }
        public int CellCount { get; }
        public HashSet<string> VariableNames { get; }

        /// <summary>Cells any rule refers to (deal targets, piles...).</summary>
        public HashSet<int> ReferencedCells { get; } = new();

        public IEnumerable<(Rule Rule, string Path)> AllRules()
        {
            IEnumerable<(Rule, string)> Walk(List<Rule>? rules, string prefix)
            {
                for (var i = 0; i < (rules?.Count ?? 0); i++)
                {
                    var rule = rules![i];
                    var path = $"{prefix}{i + 1}";
                    var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {path}" : $"Rule {path} ({rule.Description})";
                    yield return (rule, name);
                    foreach (var inner in Walk(rule.Rules, path + "."))
                        yield return inner;
                }
            }

            return Walk(Game.Rules, "");
        }

        public string PlayerName(int id) => Game.Players.FirstOrDefault(p => p.Id == id)?.Role ?? id.ToString();
    }

    private static void CheckLimits(Context c, List<GameCheck> checks)
    {
        if (c.Game.Players.Count > MaxPlayers)
            checks.Add(new(CheckSeverityEnum.Error, $"{c.Game.Players.Count} players: the builder allows at most {MaxPlayers}."));
        if (c.Game.ManualTriggers.Count > MaxButtons)
            checks.Add(new(CheckSeverityEnum.Error, $"{c.Game.ManualTriggers.Count} buttons: the builder allows at most {MaxButtons}."));
        if (c.CellCount == 0)
            checks.Add(new(CheckSeverityEnum.Error, "The board has no cells (width or height is 0)."));
        else if (c.Game.StartingPosition < 0 || c.Game.StartingPosition >= c.CellCount)
            checks.Add(new(CheckSeverityEnum.Error,
                $"The starting deck is placed in cell {c.Game.StartingPosition}, outside the board."));
        foreach (var key in c.Game.Grid.Keys.Where(k => k < 0 || k >= c.CellCount))
            checks.Add(new(CheckSeverityEnum.Error, $"The grid sets up cell {key}, outside the {c.Game.Width}×{c.Game.Height} board."));
    }

    private static void CheckRule(Context c, Rule rule, string name, List<GameCheck> checks)
    {
        foreach (var trigger in rule.Triggers ?? new())
        {
            if (trigger.Id < 0)
            {
                if (c.Game.ManualTriggers.All(t => t.Id != trigger.Id))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: button {trigger.Id} does not exist."));
                continue;
            }

            var definition = EngineRegistry.GetTrigger(trigger.Id)?.Definition;
            if (definition == null)
            {
                checks.Add(new(CheckSeverityEnum.Error, trigger.Id is 3 or 5 or 6
                    ? $"{name}: trigger {trigger.Id} (old score trigger) was removed; use Variable or Condition."
                    : $"{name}: unknown trigger {trigger.Id}."));
                continue;
            }

            CheckParameters(c, name, definition, trigger.Parameters, checks);
        }

        foreach (var action in rule.Actions ?? new())
        {
            var definition = EngineRegistry.GetAction(action.Id)?.Definition;
            if (definition == null)
            {
                checks.Add(new(CheckSeverityEnum.Error, action.Id is 4 or 5
                    ? $"{name}: action {action.Id} (old score action) was removed; use Add To / Set Variable."
                    : $"{name}: unknown action {action.Id}."));
                continue;
            }

            CheckParameters(c, name, definition, action.Parameters, checks);
            if (definition.Key == "moveCard") CheckMoveVisibility(c, name, action, checks);
        }
    }

    private static void CheckParameters(Context c, string name, ElementDefinition definition, List<Parameter> parameters,
        List<GameCheck> checks)
    {
        foreach (var parameter in parameters ?? new())
        {
            var def = definition.Parameters.FirstOrDefault(p => p.Id == parameter.Id);
            if (def == null)
            {
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {definition.Display} has no parameter {parameter.Id}."));
                continue;
            }

            var value = parameter.Value?.Trim() ?? "";
            if (def.Default != null && value == def.Default)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{name}: \"{def.Display}\" = {value} is the default; it can be left out."));

            if (def.Key.Contains("position", StringComparison.OrdinalIgnoreCase))
                CheckPositions(c, name, def.Display, value, checks);

            if (def.OptionSource is OptionSources.Players or OptionSources.PlayersOrMe)
                CheckPlayers(c, name, def.Display, value, checks);

            var isFormula = def.Key is "condition" ||
                            (def.Type == ParameterTypeEnum.VariableValue || def.Key is "value" or "steps" or "player")
                            && Expression.LooksLikeFormula(value);
            if (isFormula) CheckFormula(c, name, value, checks);
        }
    }

    private static void CheckPositions(Context c, string name, string label, string value, List<GameCheck> checks)
    {
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, out var cell))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" has \"{part}\", which is not a cell number."));
            else if (cell < 0 || cell >= c.CellCount)
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" uses cell {cell}, outside the board."));
            else
                c.ReferencedCells.Add(cell);
        }
    }

    private static void CheckPlayers(Context c, string name, string label, string value, List<GameCheck> checks)
    {
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var known = string.Equals(part, "me", StringComparison.OrdinalIgnoreCase) ||
                        (int.TryParse(part, out var id) && c.Game.Players.Any(p => p.Id == id)) ||
                        c.Game.Players.Any(p => string.Equals(p.Role, part, StringComparison.OrdinalIgnoreCase));
            if (!known)
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" has \"{part}\", which is not a player."));
        }
    }

    private static void CheckFormula(Context c, string name, string formula, List<GameCheck> checks)
    {
        try
        {
            foreach (var variable in Expression.Check(formula))
            {
                if (!c.VariableNames.Contains(variable.ToLowerInvariant()))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\" uses [{variable}], which is not a variable."));
            }
        }
        catch (ExpressionException e)
        {
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {e.Message}"));
        }
    }

    /// <summary>A Move Cards visibility that only repeats the target cells' own visibility.</summary>
    private static void CheckMoveVisibility(Context c, string name, Action action, List<GameCheck> checks)
    {
        var visibility = action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.Visibility)?.Value?.Trim();
        if (visibility is not ("2" or "3")) return;

        var targets = (action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.ToPosition)?.Value ??
                       action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.ToPositions)?.Value ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => int.TryParse(t, out var n) ? n : -1).ToList();
        if (targets.Count == 0) return;

        if (targets.All(t => CellVisibility(c, t).ToString() == visibility))
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{name}: Move Cards sets visibility {visibility}, which the target cells already have; leave it out."));
    }

    private static void CheckButtons(Context c, List<GameCheck> checks)
    {
        foreach (var button in c.Game.ManualTriggers)
        {
            if (!string.IsNullOrWhiteSpace(button.AvailableWhen))
                CheckFormula(c, $"Button \"{button.Name}\" (available when)", button.AvailableWhen, checks);

            if (c.AllRules().All(r => r.Rule.Triggers?.All(t => t.Id != button.Id) ?? true))
                checks.Add(new(CheckSeverityEnum.Warning, $"Button \"{button.Name}\" has no rule, so it does nothing."));
        }
    }

    /// <summary>Every player should have a cell only they (or their team) can see: their hand.</summary>
    private static void CheckPrivateCells(Context c, List<GameCheck> checks)
    {
        foreach (var player in c.Game.Players)
        {
            var hasPrivate = c.Game.Grid.Values.Any(cell =>
                (int)cell.Visibility == 4 &&
                (cell.VisibleTo.Contains(player.Id) || (player.TeamId is { } t && cell.VisibleToTeams.Contains(t))));
            if (!hasPrivate)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{player.Role} has no cell only they can see. If they hold a hand, make those cells visible to " +
                    $"{player.Role} (Specific). Ignore this for games where players don't see their own cards."));

            foreach (var (id, cell) in c.Game.Grid)
            {
                var label = cell.Label ?? "";
                if ((int)cell.Visibility == 3 &&
                    label.Contains(player.Role, StringComparison.OrdinalIgnoreCase) &&
                    label.Contains("hand", StringComparison.OrdinalIgnoreCase))
                    checks.Add(new(CheckSeverityEnum.Warning,
                        $"Cell {id} (\"{label}\") is hidden from everyone, {player.Role} included."));
            }
        }
    }

    /// <summary>
    /// Board symmetry: every used cell (labelled or used by a rule) should have a used partner on the
    /// opposite side (the board turned 180°), so every player sees the same layout from their seat.
    /// </summary>
    private static void CheckSymmetry(Context c, List<GameCheck> checks)
    {
        if (c.Game.Players.Count < 2 || c.CellCount == 0) return;

        var used = c.ReferencedCells
            .Concat(c.Game.Grid.Where(kv => !string.IsNullOrWhiteSpace(kv.Value.Label)).Select(kv => kv.Key))
            .Where(i => i >= 0 && i < c.CellCount)
            .ToHashSet();
        used.Remove(c.Game.StartingPosition); // where the starting deck lands (often the draw pile)

        // A player's own cell must face another player's own cell; a shared cell must face a shared cell.
        bool IsPrivate(int cell) => c.Game.Grid.TryGetValue(cell, out var item) && (int)item.Visibility == 4;
        var lonely = used.Where(i => !used.Contains(c.CellCount - 1 - i)).OrderBy(i => i).ToList();
        var mismatched = used
            .Where(i => used.Contains(c.CellCount - 1 - i) && i < c.CellCount - 1 - i)
            .Where(i => IsPrivate(i) != IsPrivate(c.CellCount - 1 - i))
            .OrderBy(i => i)
            .ToList();

        if (lonely.Count > 0)
            checks.Add(new(CheckSeverityEnum.Warning,
                $"The board isn't symmetric: cells {string.Join(", ", lonely.Take(8))}" +
                $"{(lonely.Count > 8 ? ", …" : "")} have no matching cell on the opposite side. Mirror each " +
                "player's area and keep shared cells (table, draw pile) in the middle."));
        if (mismatched.Count > 0)
            checks.Add(new(CheckSeverityEnum.Warning,
                "The board isn't symmetric: " + string.Join(", ", mismatched.Take(6).Select(i =>
                    $"cell {i} ({(IsPrivate(i) ? "a player's own" : "shared")}) faces cell {c.CellCount - 1 - i} " +
                    $"({(IsPrivate(c.CellCount - 1 - i) ? "a player's own" : "shared")})")) +
                ". Each player's area should face the opponent's area, with shared cells in the middle."));
    }

    /// <summary>Cells with settings that nothing uses (not labelled, no rule) only clutter the setup.</summary>
    private static void CheckClutter(Context c, List<GameCheck> checks)
    {
        var unused = c.Game.Grid
            .Where(kv => string.IsNullOrWhiteSpace(kv.Value.Label) && !kv.Value.Unused &&
                         !c.ReferencedCells.Contains(kv.Key) && kv.Key != c.Game.StartingPosition)
            .Select(kv => kv.Key)
            .OrderBy(k => k)
            .ToList();
        if (unused.Count >= 3)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{unused.Count} cells ({string.Join(", ", unused.Take(8))}{(unused.Count > 8 ? ", …" : "")}) have " +
                "settings but no label and no rule uses them; leave them out of \"grid\"."));
    }

    /// <summary>Move permissions: real cells, players and teams, working formulas, and a game people can play.</summary>
    private static void CheckPermissions(Context c, List<GameCheck> checks)
    {
        var settings = c.Game.Permissions;
        if (settings == null || settings.IsEmpty)
        {
            // A turn variable without permissions: buttons follow the turn, but anyone can move cards anytime.
            var turnVariable = (c.Game.Variables ?? new()).FirstOrDefault(v =>
                v.Type == Variables.VariableTypeEnum.Player && v.Scope == Variables.VariableScopeEnum.Game);
            if (turnVariable != null && c.Game.Players.Count > 1)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"The game tracks [{turnVariable.Name}] but has no move permissions, so anyone can move any " +
                    "card at any time. Turn on Move Permissions and allow each player's moves only when " +
                    $"[{turnVariable.Name}] = me (if it is a turn), so hand moves follow the turn too."));
            return;
        }

        var teamIds = (c.Game.Teams ?? new()).Select(t => t.Id).ToHashSet();
        for (var i = 0; i < settings.Entries.Count; i++)
        {
            var entry = settings.Entries[i];
            var name = string.IsNullOrWhiteSpace(entry.Description)
                ? $"Move permission {i + 1}"
                : $"Move permission {i + 1} ({entry.Description})";

            foreach (var cell in entry.Cells.Where(cell => cell < 0 || cell >= c.CellCount))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: cell {cell} is outside the board."));
            foreach (var id in entry.PlayerIds.Where(id => c.Game.Players.All(p => p.Id != id)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: player {id} does not exist."));
            foreach (var id in entry.TeamIds.Where(id => !teamIds.Contains(id)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: team {id} does not exist."));
            if (!string.IsNullOrWhiteSpace(entry.When))
                CheckFormula(c, $"{name} (when)", entry.When, checks);

            if (entry.Visibilities.Count > 0 &&
                (entry.Effect == PermissionEffectEnum.Deny || entry.Direction == PermissionDirectionEnum.TakeFrom))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{name}: visibility choices only matter on Allow entries that cover dropping; they are ignored here."));
            if (entry.Visibilities.Any(v => !Enum.IsDefined(typeof(Models.Global.Enums.ParameterOptions.ActionOptions.VisibilityOptionEnum), v)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: unknown visibility choice in {string.Join(", ", entry.Visibilities)}."));
        }

        if (settings.DenyByDefault && settings.Entries.All(e => e.Effect == PermissionEffectEnum.Deny))
            checks.Add(new(CheckSeverityEnum.Warning,
                "Move permissions deny every move and no entry allows any, so nobody can move cards by hand. " +
                "That's fine if the game is played only with buttons."));
    }

    /// <summary>Unused cells are hidden: the starting deck and rules shouldn't put cards there.</summary>
    private static void CheckUnusedCells(Context c, List<GameCheck> checks)
    {
        var unused = c.Game.Grid.Where(kv => kv.Value.Unused).Select(kv => kv.Key).ToHashSet();
        if (unused.Count == 0) return;

        if (unused.Contains(c.Game.StartingPosition))
            checks.Add(new(CheckSeverityEnum.Error,
                $"The starting deck lands in cell {c.Game.StartingPosition}, which is marked as not used."));
        var referenced = c.ReferencedCells.Where(unused.Contains).OrderBy(i => i).ToList();
        if (referenced.Count > 0)
            checks.Add(new(CheckSeverityEnum.Warning,
                $"Rules use cells {string.Join(", ", referenced)}, which are marked as not used (players won't see them)."));
        foreach (var (id, cell) in c.Game.Grid.Where(kv => kv.Value.Unused && !string.IsNullOrWhiteSpace(kv.Value.Label)))
            checks.Add(new(CheckSeverityEnum.Tip, $"Cell {id} is marked as not used but has the label \"{cell.Label}\"."));
    }

    private static int CellVisibility(Context c, int cell) =>
        c.Game.Grid.TryGetValue(cell, out var item) ? (int)item.Visibility : 2;
}

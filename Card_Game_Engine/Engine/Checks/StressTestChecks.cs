using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// Checks for the mistakes the Crown &amp; Sabotage stress test found in an AI-made game (v0.30): cheat doors in the
/// move permissions, flags nothing sets, hands stacked in one cell, a seat's cells on the wrong side, too many
/// variables on show. None of them blocks a game; they tell the creator (and the AI fix loop) what to look at.
/// </summary>
internal static class StressTestChecks
{
    private const int MoveCards = (int)ActionEnum.MoveCard;
    private const int SetVariable = (int)ActionEnum.SetVariable;

    public static void Run(CreateGame game, List<GameCheck> checks)
    {
        var grid = game.Grid ?? new();
        var players = game.Players ?? new();
        int? TeamOf(int player) => players.FirstOrDefault(p => p.Id == player)?.TeamId;

        // Who a private cell (visibility 4) belongs to: its players and the members of its teams.
        HashSet<int> Owners(int cell)
        {
            if (!grid.TryGetValue(cell, out var item) || (int)item.Visibility != 4) return new();
            var owners = new HashSet<int>(item.VisibleTo ?? new());
            foreach (var team in item.VisibleToTeams ?? new())
                owners.UnionWith(players.Where(p => p.TeamId == team).Select(p => p.Id));
            return owners;
        }

        string Name(int player) => players.FirstOrDefault(p => p.Id == player)?.Role ?? player.ToString();

        var permissions = game.Permissions?.Entries ?? new();
        // A line written for each row of a table is one line, as the builder numbers it (v0.50)
        int LineNo(int index)
        {
            var line = 0;
            for (var i = 0; i <= index; i++)
                if (i == 0 || string.IsNullOrEmpty(permissions[i].Family) || permissions[i].Family != permissions[i - 1].Family) line++;
            return line;
        }
        for (var i = 0; i < permissions.Count; i++)
        {
            var entry = permissions[i];
            if (entry.Effect != PermissionEffectEnum.Allow || !entry.Covers(PermissionDirectionEnum.TakeFrom)) continue;
            var label = string.IsNullOrWhiteSpace(entry.Description)
                ? $"Move permission {LineNo(i)}"
                : $"Move permission {LineNo(i)} ({entry.Description})";
            var privateCells = entry.Cells.Where(c => Owners(c).Count > 0).ToList();
            if (privateCells.Count == 0) continue;

            if (entry.ForEveryone)
            {
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{label} lets every player take cards from players' own cells ({string.Join(", ", privateCells.Take(6))}). " +
                    "Name the players or teams it is for, so nobody takes from someone else's hand."));
                continue;
            }

            var intruders = players.Where(p => entry.IsAbout(p.Id, TeamOf(p.Id)))
                .SelectMany(p => privateCells.Where(c => !Owners(c).Contains(p.Id)).Select(c => (Player: p.Id, Cell: c)))
                .ToList();
            if (intruders.Count > 0)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{label} lets {Name(intruders[0].Player)} take cards from cell {intruders[0].Cell}, which only other " +
                    "players see (another player's hand). Limit each player to their own cells and the shared ones."));
        }

        // Putting cards on another player's own cell: right for passing or giving cards, wrong when it is meant
        // to be the player's own play spot (an AI once made one seat's play slot another seat's hand cell).
        for (var i = 0; i < permissions.Count; i++)
        {
            var entry = permissions[i];
            if (entry.Effect != PermissionEffectEnum.Allow || !entry.Covers(PermissionDirectionEnum.DropOnto) ||
                entry.ForEveryone) continue;
            var label = string.IsNullOrWhiteSpace(entry.Description)
                ? $"Move permission {LineNo(i)}"
                : $"Move permission {LineNo(i)} ({entry.Description})";
            var foreign = players.Where(p => entry.IsAbout(p.Id, TeamOf(p.Id)))
                .SelectMany(p => entry.Cells.Where(c => Owners(c) is { Count: > 0 } o && !o.Contains(p.Id))
                    .Select(c => (Player: p.Id, Cell: c)))
                .FirstOrDefault();
            if (foreign != default)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{label} lets {Name(foreign.Player)} put cards on cell {foreign.Cell}, which only other players see " +
                    "(another player's hand). Fine for passing or giving cards; if it is meant as their own play spot, " +
                    "use a cell everyone sees."));
        }

        var rules = AllRules(game.Rules ?? new()).ToList();
        var actions = rules.SelectMany(r => r.Steps).ToList();

        // A yes/no flag nothing ever sets ("once per player" that never becomes yes)
        foreach (var variable in (game.Variables ?? new()).Where(v =>
                     v.Type == VariableTypeEnum.Boolean && v.Scope != VariableScopeEnum.Card))
        {
            // Setting it back to its starting value (a round reset) doesn't count: something must turn it on
            var start = (variable.InitialValue ?? "false").Trim().ToLowerInvariant();
            // (v0.53: or a formula in the Variable box that can give it)
            // (v0.58: a question a player answers sets it too; v0.60: a vote)
            var isSet = actions.Any(a => a.Id is SetVariable or (int)ActionEnum.Ask or (int)ActionEnum.CallVote &&
                                         Tables.VariableColumns.OfStep(a.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.Variable)?.Value,
                                             game.Tables, game.Variables).Any(v => v.Id == variable.Id) &&
                                         (a.Id != SetVariable || (a.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.Value)?.Value ?? "")
                                         .Trim().ToLowerInvariant() is var value && value != start &&
                                         !(start == "false" && value == "no") && !(start == "true" && value == "yes")));
            if (!isSet && !StartValues.IsFormula(variable, game.Players ?? new()))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Yes/No variable \"{variable.Name}\" is never set by any rule, so it stays " +
                    $"\"{(variable.InitialValue == "true" ? "Yes" : "No")}\". If it marks something done once (a swap, " +
                    "a bonus), set it in the rule that does it."));
        }

        // Several cards dealt into one cell a player picks from: only the top one can ever be played (unless the cell
        // lets players take any card, v0.35)
        bool TakesAny(int cell) => grid.TryGetValue(cell, out var item) &&
                                   Cells.CellLayouts.TryParseTake(item.Take, out var take) &&
                                   take == Cells.CellTakeEnum.Any;
        var takeable = permissions.Where(e => e.Effect == PermissionEffectEnum.Allow &&
                                              e.Covers(PermissionDirectionEnum.TakeFrom))
            .SelectMany(e => e.Cells).ToHashSet();
        var stacked = new SortedSet<int>();
        foreach (var move in actions.Where(a => a.Id == MoveCards))
        {
            var count = move.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.CardCount)?.Value ?? "1";
            if (!int.TryParse(count, out var n) || n == 1) continue;
            var targets = move.Parameters
                .Where(p => p.Id is (int)ActionParameterEnum.ToPosition or (int)ActionParameterEnum.ToPositions)
                .SelectMany(p => (p.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                .Select(t => int.TryParse(t.Trim(), out var c) ? c : -1);
            foreach (var cell in targets.Where(c => takeable.Contains(c) && Owners(c).Count > 0 && !TakesAny(c)))
                stacked.Add(cell);
        }

        if (stacked.Count > 0)
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                $"Several cards are dealt into cell {string.Join(", ", stacked.Take(6))}, which a player plays from: a " +
                "cell gives only its top card, so they can never choose. Let the cell take any card (take: any, best " +
                "with a fan layout over merged cells), or use one cell per card and deal 1 card to each."));

        // Each player's own cells on their side of the board
        if (game.Width > 0 && game.Height > 0)
        {
            foreach (var player in players)
            {
                var own = grid.Values.Where(g => !g.Unused && (int)g.Visibility == 4 &&
                                                 g.VisibleTo is { Count: 1 } && g.VisibleTo[0] == player.Id &&
                                                 (g.VisibleToTeams?.Count ?? 0) == 0)
                    .Select(g => g.Id).ToList();
                if (own.Count == 0) continue;
                var row = own.Average(c => c / game.Width);
                var col = own.Average(c => c % game.Width);
                var (side, wrong) = (int)player.Perspective switch
                {
                    1 => ("bottom", row < (game.Height - 1) / 2.0),
                    2 => ("top", row > (game.Height - 1) / 2.0),
                    3 => ("left", col > (game.Width - 1) / 2.0),
                    4 => ("right", col < (game.Width - 1) / 2.0),
                    _ => ("", false),
                };
                if (wrong)
                    checks.Add(new(CheckSeverityEnum.Tip,
                        $"{player.Role} sits at the {side}, but their own cells ({string.Join(", ", own.Take(6))}) are " +
                        $"mostly on the other side of the board. Put each player's hand and play spot on their side."));
            }
        }

        // game.Score in a message is shown as written; {game.Score} shows its value
        var variableNames = (game.Variables ?? new()).Select(v => v.Name.ToLowerInvariant()).ToHashSet();
        var messageTexts = rules.SelectMany(r => r.Steps
                .Where(a => a.Id is (int)ActionEnum.ShowMessage or (int)ActionEnum.EndGame)
                .SelectMany(a => a.Parameters.Where(p => p.Id is (int)ActionParameterEnum.Value or
                    (int)ActionParameterEnum.Title))
                .Select(p => (Rule: r.Description, Text: p.Value ?? "")))
            .ToList();
        var bareRefs = messageTexts
            .Select(m => (m.Rule, Match: System.Text.RegularExpressions.Regex
                .Matches(System.Text.RegularExpressions.Regex.Replace(m.Text, @"\{[^}]*\}", ""), @"\b(?:game|me|owner|this)\.([\p{L}_][\p{L}\p{N}_]*)")
                .FirstOrDefault(x => variableNames.Contains(x.Groups[1].Value.Trim().ToLowerInvariant()))))
            .Where(m => m.Match != null)
            .ToList();
        if (bareRefs.Count > 0)
        {
            var first = bareRefs[0];
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{(bareRefs.Count == 1 ? "A message shows" : $"{bareRefs.Count} messages show")} variables as plain text, " +
                $"like \"{first.Match!.Value}\" in rule \"{first.Rule}\". Put each in braces, {{{first.Match.Value}}}, " +
                "to show its value."));
        }

        // v0.50: a { never closed: the rest of the message would show as written, its formula never read
        var unclosed = messageTexts.FirstOrDefault(m => m.Text.LastIndexOf('{') > m.Text.LastIndexOf('}'));
        if (unclosed.Text != null)
            checks.Add(new(CheckSeverityEnum.Warning,
                $"A message in rule \"{unclosed.Rule}\" has a {{ with no }} after it (\"{unclosed.Text}\"): close it, as in {{game.Score}}, " +
                "to show the value."));

        // Too much on show
        var shown = (game.Variables ?? new()).Count(v => v.Scope != VariableScopeEnum.Card &&
                                                          (v.Visibility?.Audiences.Contains(AudienceEnum.All) ?? true));
        if (shown > 8)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{shown} variables are shown to every player. Hide the internal ones (counters, flags, helper " +
                "values) and keep on show only what players need, like scores, trump or whose turn it is."));
    }

    private static IEnumerable<Rule> AllRules(IEnumerable<Rule> rules)
    {
        foreach (var rule in rules)
        {
            yield return rule;
            foreach (var inner in AllRules(rule.InnerRules))
                yield return inner;
        }
    }
}

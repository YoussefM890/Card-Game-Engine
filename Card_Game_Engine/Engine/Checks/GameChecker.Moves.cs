using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.51 (layer 3, n-take-but-drop-nowhere): read the move permissions as each seated player meets them and say
/// when a player may pick cards up but put them nowhere (the card goes back), may put cards somewhere but pick
/// none up, or, while other players move cards, may do nothing at all. Read generously: a line with Only when, or
/// one whose players or cells are worked out while playing, counts as "may" (it can be true), so these say only
/// what can never happen.
/// </summary>
public static partial class GameChecker
{
    private static void CheckTakeAndDrop(Context c, MovePermissionSettings settings, List<GameCheck> checks)
    {
        if (settings.IsEmpty) return;
        var cells = Enumerable.Range(0, c.CellCount).Where(cell => !(c.Game.Grid.GetValueOrDefault(cell)?.Unused ?? false)).ToList();
        if (cells.Count == 0 || c.Game.Players.Count == 0) return;

        // Each line's place in the game file (the copies of one "for each row" line are that one line)
        var lineOf = new int[settings.Entries.Count];
        for (int i = 0, line = -1; i < settings.Entries.Count; i++)
        {
            if (i == 0 || string.IsNullOrEmpty(settings.Entries[i].Family) || settings.Entries[i].Family != settings.Entries[i - 1].Family) line++;
            lineOf[i] = line;
        }

        int? MayBy(Player player, int cell, PermissionDirectionEnum direction) => GameChecker.MayBy(settings, player, cell, direction);

        string Line(int index) => $"Move permission {lineOf[index] + 1}" +
                                  (string.IsNullOrWhiteSpace(settings.Entries[index].Description) ? "" : $" ({settings.Entries[index].Description.Trim()})");
        string? At(int? index) => index is >= 0 ? $"/permissions/entries/{lineOf[index.Value]}" : null;
        string Where(List<int> found) => found.Count > 6 ? $"{found.Count} cells" : $"cell{(found.Count == 1 ? "" : "s")} {string.Join(", ", found)}";

        var nothing = new List<Player>();
        var anyoneMoves = false;
        foreach (var player in c.Game.Players)
        {
            var takes = cells.Select(cell => (Cell: cell, By: MayBy(player, cell, PermissionDirectionEnum.TakeFrom))).Where(x => x.By != null).ToList();
            var drops = cells.Select(cell => (Cell: cell, By: MayBy(player, cell, PermissionDirectionEnum.DropOnto))).Where(x => x.By != null).ToList();
            var name = string.IsNullOrWhiteSpace(player.Role) ? $"Player {player.Id}" : player.Role.Trim();
            if (takes.Count > 0 && drops.Count > 0) anyoneMoves = true;
            if (takes.Count > 0 && drops.Count == 0)
            {
                var by = takes.Select(t => t.By).FirstOrDefault(b => b >= 0);
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{name} can pick up cards from {Where(takes.Select(t => t.Cell).ToList())}" +
                    (by is { } line ? $" ({Line(line)})" : "") +
                    " but can't put them anywhere: the card always goes back. In Move Permissions, add a line that " +
                    "allows them Dropping onto the cells the card should go to.", At(by)));
            }
            else if (drops.Count > 0 && takes.Count == 0 && settings.Entries.Count > 0)
            {
                var by = drops.Select(d => d.By).FirstOrDefault(b => b >= 0);
                if (by is { } line) // (only a line that says so: a default alone that lets players drop is no mistake)
                    checks.Add(new(CheckSeverityEnum.Tip,
                        $"{name} may put cards on {Where(drops.Select(d => d.Cell).ToList())} ({Line(line)}) but can't " +
                        "pick any up by hand, so that line never comes into play. Fine if their cards move only by " +
                        "rules and player actions; otherwise allow them Taking from the cells their cards come from.", At(by)));
            }
            else if (takes.Count == 0) nothing.Add(player);
        }

        // Some players move cards and these never can: most likely a line left out for them
        if (anyoneMoves && nothing.Count > 0)
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                $"{string.Join(", ", nothing.Select(p => string.IsNullOrWhiteSpace(p.Role) ? $"Player {p.Id}" : p.Role.Trim()))} " +
                $"can't move any card by hand: no move permission line allows {(nothing.Count == 1 ? "them" : "these players")} " +
                "anything, while other players move cards. Add their lines (or one for every player), unless they " +
                "only watch or play with player actions.", "/permissions"));
    }

    /// <summary>The line that may let the player do it on this cell (-1: the default "allow every move"), or null: never.</summary>
    private static int? MayBy(MovePermissionSettings settings, Player player, int cell, PermissionDirectionEnum direction)
    {
        for (var i = settings.Entries.Count - 1; i >= 0; i--)
        {
            var entry = settings.Entries[i];
            if (!entry.Covers(direction)) continue;
            var workedOutWho = entry.PlayerIds.Texts.Count > 0 || entry.TeamIds.Texts.Count > 0;
            if (!entry.IsAbout(player.Id, player.TeamId) && !workedOutWho) continue;
            var workedOutCells = entry.Cells.Texts.Count > 0;
            if (Tables.RefLists.Names(entry.Cells) && !entry.Cells.Contains(cell) && !workedOutCells) continue;
            if (entry.Effect == PermissionEffectEnum.Allow) return i;
            // A deny decides only when it surely holds: always, about this player, on this cell
            var sure = string.IsNullOrWhiteSpace(entry.When) && entry.IsAbout(player.Id, player.TeamId) &&
                       (!Tables.RefLists.Names(entry.Cells) || entry.Cells.Contains(cell));
            if (sure) return null;
        }

        return settings.DenyByDefault ? null : -1;
    }
}

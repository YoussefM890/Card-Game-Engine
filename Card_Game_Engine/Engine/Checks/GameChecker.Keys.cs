using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Tables;
using ActionKey = Card_Game_Engine.Models.CreateGame.Classes.ActionKey;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.62: the keys of player actions. Every finding is at its action's "keys", where the builder's Keys box shows it too
/// ("Player action \"Play\", key Up: ..." without its first words).
/// </summary>
public static partial class GameChecker
{
    private static void CheckKeys(Context c, List<GameCheck> checks)
    {
        var (written, at) = (c.File.ManualTriggers ?? new(), -1);
        foreach (var action in c.Game.ManualTriggers)
        {
            // Copies for each row of a table stand where the action they were made from is written: the first has its id, the others new ones
            var next = written.FindIndex(at + 1, a => a.Id == action.Id);
            if (next >= 0) at = next;

            var found = new List<GameCheck>();
            CheckKeysOf(c, action, found);
            foreach (var check in found.Where(f => checks.All(other => other.Message != f.Message)).ToList())
                checks.Add(check with { At = check.At ?? $"/manualTriggers/{Math.Max(at, 0)}/keys" });
        }
    }

    private static void CheckKeysOf(Context c, ManualTrigger action, List<GameCheck> checks)
    {
        var had = new HashSet<string>();
        foreach (var key in action.Keys)
        {
            var known = KeyNames.Read(key.Key);
            var name = $"Player action \"{action.Name}\", key {known ?? $"\"{key.Key}\""}";
            if (known == null)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: a game can't have this key. It can have Space, Enter, Up, Down, Left, Right, a letter or a digit."));
            else if (KeyNames.Taken.Contains(known))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: the play screen has this key for itself ({(known == "F" ? "full screen" : "stop picking, leave full screen")}), so it does nothing here. Use another key."));
            else if (!had.Add(known))
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: it is there twice, and only the first one counts."));
            else if (FirstWithKey(c, action, key, known) is { } other)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name}: it never does this action. \"{other.Name}\" stands before it, has {known} too and can always be done when this one can. " +
                    $"Use another key, give \"{other.Name}\" an \"available when\", or put this action before it."));

            CheckTaps(c, name, action, key, checks);
        }
    }

    private static void CheckTaps(Context c, string name, ManualTrigger action, ActionKey key, List<GameCheck> checks)
    {
        if (!RefLists.Names(key.Taps)) return;
        if (action.IsButton)
        {
            checks.Add(new(CheckSeverityEnum.Tip, $"{name}: it presses the button, so its cells (\"taps\") do nothing. Leave them out."));
            return;
        }

        foreach (var text in key.Taps.Texts) CheckPositions(c, name, "taps", text, checks, worksOut: true);
        var outside = key.Taps.Where(cell => cell < 0 || cell >= c.CellCount).ToList();
        foreach (var cell in outside)
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: it taps cell {cell}, outside the board."));
        c.ReferencedCells.UnionWith(key.Taps.Except(outside));

        // Only where every cell is written as a number: what is worked out is known while playing
        if (outside.Count > 0 || key.Taps.Texts.Count > 0 || action.Picks.Count == 0 || action.Picks.Any(p => !RefLists.Names(p.From) || p.From.Texts.Count > 0)) return;
        var from = action.Picks.SelectMany(p => p.From).Distinct().ToList();
        if (!key.Taps.Any(from.Contains))
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{name}: it taps {Cells(key.Taps)}, but the action only takes from {Cells(from)}, so it does nothing."));

        static string Cells(IReadOnlyList<int> cells) => cells.Count == 1 ? $"cell {cells[0]}" : cells.Count > 8 ? $"{cells.Count} other cells" : $"cells {string.Join(", ", cells)}";
    }

    /// <summary>
    /// An action before this one that always answers its key first, for every player who has this one. Only what is sure: it can be
    /// done always, or under the very same conditions, and it is a button or takes any card of the same cells.
    /// </summary>
    private static ManualTrigger? FirstWithKey(Context c, ManualTrigger action, ActionKey key, string known)
    {
        foreach (var other in c.Game.ManualTriggers)
        {
            if (ReferenceEquals(other, action)) return null;
            if (other.Keys.FirstOrDefault(k => KeyNames.Read(k.Key) == known) is not { } theirs) continue;
            if (action.VisibleTo.Texts.Count > 0 || action.VisibleTo.Count == 0 || !action.VisibleTo.All(other.VisibleTo.Contains)) continue;
            var free = string.IsNullOrWhiteSpace(other.AvailableWhen) && string.IsNullOrWhiteSpace(other.ShownWhen);
            if (!free && (!Same(other.AvailableWhen, action.AvailableWhen) || !Same(other.ShownWhen, action.ShownWhen))) continue;
            if (other.IsButton) return other;
            if (action.IsButton || action.Picks.Count == 0 || other.Picks.Count == 0 || other.Picks[0].IsCell != action.Picks[0].IsCell) continue;
            if (!string.IsNullOrWhiteSpace(other.Picks[0].Which) || theirs.Taps.Texts.Count > 0 || other.Picks[0].From.Texts.Count > 0) continue;
            var (first, then) = (Where(other, theirs), Where(action, key));
            if (first == null || (then != null && then.All(first.Contains))) return other;
        }

        return null;

        static bool Same(string? a, string? b) => (a ?? "").Trim() == (b ?? "").Trim();

        // The cells the key can tap to start the action; null: any, or not known here
        static List<int>? Where(ManualTrigger a, ActionKey k)
        {
            var from = a.Picks[0].From;
            if (from.Texts.Count > 0 || k.Taps.Texts.Count > 0) return null;
            return k.Taps.Count == 0 ? from.Count == 0 ? null : from.ToList() : from.Count == 0 ? k.Taps.ToList() : k.Taps.Where(from.Contains).ToList();
        }
    }
}

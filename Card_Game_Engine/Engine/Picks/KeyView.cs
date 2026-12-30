using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// A key one of this viewer's actions has (v0.62): the browser listens for it. <paramref name="Now"/>: what it does as the game stands
/// (null: nothing), so the browser can answer at once as it does for a tap; the server decides again when the press arrives.
/// </summary>
public sealed record KeyView(string Key, KeyTap? Now);

/// <summary>The tap a key stands for: a button (no cell), a card or a cell, or the confirm button.</summary>
public sealed record KeyTap(int ActionId, int? Cell, int? Index, bool Twice, bool Confirms);

/// <summary>Keys written on a cell of the table. <paramref name="Off"/>: their action can't be done now.</summary>
public sealed record KeySign(int Cell, List<string> Keys, bool Off);

public static class KeyViews
{
    /// <summary>The keys this player's actions have, whether they can be used now or not.</summary>
    public static List<KeyView> Of(Room room, int player) => ActionsOf(room, player)
        .SelectMany(action => action.Keys).Select(key => KeyNames.Usable(key.Key)).OfType<string>().Distinct()
        .Select(key => new KeyView(key, KeyPress.Of(room, player, key) is { } press ? new KeyTap(press.Action.Id, press.Cell, press.Index, press.Twice, press.Confirms) : null))
        .ToList();

    /// <summary>
    /// The keys that stand on the table: each in the first cell it taps. One that names no cells stands where its pick is from, or,
    /// when that is several cells, where it would tap now (only for a pick that shows what can be picked). A button's stand on the
    /// button, and its maker can leave them out (Show the key on the table).
    /// </summary>
    public static List<KeySign> Signs(Room room, int player)
    {
        var signs = new List<KeySign>();
        foreach (var action in ActionsOf(room, player))
        {
            if (action.IsButton || action.HideKeys || !room.IsManualTriggerShown(action, player)) continue;
            var off = !room.IsManualTriggerAvailable(action, player);
            if (off && action.WhenUnavailable == Card_Game_Engine.Models.CreateGame.Classes.ButtonWhenUnavailableEnum.Hide) continue;
            foreach (var key in action.Keys)
            {
                if (KeyNames.Usable(key.Key) is not { } name || Place(room, player, action, key) is not { } cell) continue;
                var there = signs.FindIndex(sign => sign.Cell == cell);
                if (there < 0) signs.Add(new(cell, new() { name }, off));
                else signs[there] = new(cell, signs[there].Keys.Union(new[] { name }).ToList(), signs[there].Off && off);
            }
        }

        return signs;
    }

    private static IEnumerable<ManualTrigger> ActionsOf(Room room, int player) =>
        room.ManualTriggers.Where(action => action.Keys.Count > 0 && room.IsManualTriggerFor(action, player));

    private static int? Place(Room room, int player, ManualTrigger action, Card_Game_Engine.Models.CreateGame.Classes.ActionKey key)
    {
        var cells = RefLists.Names(key.Taps) ? KeyPress.Taps(room, player, action, key) : PickEngine.From(room, player, action, 0);
        var there = cells.Where(cell => cell >= 0 && cell < room.Grid.Count && !room.Grid[cell].Unused).Distinct().ToList();
        if (RefLists.Names(key.Taps) || there.Count == 1) return there.Count > 0 ? there[0] : null;
        return action.Picks[0].Glow && KeyPress.Of(room, player, key.Key) is { } press && press.Action.Id == action.Id ? press.Cell : null;
    }
}

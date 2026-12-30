using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using ActionKey = Card_Game_Engine.Models.CreateGame.Classes.ActionKey;
using ActionStartEnum = Card_Game_Engine.Models.CreateGame.Classes.ActionStartEnum;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// What a key a player pressed does now (v0.62). A key is a tap: it presses its action's button, or taps the first card (or cell)
/// that the action takes, and from there on it is that press or that tap. So a key can never do what the player's hand can't.
/// </summary>
/// <param name="Cell">What it taps: this cell's card at <paramref name="Index"/>, or the cell itself (null: nothing, it is a button).</param>
/// <param name="Confirms">Its action's picks are ready: it is the confirm button.</param>
public sealed record KeyPress(ManualTrigger Action, int? Cell = null, int? Index = null, bool Twice = false, bool Confirms = false)
{
    /// <summary>
    /// The first of the player's actions with this key that can be used now and has something to tap. Several actions may share a
    /// key: one for each phase of a game, or "the tile of this lane" and, when there is none, "beside it". Null: the key does nothing.
    /// </summary>
    public static KeyPress? Of(Room room, int player, string? written)
    {
        if (KeyNames.Usable(written) is not { } key) return null;
        var draft = PickEngine.Current(room, player);
        foreach (var action in room.ManualTriggers)
        {
            if (action.Keys.FirstOrDefault(k => KeyNames.Read(k.Key) == key) is not { } mine) continue;
            if (!room.IsManualTriggerAvailable(action, player)) continue;
            var picking = draft?.Action.Id == action.Id ? draft : null;
            if (action.IsButton && picking == null) return new(action);
            // While an action is being picked for, every tap goes to it
            if (draft != null && picking == null) continue;
            if (!action.IsButton && Tap(room, player, action, mine, picking) is { } tap) return tap;
            if (picking != null && PickEngine.IsReady(room, player, action, picking.Picks)) return new(action, Confirms: true);
        }

        return null;
    }

    /// <summary>The cells a key names, worked out for this player now, in the order written.</summary>
    public static IReadOnlyList<int> Taps(Room room, int player, ManualTrigger action, ActionKey key) =>
        Tables.RefLists.Cells(key.Taps, new ExpressionContext(room, GameSnapshot.LiveOf(room), player), $"Action \"{action.Name}\", key {key.Key} (taps)");

    /// <summary>The tap or the confirm this key stands for, done as the player's own (a button is pressed by who asked).</summary>
    public PickResult Do(Room room, int player) => Confirms
        ? PickEngine.Confirm(room, player)
        : PickEngine.Click(room, player, Cell!.Value, Index, Index is { } i ? room.Grid[Cell.Value].Cards[i].Id : null, Action.Id, Twice);

    /// <summary>
    /// The first card or cell the action takes now, among the cells the key taps: in the order the maker lists them, the top card
    /// first. A key that names no cells looks where the action's own pick does.
    /// </summary>
    private static KeyPress? Tap(Room room, int player, ManualTrigger action, ActionKey key, Draft? picking)
    {
        var named = Tables.RefLists.Names(key.Taps);
        var cells = named
            ? Taps(room, player, action, key)
            : picking == null && Tables.RefLists.Names(action.Picks[0].From) ? PickEngine.From(room, player, action, 0)
            : room.Grid.Select(cell => cell.Id).ToList();
        var twice = picking == null && action.StartsWith == ActionStartEnum.DoubleClick;
        var picks = picking?.Picks ?? PickSet.For(action);
        var from = new IReadOnlyList<int>?[action.Picks.Count];
        bool Takes(int cell, Card? card)
        {
            var slot = PickEngine.SlotFor(room, player, action, picks, cell, card, from);
            return slot >= 0 && action.Picks[slot].IsCell == (card == null) && (picking != null || slot == 0);
        }

        var there = cells.Where(cell => cell >= 0 && cell < room.Grid.Count && !room.Grid[cell].Unused).Distinct().ToList();
        foreach (var cell in there)
        {
            foreach (var (card, index) in PickEngine.Clickable(room.Grid[cell]))
                if (Takes(cell, card)) return new(action, cell, index, twice);
            if (Takes(cell, null)) return new(action, cell, null, twice);
        }

        // Nothing more to pick there: another card takes the place of the one picked, as a tap on it does
        if (picking == null || !named) return null;
        foreach (var cell in there)
            foreach (var (card, index) in PickEngine.Clickable(room.Grid[cell]))
                if (!picks.Holds(card.Id)) return new(action, cell, index);
        return null;
    }
}

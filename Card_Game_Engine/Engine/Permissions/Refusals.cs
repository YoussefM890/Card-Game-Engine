using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;

namespace Card_Game_Engine.Engine.Permissions;

/// <summary>Cards a player can't play now, by their place on the board, and why (in the maker's words).</summary>
public sealed record Refusal(string Text, List<CardRef> Cards);

/// <summary>
/// v0.56: why a card can't be played now. A card that is refused shakes; what the player reads is the reason the maker wrote
/// on the move permission or on the action's pick that keeps it ("Follow suit").
/// </summary>
public static class Refusals
{
    public static List<Refusal> For(Room room, int player)
    {
        if (!room.Started || room.Ended || room.IsPaused) return new();
        var actions = room.ManualTriggers
            .Where(a => !a.IsButton && a.Picks.Count > 0 && !string.IsNullOrWhiteSpace(a.Picks[0].Reason) && PickEngine.Usable(room, a, player)).ToList();
        var permission = room.Permissions.Entries.Any(e => !string.IsNullOrWhiteSpace(e.Reason)) ? MovePermissionEngine.Reasons(room, player) : null;
        if (actions.Count == 0 && permission == null) return new();

        var found = new List<(string Text, CardRef Card)>();
        foreach (var cell in room.Grid.Where(c => !c.Unused))
        {
            foreach (var (card, index) in PickEngine.Clickable(cell))
            {
                if (!room.CanSee(card, cell, player)) continue;
                var why = actions.Select(a => OfPicks(room, player, a, PickSet.For(a), cell.Id, card)).FirstOrDefault(text => text != null)
                          ?? permission?.Invoke(cell, card);
                if (why != null) found.Add((why, new CardRef(cell.Id, index)));
            }
        }

        return found.GroupBy(x => x.Text).Select(g => new Refusal(g.Key, g.Select(x => x.Card).ToList())).ToList();
    }

    /// <summary>
    /// The reason of the pick this card would go to: it lies in a cell the pick takes from, and the pick doesn't take it.
    /// Null: it does, or nobody wrote one.
    /// </summary>
    public static string? OfPicks(Room room, int player, ManualTrigger action, PickSet picks, int cell, Card card)
    {
        if (PickEngine.SlotFor(room, player, action, picks, cell, card) >= 0) return null;
        for (var i = 0; i < action.Picks.Count; i++)
        {
            var pick = action.Picks[i];
            var open = picks.Groups[i].Count < pick.Most;
            if (open && !pick.IsCell && !string.IsNullOrWhiteSpace(pick.Reason) &&
                (!Tables.RefLists.Names(pick.From) || PickEngine.From(room, player, action, i).Contains(cell)))
                return Text(pick.Reason, room, player, cell, card, $"Action \"{action.Name}\", pick {i + 1}", picks);
            if (picks.Groups[i].Count < pick.Least) break;
        }

        return null;
    }

    /// <summary>
    /// The words with their {formulas} worked out; a broken one is reported to the host and left as written. Null: they would
    /// say something of a card that lies face down to this player.
    /// </summary>
    public static string? Text(string text, Room room, int player, int cell, Card card, string where, PickSet? picks = null)
    {
        using var watch = new Running.SecretWatch(room, player);
        try
        {
            var words = ShowMessageAction.Fill(text, new ExpressionContext(room, GameSnapshot.LiveOf(room), player, cell: cell, taking: card, picks: picks, picking: picks != null));
            return watch.Seen && !room.CanSee(card, room.Grid[cell], player) ? null : words;
        }
        catch (Exception e) when (e is ExpressionException or ArgumentException)
        {
            room.ReportFormulaProblem($"{where} (reason)", text, e.Message);
            return text;
        }
    }
}

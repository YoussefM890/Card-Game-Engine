using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;
using ActionStartEnum = Card_Game_Engine.Models.CreateGame.Classes.ActionStartEnum;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>A player's picks in progress for one action. Only that player sees it; the game knows nothing of it.</summary>
public sealed class Draft
{
    public Draft(ManualTrigger action, PickSet picks)
    {
        Action = action;
        Picks = picks;
    }

    public ManualTrigger Action { get; }
    public PickSet Picks { get; set; }

    /// <summary>Why the last click was refused, shown once in place of the prompt.</summary>
    public string? Hint { get; set; }

    /// <summary>v0.56: the card that was refused: it shakes.</summary>
    public CardRef? Refused { get; set; }
}

public enum PickOutcomeEnum
{
    /// <summary>The draft changed (or nothing did): only the picker's board needs it.</summary>
    Changed,

    /// <summary>The action is done: run its rules with these picks.</summary>
    Done,

    /// <summary>Nothing here for the pick engine: the click isn't part of any action.</summary>
    NotMine,
}

public sealed record PickResult(PickOutcomeEnum Outcome, ManualTrigger? Action = null, PickSet? Picks = null);

/// <summary>A card on the board as the browser names it: its cell and its place there (0 = the top card).</summary>
public sealed record CardRef(int Cell, int Index);

/// <summary>
/// An action a player can start by clicking (or double clicking) one of these cards; or (v0.61) one of these cells: an empty
/// one, the room beside its cards, or a card there that starts nothing itself.
/// </summary>
public sealed record PickStart(int ActionId, string Name, int StartsWith, bool Glow, List<CardRef> Cards, List<int> Cells);

public sealed record PickedRef(int Cell, int Index, int Order, int Pick);

public sealed record QuickAction(int ActionId, string Name);

/// <summary>What one player's board needs to know about picking right now. Sent to that player only.</summary>
public sealed class PickingView
{
    /// <summary>No draft: the actions this player can start, each with the cards that start it.</summary>
    public List<PickStart> Starts { get; init; } = new();

    /// <summary>The action being picked for (null: no draft).</summary>
    public int? ActionId { get; init; }

    public string? ActionName { get; init; }

    /// <summary>The picked cards (and the picked cell, Index -1) in the order they were picked.</summary>
    public List<PickedRef> Picked { get; init; } = new();

    /// <summary>What can be picked next, only for picks that show it (glow).</summary>
    public List<CardRef> CanPick { get; init; } = new();

    /// <summary>Cells that can be picked next (a cell pick), only when it shows it.</summary>
    public List<int> CanPickCells { get; init; } = new();

    public string? Prompt { get; init; }

    /// <summary>v0.56: the card just clicked that can't be picked now: it shakes (Prompt says why).</summary>
    public CardRef? Refused { get; init; }

    /// <summary>The action is ready and waits for the player's confirm.</summary>
    public bool CanConfirm { get; init; }

    /// <summary>One card is picked and it could start these too (double-click actions, as buttons).</summary>
    public List<QuickAction> Quick { get; init; } = new();
}

/// <summary>
/// Picking for player actions (v0.38): the one judge of which cards can be picked, when an action is ready and
/// when it is done. The board, the server's check, bots and Simulate all ask here, so they always agree.
/// A draft lives on the room per player and is checked again whenever it is read, so it can never name a card
/// that has moved away.
/// </summary>
public static class PickEngine
{
    // ------------------------------------------------------------------ judging

    /// <summary>The cards of a cell a player can click: all the shown ones of a spread-out cell, else the top one.</summary>
    public static IEnumerable<(Card Card, int Index)> Clickable(GridItem cell) =>
        cell.Cards.Take(CellLayouts.ShowsSeveral(cell.Layout) ? CellLayouts.ShownCount(cell.Layout) : 1)
            .Select((card, index) => (card, index));

    private static Card? Lying(Room room, int cell, int cardId) =>
        Clickable(room.Grid[cell]).Select(c => c.Card).FirstOrDefault(c => c.Id == cardId);

    public static bool Usable(Room room, ManualTrigger action, int player) =>
        action.Picks.Count > 0 && room.IsManualTriggerAvailable(action, player);

    /// <summary>Whether pick <paramref name="i"/> takes this card (or this cell, for a cell pick) now.</summary>
    /// <param name="from">v0.58: where each pick is from, kept while a whole board is asked about at once.</param>
    public static bool Accepts(Room room, int player, ManualTrigger action, PickSet picks, int i, int cell, Card? card,
        IReadOnlyList<int>?[]? from = null)
    {
        var pick = action.Picks[i];
        var group = picks.Groups[i];
        if (group.Count >= pick.Most) return false;
        if (cell < 0 || cell >= room.Grid.Count || room.Grid[cell].Unused) return false;
        if (Tables.RefLists.Names(pick.From))
        {
            var cells = from?[i] ?? From(room, player, action, i);
            if (from != null) from[i] = cells;
            if (!cells.Contains(cell)) return false;
        }

        if (pick.IsCell) return Holds(room, player, action, i, picks, cell, null);
        if (card == null || picks.Holds(card.Id)) return false;
        return Holds(room, player, action, i, picks, cell, card);
    }

    /// <summary>
    /// The cells a pick takes from, for this player now: its numbers, and what is worked out (v0.45: "me.Hand",
    /// a Cell variable). Empty with <see cref="Tables.RefLists.Names"/> false: any cell.
    /// </summary>
    public static IReadOnlyList<int> From(Room room, int player, ManualTrigger action, int i)
    {
        var from = action.Picks[i].From;
        return from.Texts.Count == 0
            ? from
            : Tables.RefLists.Cells(from, new ExpressionContext(room, GameSnapshot.LiveOf(room), player), $"Action \"{action.Name}\", pick {i + 1} (from)");
    }

    /// <summary>Whether the pick takes cards from this cell too (v0.61): a card a timer has moved on is only the same tap for the same pick.</summary>
    public static bool TakesFrom(Room room, int player, ManualTrigger action, int i, int cell) =>
        !Tables.RefLists.Names(action.Picks[i].From) || From(room, player, action, i).Contains(cell);

    /// <summary>A pick's condition for one card or cell. A broken one is reported to the host and counts as no.</summary>
    private static bool Holds(Room room, int player, ManualTrigger action, int i, PickSet picks, int cell, Card? card)
    {
        var which = action.Picks[i].Which;
        if (string.IsNullOrWhiteSpace(which)) return true;
        try
        {
            var context = new ExpressionContext(room, GameSnapshot.LiveOf(room), player, cell: cell, taking: card,
                picks: picks, picking: true);
            return Expression.Evaluate(which, context).AsBool();
        }
        catch (ExpressionException e)
        {
            room.ReportFormulaProblem($"Action \"{action.Name}\", pick {i + 1}", which, e.Message);
            return false;
        }
    }

    /// <summary>
    /// The pick a clicked card (or cell) goes to: the earliest one that accepts it. A pick can't be passed over
    /// before it has its minimum. -1: nowhere.
    /// </summary>
    public static int SlotFor(Room room, int player, ManualTrigger action, PickSet picks, int cell, Card? card,
        IReadOnlyList<int>?[]? from = null)
    {
        for (var i = 0; i < action.Picks.Count; i++)
        {
            if (Accepts(room, player, action, picks, i, cell, card, from)) return i;
            if (picks.Groups[i].Count < action.Picks[i].Least) return -1;
        }

        return -1;
    }

    private static void Add(PickSet picks, int i, int cell, Card? card)
    {
        if (picks.Groups[i].IsCell) picks.Groups[i].Cell = cell;
        else picks.Groups[i].Cards.Add(new PickedCard(card!.Id, cell));
    }

    /// <summary>
    /// The picks made again in order, each checked with the ones before it in place: one that no longer fits (its
    /// card moved away, an earlier pick it leaned on is gone) is dropped. <paramref name="without"/> leaves a
    /// card out (un-pick); <paramref name="replace"/> puts another card in a pick's place.
    /// </summary>
    private static PickSet Rebuild(Room room, int player, ManualTrigger action, PickSet old, int? without = null,
        bool withoutCell = false, (int Pick, int Cell, Card Card)? replace = null)
    {
        var picks = PickSet.For(action);
        for (var i = 0; i < old.Groups.Count && i < picks.Groups.Count; i++)
        {
            if (picks.Groups.Take(i).Where((g, j) => g.Count < action.Picks[j].Least).Any()) break;
            var group = old.Groups[i];
            if (group.IsCell)
            {
                if (group.Cell is { } cell && !withoutCell && Accepts(room, player, action, picks, i, cell, null))
                    picks.Groups[i].Cell = cell;
                continue;
            }

            if (replace is { } r && r.Pick == i)
            {
                if (Accepts(room, player, action, picks, i, r.Cell, r.Card)) Add(picks, i, r.Cell, r.Card);
                continue;
            }

            foreach (var picked in group.Cards)
            {
                if (picked.CardId == without) continue;
                // Still where it was picked from (or a timer has moved it on), and still a card the player can click there
                var lies = Lying(room, picked.From, picked.CardId) != null ? picked.From
                    : room.TimerMoves.Follow(room, player, picked.CardId, picked.From) ?? picked.From;
                if (Lying(room, lies, picked.CardId) is { } card && Accepts(room, player, action, picks, i, lies, card))
                    Add(picks, i, lies, card);
            }
        }

        return picks;
    }

    /// <summary>
    /// Every pick has its minimum and Ready when holds (a broken Ready when: reported, not ready). With nothing picked only a
    /// button can be used: any other action starts with a card.
    /// </summary>
    public static bool IsReady(Room room, int player, ManualTrigger action, PickSet picks)
    {
        if (picks.Total == 0 && !action.IsButton) return false;
        if (picks.Groups.Where((g, i) => g.Count < action.Picks[i].Least).Any()) return false;
        if (string.IsNullOrWhiteSpace(action.ReadyWhen)) return true;
        try
        {
            var context = new ExpressionContext(room, GameSnapshot.LiveOf(room), player, picks: picks);
            return Expression.Evaluate(action.ReadyWhen, context).AsBool();
        }
        catch (ExpressionException e)
        {
            room.ReportFormulaProblem($"Action \"{action.Name}\" (ready when)", action.ReadyWhen, e.Message);
            return false;
        }
    }

    /// <summary>What can be picked next: cards by cell and place, and cells (for a cell pick).</summary>
    private static (List<(int Cell, int Index, Card Card, int Slot)> Cards, List<(int Cell, int Slot)> Cells) Next(
        Room room, int player, ManualTrigger action, PickSet picks)
    {
        var cards = new List<(int, int, Card, int)>();
        var cells = new List<(int, int)>();
        var from = new IReadOnlyList<int>?[action.Picks.Count];
        foreach (var cell in room.Grid)
        {
            if (cell.Unused) continue;
            foreach (var (card, index) in Clickable(cell))
            {
                var slot = SlotFor(room, player, action, picks, cell.Id, card, from);
                if (slot >= 0 && !action.Picks[slot].IsCell) cards.Add((cell.Id, index, card, slot));
            }

            var cellSlot = SlotFor(room, player, action, picks, cell.Id, null, from);
            if (cellSlot >= 0 && action.Picks[cellSlot].IsCell) cells.Add((cell.Id, cellSlot));
        }

        return (cards, cells);
    }

    /// <summary>
    /// The finish rule, in one place. An action is done by itself when it is ready (every pick has its minimum and
    /// Ready when holds) and either its last pick is full ("these cards, to that cell": the player reached the
    /// end) or the maker filled in Ready when (that is its sign to finish). Otherwise the player confirms once it
    /// is ready. An action that always asks is never done by itself, and nor is one nothing was picked for yet (a button
    /// that may be pressed without any card): the player may still want to pick.
    /// </summary>
    public static bool DoneByItself(Room room, int player, ManualTrigger action, PickSet picks)
    {
        if (action.AlwaysConfirm || picks.Total == 0) return false;
        var lastFull = picks.Groups[^1].Count >= action.Picks[^1].Most;
        return (lastFull || !string.IsNullOrWhiteSpace(action.ReadyWhen)) && IsReady(room, player, action, picks);
    }

    /// <summary>
    /// The actions of one kind this card can start for the player now, or (v0.61) this cell. The card comes first: an action
    /// that picks a cell gets the click only where no action takes the card.
    /// </summary>
    public static List<ManualTrigger> Starters(Room room, int player, int cell, Card? card, ActionStartEnum kind)
    {
        var can = room.ManualTriggers
            .Where(a => a.StartsWith == kind && Usable(room, a, player) &&
                        Accepts(room, player, a, PickSet.For(a), 0, cell, card))
            .ToList();
        return can.Any(a => !a.Picks[0].IsCell) ? can.Where(a => !a.Picks[0].IsCell).ToList() : can;
    }

    // ------------------------------------------------------------------ the draft

    /// <summary>The player's draft, checked again against the game as it is now (null: none, or nothing left of it).</summary>
    public static Draft? Current(Room room, int player)
    {
        if (!room.Drafts.TryGetValue(player, out var draft)) return null;
        if (!Usable(room, draft.Action, player))
        {
            room.Drafts.Remove(player);
            return null;
        }

        draft.Picks = Rebuild(room, player, draft.Action, draft.Picks);
        // A draft started by a button may be empty; one started by a card is gone with its last card
        if (draft.Picks.Total == 0 && !draft.Action.IsButton)
        {
            room.Drafts.Remove(player);
            return null;
        }

        return draft;
    }

    /// <summary>
    /// A click on a card (index = its place in the cell) or on a cell (index null). A double click first looks
    /// for an action that starts with one. <paramref name="cardId"/> is the card the player saw there, when they
    /// could see it: a board that changed in between is refused, not misread. v0.61: the tap still counts for that card when it
    /// only has another place in the cell now, or when a timer has moved it on (<see cref="TimerMoves"/>).
    /// </summary>
    public static PickResult Click(Room room, int player, int cell, int? index, int? cardId, int? actionId,
        bool doubleClick)
    {
        if (cell < 0 || cell >= room.Grid.Count || room.Grid[cell].Unused) return new(PickOutcomeEnum.NotMine);
        Card? card = null;
        int? tapped = null; // the cell it was tapped in, when it has gone on to another one
        if (index is { } place)
        {
            if (cardId is not { } known || known <= 0) card = Clickable(room.Grid[cell]).Where(c => c.Index == place).Select(c => c.Card).FirstOrDefault();
            else if ((card = Lying(room, cell, known)) == null && room.TimerMoves.Follow(room, player, known, cell) is { } now)
                (tapped, cell, card) = (cell, now, Lying(room, now, known));
            if (card == null) return new(PickOutcomeEnum.Changed);
            index = room.Grid[cell].Cards.IndexOf(card);
        }

        // For a card that has gone on it is the same tap only for a pick that takes cards from both cells
        bool Meant(ManualTrigger a, int i) => tapped is not { } before || (!a.Picks[i].IsCell && TakesFrom(room, player, a, i, before));

        var draft = Current(room, player);
        if (draft != null) (draft.Hint, draft.Refused) = (null, null);

        if (doubleClick)
        {
            var quick = Starters(room, player, cell, card, ActionStartEnum.DoubleClick)
                .FirstOrDefault(a => (actionId == null || a.Id == actionId) && Meant(a, 0));
            if (quick != null)
            {
                room.Drafts.Remove(player);
                var picks = PickSet.For(quick);
                Add(picks, 0, cell, card);
                return Settle(room, player, new Draft(quick, picks));
            }
        }

        if (draft != null)
        {
            var action = draft.Action;
            // Clicking what is picked un-picks it
            if (card != null && draft.Picks.Holds(card.Id))
            {
                draft.Picks = Rebuild(room, player, action, draft.Picks, without: card.Id);
                return AfterUnpick(room, player, draft);
            }

            var slot = SlotFor(room, player, action, draft.Picks, cell, card);
            if (slot >= 0 && Meant(action, slot))
            {
                Add(draft.Picks, slot, cell, card);
                return Settle(room, player, draft);
            }

            if (tapped == null && draft.Picks.Groups.Any(g => g.IsCell && g.Cell == cell))
            {
                draft.Picks = Rebuild(room, player, action, draft.Picks, withoutCell: true);
                return AfterUnpick(room, player, draft);
            }

            // A pick of exactly one card: another card it accepts takes its place
            if (card != null)
            {
                for (var j = 0; j < action.Picks.Count; j++)
                {
                    if (action.Picks[j].IsCell || action.Picks[j].Most != 1 || draft.Picks.Groups[j].Count != 1 || !Meant(action, j)) continue;
                    var rebuilt = Rebuild(room, player, action, draft.Picks, replace: (j, cell, card));
                    if (!rebuilt.Groups[j].Cards.Any(c => c.CardId == card.Id)) continue;
                    draft.Picks = rebuilt;
                    return Settle(room, player, draft);
                }
            }

            if (tapped != null) return new(PickOutcomeEnum.Changed);
            draft.Hint = card == null ? "That cell can't be picked now."
                : Permissions.Refusals.OfPicks(room, player, action, draft.Picks, cell, card) ?? "That card can't be picked now.";
            draft.Refused = card == null ? null : new CardRef(cell, index!.Value);
            return new(PickOutcomeEnum.Changed);
        }

        var start = Starters(room, player, cell, card, ActionStartEnum.Click)
            .FirstOrDefault(a => (actionId == null || a.Id == actionId) && Meant(a, 0));
        if (start == null) return new(PickOutcomeEnum.NotMine);
        var first = PickSet.For(start);
        Add(first, 0, cell, card);
        return Settle(room, player, new Draft(start, first));
    }

    private static PickResult AfterUnpick(Room room, int player, Draft draft)
    {
        if (draft.Picks.Total == 0 && !draft.Action.IsButton) room.Drafts.Remove(player);
        return new(PickOutcomeEnum.Changed);
    }

    /// <summary>Done by itself (<see cref="DoneByItself"/>), else the draft is kept and the player goes on or confirms.</summary>
    private static PickResult Settle(Room room, int player, Draft draft)
    {
        if (DoneByItself(room, player, draft.Action, draft.Picks))
        {
            room.Drafts.Remove(player);
            return new(PickOutcomeEnum.Done, draft.Action, draft.Picks);
        }

        room.Drafts[player] = draft;
        return new(PickOutcomeEnum.Changed);
    }

    /// <summary>The player confirms: done if the draft is ready.</summary>
    public static PickResult Confirm(Room room, int player)
    {
        var draft = Current(room, player);
        if (draft == null) return new(PickOutcomeEnum.NotMine);
        if (!IsReady(room, player, draft.Action, draft.Picks))
        {
            draft.Hint = "Not ready yet.";
            return new(PickOutcomeEnum.Changed);
        }

        room.Drafts.Remove(player);
        return new(PickOutcomeEnum.Done, draft.Action, draft.Picks);
    }

    public static void Cancel(Room room, int player) => room.Drafts.Remove(player);

    /// <summary>A button that asks for cards was pressed: its picking starts (any other draft is dropped).</summary>
    public static bool StartByButton(Room room, int player, ManualTrigger action)
    {
        if (!action.IsButton || !Usable(room, action, player)) return false;
        room.Drafts[player] = new Draft(action, PickSet.For(action));
        return true;
    }

    // ------------------------------------------------------------------ what the board is told

    /// <param name="everything">What can be picked next also for picks that don't show it (the server's own tries).</param>
    public static PickingView? View(Room room, int? playerId, bool everything = false)
    {
        if (playerId is not { } player || !room.ManualTriggers.Any(a => a.Picks.Count > 0)) return null;
        var draft = Current(room, player);
        if (draft == null)
        {
            var starts = new List<PickStart>();
            foreach (var action in room.ManualTriggers.Where(a => !a.IsButton && Usable(room, a, player)))
            {
                var fresh = PickSet.For(action);
                if (action.Picks[0].IsCell)
                {
                    var cells = room.Grid.Where(c => !c.Unused && Accepts(room, player, action, fresh, 0, c.Id, null)).Select(c => c.Id).ToList();
                    if (cells.Count > 0) starts.Add(new PickStart(action.Id, action.Name, (int)action.StartsWith, action.Picks[0].Glow, new(), cells));
                    continue;
                }

                var cards = room.Grid.Where(c => !c.Unused)
                    .SelectMany(cell => Clickable(cell)
                        .Where(c => Accepts(room, player, action, fresh, 0, cell.Id, c.Card))
                        .Select(c => new CardRef(cell.Id, c.Index)))
                    .ToList();
                if (cards.Count > 0)
                    starts.Add(new PickStart(action.Id, action.Name, (int)action.StartsWith, action.Picks[0].Glow, cards, new()));
            }

            return new PickingView { Starts = starts };
        }

        var a = draft.Action;
        var picks = draft.Picks;
        var picked = new List<PickedRef>();
        var order = 0;
        for (var i = 0; i < picks.Groups.Count; i++)
        {
            var group = picks.Groups[i];
            if (group.IsCell)
            {
                if (group.Cell is { } cell) picked.Add(new PickedRef(cell, -1, ++order, i + 1));
                continue;
            }

            foreach (var card in group.Cards)
            {
                var index = room.Grid[card.From].Cards.FindIndex(c => c.Id == card.CardId);
                picked.Add(new PickedRef(card.From, index, ++order, i + 1));
            }
        }

        var (nextCards, nextCells) = Next(room, player, a, picks);
        var ready = IsReady(room, player, a, picks);
        var open = Enumerable.Range(0, a.Picks.Count).Where(i => picks.Groups[i].Count < a.Picks[i].Most)
            .Select(i => (int?)i).FirstOrDefault() ?? a.Picks.Count - 1;
        var quick = new List<QuickAction>();
        if (picks.Total == 1 && picks.Groups.SelectMany(g => g.Cards).FirstOrDefault() is { } only)
        {
            var card = room.Grid[only.From].Cards.FirstOrDefault(c => c.Id == only.CardId);
            quick = Starters(room, player, only.From, card, ActionStartEnum.DoubleClick)
                .Select(q => new QuickAction(q.Id, q.Name)).ToList();
        }

        // The refused card shakes once
        var refused = draft.Refused;
        draft.Refused = null;
        return new PickingView
        {
            ActionId = a.Id,
            ActionName = a.Name,
            Picked = picked,
            CanPick = nextCards.Where(c => everything || a.Picks[c.Slot].Glow).Select(c => new CardRef(c.Cell, c.Index)).ToList(),
            CanPickCells = nextCells.Where(c => everything || a.Picks[c.Slot].Glow).Select(c => c.Cell).ToList(),
            Prompt = draft.Hint ?? Prompt(room, player, a, picks, open),
            Refused = refused,
            CanConfirm = ready,
            Quick = quick,
        };
    }

    private static string? Prompt(Room room, int player, ManualTrigger action, PickSet picks, int open)
    {
        var text = action.Picks[open].Prompt;
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            return ShowMessageAction.Fill(text, new ExpressionContext(room, GameSnapshot.LiveOf(room), player, picks: picks));
        }
        catch (Exception e) when (e is ExpressionException or ArgumentException)
        {
            room.ReportFormulaProblem($"Action \"{action.Name}\", pick {open + 1} (prompt)", text, e.Message);
            return null;
        }
    }

    // ------------------------------------------------------------------ bots and Simulate

    /// <summary>
    /// A whole selection a seat could make for this action, found by picking at random until it is done or ready
    /// (null: this try ran into a dead end). Never touches the room's drafts.
    /// </summary>
    public static PickSet? RandomSelection(Room room, int player, ManualTrigger action, Random random)
    {
        if (!Usable(room, action, player)) return null;
        // Nodes tried: enough to find the one pair in a hand, while an action nothing fits (most of a Rummy 51
        // turn: no meld to lay) gives up fast; 600 made each such try 300 times dearer and Rummy 51 games ran out of time
        var budget = 60;
        return Search(room, player, action, PickSet.For(action), random, 0, ref budget);
    }

    /// <summary>
    /// Random choice with backtracking: a pick after which nothing fits (the first card of a pair that has no mate)
    /// is dropped and another is tried, so a selection is found whenever one exists within the budget.
    /// </summary>
    private static PickSet? Search(Room room, int player, ManualTrigger action, PickSet picks, Random random, int depth,
        ref int budget)
    {
        // Where a person's action would be done by itself, the seat stops too: it never selects more than a person can
        if (DoneByItself(room, player, action, picks)) return picks;
        var (cards, cells) = Next(room, player, action, picks);
        var ready = IsReady(room, player, action, picks);
        var options = cards.Count + cells.Count;
        if (ready && (options == 0 || random.Next(3) == 0)) return picks;
        if (options == 0 || depth >= 60) return ready ? picks : null;

        var order = Enumerable.Range(0, options).OrderBy(_ => random.Next()).ToList();
        foreach (var choice in order)
        {
            if (budget-- <= 0) break;
            var next = picks.Copy();
            if (choice < cards.Count) Add(next, cards[choice].Slot, cards[choice].Cell, cards[choice].Card);
            else Add(next, cells[choice - cards.Count].Slot, cells[choice - cards.Count].Cell, null);
            if (Search(room, player, action, next, random, depth + 1, ref budget) is { } found) return found;
        }

        // Every way on is a dead end: a ready selection stands as it is
        return ready ? picks : null;
    }

    /// <summary>
    /// v0.58: <see cref="RandomSelection"/> for pretend games: the cards are tried one by one in a random order and the
    /// first that fits is taken, instead of asking the game about every card first. Null: none found in a few tries.
    /// </summary>
    /// <param name="tries">Cards it may put into the selection and take back before it gives up.</param>
    public static PickSet? QuickSelection(Room room, int player, ManualTrigger action, Random random, int tries)
    {
        if (!Usable(room, action, player)) return null;
        var (all, from) = InReach(room, player, action);
        var budget = tries;
        return QuickSearch(room, player, action, PickSet.For(action), random, all, from, 0, ref budget);
    }

    /// <summary>
    /// v0.61: every selection a seat could make for this action, for a bot that compares them all. Which cards, not in which
    /// order they are picked. Null: there are too many to go through (a meld among many cards).
    /// </summary>
    /// <param name="work">How often the game may be asked whether something fits before it is too many.</param>
    /// <param name="many">With so many found and more cards still to add to them, it is too many.</param>
    public static List<PickSet>? EverySelection(Room room, int player, ManualTrigger action, Random random, int work, int many, CancellationToken stop = default)
    {
        var found = new List<PickSet>();
        if (!Usable(room, action, player)) return found;
        var (all, from) = InReach(room, player, action);
        for (var i = all.Count - 1; i > 0; i--) // (which of two equal cards comes first is left to chance)
        {
            var other = random.Next(i + 1);
            (all[i], all[other]) = (all[other], all[i]);
        }

        var seen = new HashSet<string>();
        var open = new Queue<PickSet>();
        open.Enqueue(PickSet.For(action));
        while (open.TryDequeue(out var picks))
        {
            if (work-- <= 0) return null;
            if (DoneByItself(room, player, action, picks))
            {
                found.Add(picks);
                continue;
            }

            if (found.Count >= many || stop.IsCancellationRequested) return null;
            if (IsReady(room, player, action, picks)) found.Add(picks);
            foreach (var (cell, card) in all)
            {
                if (work-- <= 0) return null;
                var slot = SlotFor(room, player, action, picks, cell, card, from);
                if (slot < 0 || action.Picks[slot].IsCell != (card == null)) continue;
                var next = picks.Copy();
                Add(next, slot, cell, card);
                if (seen.Add(string.Join(";", next.Groups.Select(g => g.IsCell ? "cell " + g.Cell : string.Join(",", g.Cards.Select(c => c.CardId).Order()))))) open.Enqueue(next);
            }
        }

        return found;
    }

    /// <summary>What the picks of an action may take from: the cards a player can click there and, for a cell pick, the cells.</summary>
    private static (List<(int Cell, Card? Card)> All, IReadOnlyList<int>?[] From) InReach(Room room, int player, ManualTrigger action)
    {
        var from = new IReadOnlyList<int>?[action.Picks.Count];
        var anywhere = false;
        var cells = new HashSet<int>();
        for (var i = 0; i < action.Picks.Count; i++)
        {
            if (!Tables.RefLists.Names(action.Picks[i].From)) anywhere = true;
            else cells.UnionWith(from[i] = From(room, player, action, i));
        }

        var all = new List<(int Cell, Card? Card)>();
        foreach (var cell in room.Grid)
        {
            if (cell.Unused || (!anywhere && !cells.Contains(cell.Id))) continue;
            foreach (var (card, _) in Clickable(cell)) all.Add((cell.Id, card));
            if (action.Picks.Any(p => p.IsCell)) all.Add((cell.Id, null));
        }

        return (all, from);
    }

    private static PickSet? QuickSearch(Room room, int player, ManualTrigger action, PickSet picks, Random random,
        List<(int Cell, Card? Card)> all, IReadOnlyList<int>?[] from, int depth, ref int budget)
    {
        if (DoneByItself(room, player, action, picks)) return picks;
        var ready = IsReady(room, player, action, picks);
        if (depth >= 60 || (ready && random.Next(3) == 0)) return ready ? picks : null;

        var left = all.ToList();
        while (left.Count > 0 && budget > 0)
        {
            var i = random.Next(left.Count);
            var (cell, card) = left[i];
            left[i] = left[^1];
            left.RemoveAt(left.Count - 1);
            var slot = SlotFor(room, player, action, picks, cell, card, from);
            if (slot < 0 || action.Picks[slot].IsCell != (card == null)) continue;
            budget--;
            var next = picks.Copy();
            Add(next, slot, cell, card);
            if (QuickSearch(room, player, action, next, random, all, from, depth + 1, ref budget) is { } found) return found;
        }

        return ready ? picks : null;
    }

    /// <summary>Whether these picks are (still) a selection the player could have made, and ready.</summary>
    public static bool Valid(Room room, int player, ManualTrigger action, PickSet picks)
    {
        if (!Usable(room, action, player) || picks.Groups.Count != action.Picks.Count) return false;
        var again = Rebuild(room, player, action, picks);
        return again.Total == picks.Total && IsReady(room, player, action, again);
    }

    /// <summary>What a log line says about picks without naming cards (they may be face down).</summary>
    public static string Describe(Room room, PickSet picks)
    {
        var parts = new List<string>();
        foreach (var group in picks.Groups)
        {
            if (group.IsCell)
            {
                if (group.Cell is { } cell) parts.Add(Permissions.MovePermissionEngine.CellName(room, cell));
                continue;
            }

            parts.AddRange(group.Cards.GroupBy(c => c.From).Select(g =>
                $"{g.Count()} card{(g.Count() == 1 ? "" : "s")} from {Permissions.MovePermissionEngine.CellName(room, g.Key)}"));
        }

        return string.Join(", ", parts);
    }
}

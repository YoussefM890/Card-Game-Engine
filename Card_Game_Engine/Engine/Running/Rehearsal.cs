using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>A card on its way: the cell and the place it leaves (0 = the top), and the cell it goes to.</summary>
public sealed record CardWay(int From, int Place, int To);

/// <summary>
/// What a tap would move first (v0.56): a card (or a cell, Index null) clicked for an action, the confirm of the picks
/// made (both null and no button), or a button.
/// </summary>
public sealed record EarlyMove(int? Cell, int? Index, int? ActionId, bool DoubleClick, List<CardWay> Cards, List<DropAt> Drops);

/// <summary>A card (or a cell, Index null) the action asks for next: the first card can be dragged onto it. Shown: the board may light it up.</summary>
public sealed record DropAt(int Cell, int? Index, bool Shown);

/// <summary>
/// Tries out, on a copy of the game, what each thing a player may tap now would move first, so their screen can start
/// the card on the tap instead of a moment later (v0.56). The server still decides when the tap arrives: this only says
/// where the card will most likely go. The copy is a room of its own with the same game, so nothing of a try (log,
/// notes, undo, bots) ever reaches the real one.
/// Nothing is told that the player may not know: a try that used chance gives no answer, and neither does one that
/// looked at anything this player can't see (<see cref="SecretWatch"/>).
/// </summary>
public sealed class Rehearsal
{
    /// <summary>The longest one player's tries may take in all: what isn't tried by then simply doesn't start early.</summary>
    private const int MostMs = 80;

    /// <summary>More cards than this don't start early (a deal).</summary>
    private const int MostCards = 8;

    private readonly object _one = new();
    private readonly ChanceWatch _chance = new();
    private Room? _stage;
    private object? _game;

    /// <summary>The game as it is now, copied while the room is still (its gate is held).</summary>
    public sealed record Moment(object Game, GameState State, List<(int Player, string User, Draft? Draft)> Seats, Dictionary<(int Card, int Variable), string> CardValues);

    /// <summary>Null: nothing to try (no game on, the rules wait, nobody but bots at the table).</summary>
    public static Moment? Of(Room room, string? onlyUser = null)
    {
        if (!room.Started || room.Ended || room.IsPaused || room.SavedGame is not { } game || room.ManualTriggers.Count == 0) return null;
        var seats = room.Users.Where(u => onlyUser == null || u.Id == onlyUser)
            .Select(u => (Player: room.GetPlayerIdForUser(u.Id), u.Id))
            .Where(s => s.Player != null)
            .Select(s => (s.Player!.Value, s.Id, PickEngine.Current(room, s.Player.Value) is { } draft
                ? new Draft(draft.Action, draft.Picks.Copy()) : null))
            .ToList();
        return seats.Count == 0 ? null : new Moment(game, GameState.Capture(room), seats, room.CardValues.Known());
    }

    /// <summary>What each tap of this player would move first. <paramref name="stale"/>: the game has moved on, stop.</summary>
    public List<EarlyMove> For(Moment moment, int player, Draft? draft, Func<bool> stale, int mostMs = MostMs)
    {
        lock (_one)
        {
            var stage = Stage(moment.Game);
            // (what the cards are worth hangs on the options chosen before the game, so it is the room's own)
            stage.CardValues.Take(moment.CardValues);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var found = new List<EarlyMove>();
            Set(stage, moment, player, draft);
            foreach (var (cell, index, action, twice, shown) in Taps(stage, player).ToList())
            {
                if (clock.ElapsedMilliseconds > mostMs || stale()) break;
                var cards = Try(stage, moment, player, draft, cell, index, action, twice, shown);
                if (cards == null && draft == null && cell is { } from && Next(stage, player, from) is { Count: > 0 } drops)
                    found.Add(new EarlyMove(cell, index, action, twice, new(), drops));
                if (cards is { Count: > 0 }) found.Add(new EarlyMove(cell, index, action, twice, cards, new()));
            }

            return found;
        }
    }

    /// <summary>
    /// What the action just begun asks for next, outside the cell its first card lies in: also what the pick doesn't show
    /// (Glow off), unless that hangs on something this player can't see.
    /// </summary>
    private static List<DropAt> Next(Room stage, int player, int from)
    {
        if (PickEngine.View(stage, player) is not { ActionId: not null } shown) return new();
        using var watch = new SecretWatch(stage, player);
        Knows(watch, stage, shown.ActionId);
        var all = PickEngine.View(stage, player, everything: true)!;
        if (watch.Seen) all = shown;
        return all.CanPick.Where(c => c.Cell != from).Select(c => new DropAt(c.Cell, c.Index, shown.CanPick.Contains(c)))
            .Concat(all.CanPickCells.Where(c => c != from).Select(c => new DropAt(c, null, shown.CanPickCells.Contains(c)))).ToList();
    }

    /// <summary>The player is shown that they may do this action now, so its conditions hold.</summary>
    private static void Knows(SecretWatch watch, Room stage, int? action)
    {
        var what = stage.ManualTriggers.FirstOrDefault(t => t.Id == action);
        watch.Knows(what?.AvailableWhen);
        watch.Knows(what?.ShownWhen);
    }

    /// <summary>What this player may tap now that could be done with that one tap. Shown: the board shows them that they may.</summary>
    private static IEnumerable<(int? Cell, int? Index, int? Action, bool Twice, bool Shown)> Taps(Room stage, int player)
    {
        if (PickEngine.Current(stage, player) is { } draft)
        {
            var (picks, shown) = (PickEngine.View(stage, player, everything: true)!, PickEngine.View(stage, player)!);
            foreach (var card in picks.CanPick) yield return (card.Cell, card.Index, null, false, shown.CanPick.Contains(card));
            foreach (var cell in picks.CanPickCells) yield return (cell, null, null, false, shown.CanPickCells.Contains(cell));
            foreach (var quick in picks.Quick)
            foreach (var picked in picks.Picked) yield return (picked.Cell, picked.Index, quick.ActionId, true, true);
            if (picks.CanConfirm) yield return (null, null, null, false, true);
            yield break;
        }

        foreach (var start in PickEngine.View(stage, player)?.Starts ?? new())
        foreach (var card in start.Cards) yield return (card.Cell, card.Index, start.ActionId, start.StartsWith == (int)ActionStartEnum.DoubleClick, true);
        foreach (var button in stage.ManualTriggers.Where(t => t.IsButton && t.Picks.Count == 0 && stage.IsManualTriggerAvailable(t, player)))
            yield return (null, null, button.Id, false, true);
    }

    /// <summary>The cards of the first move this tap sets off, or null when nothing can be said.</summary>
    private List<CardWay>? Try(Room stage, Moment moment, int player, Draft? draft, int? cell, int? index, int? action, bool twice, bool shown)
    {
        Set(stage, moment, player, draft);
        var lay = stage.Grid.SelectMany(c => c.Cards.Select((card, place) => (card.Id, At: (Cell: c.Id, Place: place))))
            .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().At);
        var user = UserOf(player);
        stage.RuleService.OnlyToFirstMove = true;
        _chance.Used = false;
        // That they may do it is no secret where the board shows it: only what comes of it is watched then
        using var watch = new SecretWatch(stage, player) { Off = shown };
        if (shown) Knows(watch, stage, action ?? draft?.Action.Id);
        try
        {
            if (cell == null && action is { } button)
            {
                watch.Off = false;
                stage.RuleService.FireTriggerIfFound(button, user);
            }
            else
            {
                var done = cell is { } at ? PickEngine.Click(stage, player, at, index, null, action, twice) : PickEngine.Confirm(stage, player);
                if (done.Outcome != PickOutcomeEnum.Done) return null;
                watch.Off = false;
                stage.RuleService.FireAction(done.Action!, user, done.Picks!);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or Expressions.ExpressionException)
        {
            return null;
        }

        // Only cards that set off at once, with nothing before them (a pause, a shuffle, a card turning over)
        var motions = stage.PendingMotions;
        if (_chance.Used || watch.Seen || motions.Count == 0 || motions.Any(m => m.Kind != CardMotionKindEnum.Move || m.Swap || Special(m.Look))) return null;
        var cards = motions.SelectMany(m => m.CardIds.Select(id => (Id: id, m.To))).ToList();
        if (cards.Count > MostCards || cards.Any(c => c.To == null || !lay.ContainsKey(c.Id))) return null;
        return cards.Select(c => new CardWay(lay[c.Id].Cell, lay[c.Id].Place, c.To!.Value)).ToList();
    }

    /// <summary>A look that doesn't begin with a card flying off to where it goes.</summary>
    private static bool Special(MoveLook look) => look.Vanishes || look.Travels is MoveLooks.PicksUp or MoveLooks.ShownBig;

    /// <summary>The stage as the game is now.</summary>
    private static void Set(Room stage, Moment moment, int player, Draft? draft)
    {
        moment.State.Restore(stage);
        stage.Memory = null; // (no bot thinks here)
        // (nobody hears or reads what the last try said)
        stage.PendingMessages.Clear();
        stage.PendingSounds.Clear();
        stage.Drafts.Clear();
        if (draft != null && stage.ManualTriggers.FirstOrDefault(t => t.Id == draft.Action.Id) is { } action)
            stage.Drafts[player] = new Draft(action, draft.Picks.Copy());
    }

    /// <summary>Who sits on this player's seat on the stage: a person of no name (a bot would answer an Ask by itself).</summary>
    private static string UserOf(int player) => $"try:{player}";

    private Room Stage(object game)
    {
        if (_stage == null || !ReferenceEquals(_game, game))
        {
            _stage = new Room("rehearsal") { Log = new GameLog(50) };
            _stage.LoadGame((global::CreateGame)game);
            _stage.UserPlayerAssociations.AddRange(_stage.Players.Select(p => new RoomUserPlayer { UserId = UserOf(p.Id), PlayerId = p.Id }));
            _stage.AllowUndo = false;
            _stage.Random = _chance;
            _game = game;
        }

        return _stage;
    }

    /// <summary>Tells whether chance was asked.</summary>
    private sealed class ChanceWatch : Random
    {
        public bool Used { get; set; }

        public override int Next() => Note(base.Next());
        public override int Next(int maxValue) => Note(base.Next(maxValue));
        public override int Next(int minValue, int maxValue) => Note(base.Next(minValue, maxValue));
        public override double NextDouble() => Note(base.NextDouble());

        private T Note<T>(T value)
        {
            Used = true;
            return value;
        }
    }
}

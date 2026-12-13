using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;

namespace Card_Game_Engine.Engine.Permissions;

public enum PermissionEffectEnum
{
    Allow = 0,
    Deny = 1,
}

/// <summary>Which half of a hand move an entry covers: picking the card up, putting it down, or both.</summary>
public enum PermissionDirectionEnum
{
    TakeFrom = 0,
    DropOnto = 1,
    Both = 2,
}

/// <summary>
/// One line of a game's move permissions, e.g. "Deny Player 2 taking from cells 3, 4 when [Round] &lt; 2".
/// Only moves players make by hand are checked; rule actions are never restricted.
/// </summary>
public class MovePermission
{
    /// <summary>
    /// A number of its own among the game's permission lines, for a variant to say which one it changes (v0.43). The engine
    /// never reads it; a game without variants needs none.
    /// </summary>
    public int? Id { get; set; }

    public PermissionEffectEnum Effect { get; set; } = PermissionEffectEnum.Deny;

    /// <summary>The players this entry is about. Empty (with no teams) = every player.</summary>
    public List<int> PlayerIds { get; set; } = new();

    /// <summary>Teams whose members this entry is about (teams module).</summary>
    public List<int> TeamIds { get; set; } = new();

    /// <summary>The cells it covers. Empty = every cell.</summary>
    public List<int> Cells { get; set; } = new();

    public PermissionDirectionEnum Direction { get; set; } = PermissionDirectionEnum.Both;

    /// <summary>Optional formula: the entry counts only while it is true ("me" = the player moving).</summary>
    public string? When { get; set; }

    /// <summary>
    /// Allow entries that cover dropping: the visibility choices the player gets when putting a card down
    /// here (VisibilityOptionEnum values). Empty = any choice.
    /// </summary>
    public List<int> Visibilities { get; set; } = new();

    public string? Description { get; set; }

    public bool Covers(PermissionDirectionEnum direction) =>
        Direction == PermissionDirectionEnum.Both || Direction == direction;

    public bool IsAbout(int player, int? team) =>
        (PlayerIds.Count == 0 && TeamIds.Count == 0) || PlayerIds.Contains(player) ||
        (team is { } t && TeamIds.Contains(t));
}

/// <summary>A game's move permissions: a default, then entries where the lowest matching one wins.</summary>
public class MovePermissionSettings
{
    /// <summary>False = every move is allowed unless an entry denies it; true = the other way round.</summary>
    public bool DenyByDefault { get; set; }

    public List<MovePermission> Entries { get; set; } = new();

    public bool IsEmpty => !DenyByDefault && Entries.Count == 0;
}

/// <summary>A cell a card may be put on, and the visibility choices there (null = any).</summary>
public record MoveTarget(int To, List<int>? Visibilities);

/// <summary>A cell a player may take the top card from, and where it may go.</summary>
public record MoveSource(int From, List<MoveTarget> Targets)
{
    /// <summary>
    /// For a cell where any card may be taken: the cards (ids) this player may take now; the board lets them pick
    /// one of these. Null for a cell where only the top card can be taken.
    /// </summary>
    public List<int>? CardIds { get; init; }
}

/// <summary>
/// Works out which hand moves a player may make. The same answer feeds the move map sent to players
/// (destinations greyed out), the server's check of each move, hints and bots, so they always agree.
/// A hand move always takes the top card of one cell and puts it on another cell.
/// </summary>
public static class MovePermissionEngine
{
    /// <summary>Every visibility choice a player has when no entry limits them.</summary>
    public static readonly List<int> AllVisibilities = Enum.GetValues<VisibilityOptionEnum>().Select(v => (int)v).ToList();

    public static bool IsOn(Room room) => room.Modules.Contains(Modules.Permissions);

    /// <summary>
    /// The moves a player may make right now: every cell they may take a card from (and that has one),
    /// with the cells they may put it on. A spectator (null) may move only when the game has no permissions.
    /// </summary>
    public static List<MoveSource> LegalMoves(Room room, int? playerId)
    {
        var evaluator = Evaluator.For(room, playerId);
        var result = new List<MoveSource>();
        if (evaluator == null || !room.Started || room.Ended || room.IsPaused) return result;

        var usable = room.Grid.Where(c => !c.Unused).ToList();
        var drops = usable
            .Select(c => (Cell: c.Id, Decision: evaluator.Decide(c.Id, PermissionDirectionEnum.DropOnto)))
            .Where(d => d.Decision.Allowed)
            .ToList();

        foreach (var cell in usable)
        {
            if (cell.Cards.Count == 0) continue;
            List<int>? cardIds = null;
            if (cell.Take == CellTakeEnum.Any)
            {
                // Each card is decided on its own: "here" in a take-from condition is the card taken.
                cardIds = cell.Cards.Where(card => evaluator.Decide(cell.Id, PermissionDirectionEnum.TakeFrom, card).Allowed)
                    .Select(card => card.Id).ToList();
                if (cardIds.Count == 0) continue;
            }
            else if (!evaluator.Decide(cell.Id, PermissionDirectionEnum.TakeFrom, cell.Cards[0]).Allowed)
            {
                continue;
            }

            var targets = drops.Where(d => d.Cell != cell.Id)
                .Select(d => new MoveTarget(d.Cell, d.Decision.Visibilities))
                .ToList();
            if (targets.Count > 0) result.Add(new MoveSource(cell.Id, targets) { CardIds = cardIds });
        }

        return result;
    }

    /// <summary>
    /// Null when the move is allowed, else a short reason to show the player. <paramref name="cardId"/> names the
    /// card taken; it may be any card of a cell where any card may be taken, else only the top card (null = top).
    /// </summary>
    public static string? CheckMove(Room room, int? playerId, int from, int to, int visibility, int? cardId = null)
    {
        var grid = room.Grid;
        if (from < 0 || from >= grid.Count || to < 0 || to >= grid.Count || from == to)
            return "That move isn't possible.";
        if (!room.Started) return "The game hasn't started yet.";
        if (room.Ended) return "The game is over.";
        var evaluator = Evaluator.For(room, playerId);
        if (evaluator == null) return "Only players can move cards in this game.";
        if (grid[from].Unused || grid[to].Unused) return "That cell isn't used in this game.";
        if (grid[from].Cards.Count == 0) return "There is no card there.";

        var card = cardId == null ? grid[from].Cards[0] : grid[from].Cards.FirstOrDefault(c => c.Id == cardId);
        if (card == null) return $"That card isn't on {CellName(room, from)} any more.";
        if (card != grid[from].Cards[0] && grid[from].Take != CellTakeEnum.Any)
            return $"Only the top card can be taken from {CellName(room, from)}.";

        if (!evaluator.Decide(from, PermissionDirectionEnum.TakeFrom, card).Allowed)
            return grid[from].Take == CellTakeEnum.Any
                ? $"You can't take that card from {CellName(room, from)} right now."
                : $"You can't take cards from {CellName(room, from)} right now.";

        var drop = evaluator.Decide(to, PermissionDirectionEnum.DropOnto);
        if (!drop.Allowed) return $"You can't put cards on {CellName(room, to)} right now.";
        if (drop.Visibilities != null && !drop.Visibilities.Contains(visibility))
            return $"That visibility choice isn't allowed on {CellName(room, to)}.";
        return null;
    }

    public static string CellName(Room room, int cell) =>
        room.Grid.ElementAtOrDefault(cell)?.Label is { Length: > 0 } label ? $"{label} (cell {cell})" : $"cell {cell}";

    private record Decision(bool Allowed, List<int>? Visibilities);

    /// <summary>
    /// One player's view of the entries. A condition is worked out once, except one that mentions "here" (the
    /// cell being decided, e.g. [Suit:here] = [LeadSuit]) or asks adds() (about the card being taken): that one
    /// is worked out for each cell and card it covers.
    /// </summary>
    private class Evaluator
    {
        private readonly bool _denyByDefault;
        private readonly List<MovePermission> _active;
        private readonly Room? _room;
        private readonly int _player;

        private Evaluator(bool denyByDefault, List<MovePermission> active, Room? room = null, int player = 0)
        {
            _denyByDefault = denyByDefault;
            _active = active;
            _room = room;
            _player = player;
        }

        /// <summary>Null when this viewer may not move at all (a spectator in a game with permissions).</summary>
        public static Evaluator? For(Room room, int? playerId)
        {
            if (!IsOn(room)) return new Evaluator(false, new());
            if (playerId is not { } player) return null;

            var team = room.GetTeamOf(player);
            var settings = room.Permissions;
            var active = settings.Entries
                .Where(e => e.IsAbout(player, team) && (Expression.DecidedPerCard(e.When) || ConditionHolds(room, e, player)))
                .ToList();
            return new Evaluator(settings.DenyByDefault, active, room, player);
        }

        /// <param name="taking">The card being taken (take-from decisions): what "here" card references read.</param>
        public Decision Decide(int cell, PermissionDirectionEnum direction, Card? taking = null)
        {
            // The lowest matching entry wins, so look from the bottom up.
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var entry = _active[i];
                if (!entry.Covers(direction) || (entry.Cells.Count > 0 && !entry.Cells.Contains(cell))) continue;
                if (_room != null && Expression.DecidedPerCard(entry.When) && !ConditionHolds(_room, entry, _player, cell, taking)) continue;
                if (entry.Effect == PermissionEffectEnum.Deny) return new Decision(false, null);
                var visibilities = direction == PermissionDirectionEnum.DropOnto && entry.Visibilities.Count > 0
                    ? entry.Visibilities
                    : null;
                return new Decision(true, visibilities);
            }

            return new Decision(!_denyByDefault, null);
        }

        /// <summary>A broken condition is reported to the host and the entry is left out.</summary>
        private static bool ConditionHolds(Room room, MovePermission entry, int player, int? cell = null,
            Card? taking = null)
        {
            if (string.IsNullOrWhiteSpace(entry.When)) return true;
            try
            {
                var context = new ExpressionContext(room, GameSnapshot.LiveOf(room), player, cell: cell, taking: taking);
                return Expression.Evaluate(entry.When, context).AsBool();
            }
            catch (ExpressionException e)
            {
                room.ReportFormulaProblem(
                    string.IsNullOrWhiteSpace(entry.Description) ? "A move permission" : $"Move permission \"{entry.Description}\"",
                    entry.When, e.Message);
                return false;
            }
        }
    }
}

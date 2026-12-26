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
/// One line of a game's move permissions, e.g. "Deny Player 2 taking from cells 3, 4 when game.Round &lt; 2".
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
    public Tables.RefList PlayerIds { get; set; } = new();

    /// <summary>Teams whose members this entry is about (teams module).</summary>
    public Tables.RefList TeamIds { get; set; } = new();

    /// <summary>The cells it covers. Empty = every cell.</summary>
    public Tables.RefList Cells { get; set; } = new();

    /// <summary>
    /// "For each row" (v0.45): the name of a table. When the game is loaded this part is written once for every
    /// row, with the row's values where it names a column (row.Hand). See Engine/Tables/TableOpening.
    /// </summary>
    public string? Each { get; set; }

    /// <summary>Set on the copies of one "for each row" line, so the checker counts them as the one line written.</summary>
    public string? Family { get; set; }

    public PermissionDirectionEnum Direction { get; set; } = PermissionDirectionEnum.Both;

    /// <summary>Optional formula: the entry counts only while it is true ("me" = the player moving).</summary>
    public string? When { get; set; }

    /// <summary>
    /// Allow entries that cover dropping: the visibility choices the player gets when putting a card down
    /// here (VisibilityOptionEnum values). Empty = any choice.
    /// </summary>
    public List<int> Visibilities { get; set; } = new();

    /// <summary>
    /// v0.56: what a player reads when they tap a card this line keeps them from taking ("Follow suit"): one a Deny line
    /// refuses, or one an Allow line covers while its condition is false. The card shakes either way. {formulas} in braces
    /// are worked out, "this" is that card.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }

    public string? Description { get; set; }

    public bool Covers(PermissionDirectionEnum direction) =>
        Direction == PermissionDirectionEnum.Both || Direction == direction;

    /// <summary>The line names no player and no team: it is about everyone.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ForEveryone => !Tables.RefLists.Names(PlayerIds) && !Tables.RefLists.Names(TeamIds);

    /// <summary>By the numbers written; who a worked-out part names is decided while playing (MovePermissionEngine).</summary>
    public bool IsAbout(int player, int? team) =>
        ForEveryone || PlayerIds.Contains(player) ||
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

    /// <summary>
    /// As sent to a player: the takeable cards of that cell they can't see, by their place in the cell (0 = the
    /// top card), since a card they can't see is sent without its id. Their board lets them pick one of these,
    /// and the move names the place. Null where only the top card can be taken.
    /// </summary>
    public List<int>? Positions { get; init; }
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
    /// v0.58: one of the <see cref="LegalMoves"/> at random: any cell a card may be taken from, then where it may go,
    /// how it is put there and which card, each at even odds. Null: there is none. For pretend games, which need one move
    /// and not the list of all.
    /// </summary>
    public static (int From, int To, List<int>? Visibilities, int? CardId)? RandomMove(Room room, int playerId, Random random)
    {
        var evaluator = Evaluator.For(room, playerId);
        if (evaluator == null || !room.Started || room.Ended || room.IsPaused) return null;
        List<int>? sources = null;
        foreach (var cell in room.Grid)
        {
            if (cell.Unused || cell.Cards.Count == 0) continue;
            if (cell.Take == CellTakeEnum.Any)
            {
                foreach (var card in cell.Cards)
                    if (evaluator.Decide(cell.Id, PermissionDirectionEnum.TakeFrom, card).Allowed)
                    {
                        (sources ??= new()).Add(cell.Id);
                        break;
                    }
            }
            else if (evaluator.Decide(cell.Id, PermissionDirectionEnum.TakeFrom, cell.Cards[0]).Allowed)
            {
                (sources ??= new()).Add(cell.Id);
            }
        }

        if (sources == null) return null;
        var drops = new List<(int Cell, List<int>? Visibilities)>();
        foreach (var cell in room.Grid)
            if (!cell.Unused && evaluator.Decide(cell.Id, PermissionDirectionEnum.DropOnto) is { Allowed: true } drop)
                drops.Add((cell.Id, drop.Visibilities));
        // A cell whose only place to go is itself is no source
        if (drops.Count == 0) return null;
        if (drops.Count == 1) sources.Remove(drops[0].Cell);
        if (sources.Count == 0) return null;

        var from = sources[random.Next(sources.Count)];
        var others = drops.Where(d => d.Cell != from).ToList();
        var (to, visibilities) = others[random.Next(others.Count)];
        int? cardId = null;
        if (room.Grid[from].Take == CellTakeEnum.Any)
        {
            var cards = room.Grid[from].Cards.Where(card => evaluator.Decide(from, PermissionDirectionEnum.TakeFrom, card).Allowed).ToList();
            cardId = cards[random.Next(cards.Count)].Id;
        }

        return (from, to, visibilities, cardId);
    }

    /// <summary>
    /// The legal moves as one player is told them: in a cell where any card may be taken, a card they can't see
    /// is named by its place in the cell and not by its id (which would let them follow a card they saw earlier).
    /// </summary>
    public static List<MoveSource> LegalMovesFor(Room room, int? playerId) =>
        LegalMoves(room, playerId).Select(source =>
        {
            if (source.CardIds == null) return source;
            var cell = room.Grid[source.From];
            var allowed = source.CardIds.ToHashSet();
            var seen = new List<int>();
            var unseen = new List<int>();
            for (var i = 0; i < cell.Cards.Count; i++)
            {
                if (!allowed.Contains(cell.Cards[i].Id)) continue;
                if (room.CanSee(cell.Cards[i], cell, playerId)) seen.Add(cell.Cards[i].Id);
                else unseen.Add(i);
            }

            return new MoveSource(source.From, source.Targets) { CardIds = seen, Positions = unseen };
        }).ToList();

    /// <summary>
    /// The card at a place in a cell where any card may be taken (a move that names a card the player can't
    /// see); null when there is no such card.
    /// </summary>
    public static int? CardAt(Room room, int from, int position)
    {
        if (from < 0 || from >= room.Grid.Count) return null;
        var cell = room.Grid[from];
        return cell.Take == CellTakeEnum.Any && position >= 0 && position < cell.Cards.Count ? cell.Cards[position].Id : null;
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

        var take = evaluator.Decide(from, PermissionDirectionEnum.TakeFrom, card);
        if (!take.Allowed && take.Line?.Reason is { Length: > 0 } reason && playerId is { } mover &&
            Refusals.Text(reason, room, mover, from, card, "A move permission") is { } why)
            return why;
        if (!take.Allowed)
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

    /// <summary>
    /// v0.56: asks why a player may not take a card: the reason written on the line that keeps it, or null (it may be
    /// taken, or nobody wrote one).
    /// </summary>
    public static Func<GridItem, Card, string?> Reasons(Room room, int player)
    {
        if (!IsOn(room) || room.Permissions.Entries.All(e => string.IsNullOrWhiteSpace(e.Reason)) ||
            Evaluator.For(room, player) is not { } evaluator) return (_, _) => null;
        return (cell, card) => evaluator.Decide(cell.Id, PermissionDirectionEnum.TakeFrom, card) is { Allowed: false, Line.Reason: { } reason }
            ? Refusals.Text(reason, room, player, cell.Id, card, "A move permission")
            : null;
    }

    /// <summary>Line: the line that decided, or, when none did, the Allow line whose condition was false.</summary>
    private record Decision(bool Allowed, List<int>? Visibilities, MovePermission? Line = null);

    /// <summary>
    /// One player's view of the entries. A condition is worked out once, except one that mentions "here" (the
    /// cell being decided, e.g. this.Suit = game.Lead_Suit) or asks adds() (about the card being taken): that one
    /// is worked out for each cell and card it covers.
    /// </summary>
    private class Evaluator
    {
        private readonly bool _denyByDefault;
        private readonly List<MovePermission> _active;

        /// <summary>v0.56: Allow lines about this player whose condition is false now, with a reason to give.</summary>
        private List<MovePermission> _waiting = new();
        private readonly Room? _room;
        private readonly int _player;

        /// <summary>The cells of the lines whose cells are worked out, as they are for this player now.</summary>
        private readonly Dictionary<MovePermission, IReadOnlyList<int>> _cells = new(ReferenceEqualityComparer.Instance);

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
            // A line's players, teams and cells may be worked out (v0.45: "me.Hand", "game.Dealer"): once for
            // this player, as the game stands now
            ExpressionContext? formulas = null;
            ExpressionContext Formulas() => formulas ??= new ExpressionContext(room, GameSnapshot.LiveOf(room), player);
            string Where(MovePermission e) =>
                string.IsNullOrWhiteSpace(e.Description) ? "A move permission" : $"Move permission \"{e.Description}\"";

            bool About(MovePermission e)
            {
                if (e.PlayerIds.Texts.Count == 0 && e.TeamIds.Texts.Count == 0) return e.IsAbout(player, team);
                return Tables.RefLists.Players(e.PlayerIds, Formulas(), Where(e)).Contains(player) ||
                       (team != null && Tables.RefLists.Teams(e.TeamIds, Formulas(), Where(e)).Contains(team.Value));
            }

            var about = settings.Entries.Where(About).ToList();
            var active = about.Where(e => Expression.DecidedPerCard(e.When) || ConditionHolds(room, e, player)).ToList();
            var evaluator = new Evaluator(settings.DenyByDefault, active, room, player)
            {
                _waiting = about.Where(e => e.Effect == PermissionEffectEnum.Allow && !string.IsNullOrWhiteSpace(e.Reason) && !active.Contains(e)).ToList(),
            };
            foreach (var entry in active.Concat(evaluator._waiting).Where(e => e.Cells.Texts.Count > 0))
                evaluator._cells[entry] = Tables.RefLists.Cells(entry.Cells, Formulas(), Where(entry));
            return evaluator;
        }

        /// <param name="taking">The card being taken (take-from decisions): what "here" card references read.</param>
        public Decision Decide(int cell, PermissionDirectionEnum direction, Card? taking = null)
        {
            // v0.51: dropping, "this" is the card already on top there (the Guide says so; the card moving is judged
            // on the Taking from line, since where it may go is worked out once for every card the player holds)
            if (direction == PermissionDirectionEnum.DropOnto && taking == null && _room != null && cell >= 0 && cell < _room.Grid.Count)
                taking = _room.Grid[cell].Cards.FirstOrDefault();
            MovePermission? failed = null;
            // The lowest matching entry wins, so look from the bottom up.
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var entry = _active[i];
                // (a line whose cells are worked out covers those cells only, even when they come to none)
                var cells = _cells.GetValueOrDefault(entry) ?? entry.Cells;
                if (!entry.Covers(direction) || (Tables.RefLists.Names(entry.Cells) && !cells.Contains(cell))) continue;
                if (_room != null && Expression.DecidedPerCard(entry.When) && !ConditionHolds(_room, entry, _player, cell, taking))
                {
                    if (entry.Effect == PermissionEffectEnum.Allow && !string.IsNullOrWhiteSpace(entry.Reason)) failed ??= entry;
                    continue;
                }

                if (entry.Effect == PermissionEffectEnum.Deny) return new Decision(false, null, entry);
                var visibilities = direction == PermissionDirectionEnum.DropOnto && entry.Visibilities.Count > 0
                    ? entry.Visibilities
                    : null;
                return new Decision(true, visibilities);
            }

            if (_denyByDefault && failed == null)
                failed = _waiting.LastOrDefault(e => e.Covers(direction) &&
                    (!Tables.RefLists.Names(e.Cells) || (_cells.GetValueOrDefault(e) ?? e.Cells).Contains(cell)));
            return new Decision(!_denyByDefault, null, failed);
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

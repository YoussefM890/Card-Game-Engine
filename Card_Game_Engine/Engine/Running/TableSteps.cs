using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// v0.55: what the table looked like after every step since the last broadcast, so the board can play an update on a
/// table that is true at each step instead of on its end. After each action the cells that differ are copied, whatever
/// changed them: an action never has to say what it touched, so a new kind of action is shown right by itself.
/// Display only: rules never read it. Nothing is kept while nobody watches (Simulate, tests), because their speed
/// counts.
/// </summary>
public sealed class TableSteps
{
    /// <summary>
    /// More steps than this in one update is no longer something to watch (rules that ran away): the board jumps to
    /// the end instead of being sent all of it.
    /// </summary>
    public const int Most = 300;

    private readonly Room _room;

    /// <summary>Every cell as the people in the room have it (copies), or null: not known, start from the table now.</summary>
    private List<GridItem>? _shown;

    /// <summary>v0.59: the values (scores, whose turn it is, ...) as they were then; a copy, set beside <see cref="_shown"/>.</summary>
    private VariableStore? _values;

    private readonly List<TableStep> _pending = new();

    public TableSteps(Room room) => _room = room;

    /// <summary>The steps since the last broadcast, in order: only those that changed a cell or a value outside the cards.</summary>
    public IReadOnlyList<TableStep> Pending => _pending;

    /// <summary>v0.61: how the step that runs now shows the cards it puts in order (Sort Cards with a look of its own).</summary>
    public Looks.MoveLook? Sorting { get; set; }

    /// <summary>There were too many steps to watch (see <see cref="Most"/>).</summary>
    public bool TooMany { get; private set; }

    private bool Watched => _room.Observer == null && _room.Users.Count > 0;

    /// <summary>An action is about to run: with nothing pending, what people see is the table as it is now.</summary>
    public void Before()
    {
        if (!Watched) Forget();
        else if (!_pending.Any(s => s.Cells.Count > 0) && !TooMany) Compare();
    }

    /// <summary>An action has run: keeps every cell it changed, as this step left it.</summary>
    public void After(int step)
    {
        var sorting = Sorting;
        Sorting = null;
        if (!Watched || TooMany) return;
        var changes = Compare();
        var values = CompareValues();
        if (changes.Count == 0 && values.Count == 0) return;
        // v0.56: steps that play at the same time have one number: one step, from before the first to after the last
        if (_pending.Count > 0 && _pending[^1].Step == step)
        {
            _pending[^1] = _pending[^1].With(new TableStep(step, changes, values, _values!, sorting));
            return;
        }

        if (changes.Count > 0 && _pending.Count(s => s.Cells.Count > 0) == Most)
        {
            _pending.Clear();
            TooMany = true;
            return;
        }

        _pending.Add(new TableStep(step, changes, values, _values!, sorting));
    }

    /// <summary>The steps were sent: the next one starts from here.</summary>
    public void Sent()
    {
        _pending.Clear();
        TooMany = false;
    }

    /// <summary>The table was replaced (another game, an undo): nothing of it is a step.</summary>
    public void Forget()
    {
        _pending.Clear();
        TooMany = false;
        _shown = null;
        _values = null;
    }

    /// <summary>
    /// Replaces the table as one step (the cards collected for a new game): what people saw before it stays what the
    /// step starts from, though <paramref name="replace"/> forgets it.
    /// </summary>
    public void Across(System.Action replace, Func<int> step)
    {
        Before();
        var (shown, values) = (_shown, _values);
        replace();
        if (!Watched) return;
        (_shown, _values) = (shown, values);
        After(step());
    }

    /// <summary>Brings <see cref="_shown"/> up to the table as it is and says which cells had changed.</summary>
    private List<CellChange> Compare()
    {
        var changes = new List<CellChange>();
        var grid = _room.Grid;
        _room.CardShows?.Refresh();
        if (_shown == null || _shown.Count != grid.Count)
        {
            _shown = grid.Select(cell => cell.DeepCopy()).ToList();
            _values = _room.VariableValues.Frozen();
            return changes;
        }

        for (var i = 0; i < grid.Count; i++)
        {
            if (Same(_shown[i], grid[i])) continue;
            var now = grid[i].DeepCopy();
            changes.Add(new CellChange(_shown[i], now));
            _shown[i] = now;
        }

        return changes;
    }

    /// <summary>The values outside the cards that changed since the last look (none before there was one).</summary>
    private HashSet<(int Variable, int Owner)> CompareValues()
    {
        var (before, now) = (_values, _room.VariableValues.Frozen());
        _values = now;
        // (the same copy as long as nothing was set)
        if (before == null || ReferenceEquals(before, now)) return new();
        return _room.Variables.Where(def => def.Scope != VariableScopeEnum.Card)
            .SelectMany(def => VariableStore.OwnersOf(def, _room.Players, _room.Teams).Select(owner => (def.Id, owner)))
            .Where(at => before.Peek(at.Id, at.owner) != now.Peek(at.Id, at.owner)).ToHashSet();
    }

    /// <summary>The same cards in the same order, seen by the same people and telling the same values.</summary>
    private static bool Same(GridItem a, GridItem b)
    {
        if (a.Cards.Count != b.Cards.Count || !CardSpots.Same(a.Spots, b.Spots)) return false;
        for (var i = 0; i < a.Cards.Count; i++)
        {
            Card x = a.Cards[i], y = b.Cards[i];
            if (x.Id != y.Id || x.Visibility != y.Visibility || x.FaceValue != y.FaceValue || x.Suit != y.Suit ||
                x.Face != y.Face || x.Behind != y.Behind || x.ShowName != y.ShowName || x.Name != y.Name || x.Info != y.Info || !SameShows(x.Shows, y.Shows) ||
                !x.VisibleTo.SequenceEqual(y.VisibleTo) || !x.VisibleToTeams.SequenceEqual(y.VisibleToTeams))
                return false;
        }

        return true;
    }

    /// <summary>The same values drawn on a card.</summary>
    public static bool SameShows(List<CardShows.ShownValue>? a, List<CardShows.ShownValue>? b) =>
        ReferenceEquals(a, b) || (a ?? new()).SequenceEqual(b ?? new());
}

/// <summary>
/// One step (one action a rule or a player ran), the cells it changed and the values outside the cards it changed (v0.59),
/// with all of them as the step left them (never changed again). Sorting: how the cards it puts in order are shown (v0.61; null: the game's way).
/// </summary>
public sealed record TableStep(int Step, List<CellChange> Cells, HashSet<(int Variable, int Owner)> Values, VariableStore Now, Looks.MoveLook? Sorting = null)
{
    /// <summary>This step and the next one as one: from before the first to after the last.</summary>
    public TableStep With(TableStep next)
    {
        var joined = Cells.ToList();
        foreach (var change in next.Cells)
        {
            var known = joined.FindIndex(c => c.After.Id == change.After.Id);
            if (known < 0) joined.Add(change);
            else joined[known] = joined[known] with { After = change.After };
        }

        return this with { Cells = joined, Values = Values.Union(next.Values).ToHashSet(), Now = next.Now, Sorting = next.Sorting ?? Sorting };
    }
}

/// <summary>A cell before and after a step (copies, never the live cell).</summary>
public sealed record CellChange(GridItem Before, GridItem After);

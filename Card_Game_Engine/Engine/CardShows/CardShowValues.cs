using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.CardShows;

/// <summary>
/// One value on one card right now, sent with the card to whoever sees its face. Number is null for a word (a choice
/// without a number); Text is the word of a choice or a yes/no ("Yes"). Normal and Full are what it is measured against,
/// Empty what an empty bar stands for (null: 0).
/// </summary>
public sealed record ShownValue(int Id, double? Number, string? Text, double? Normal, double? Full, double? Empty = null);

/// <summary>
/// Works out what the cards show (<see cref="CardShow"/>). A shown formula may read the whole table (the Drummers beside
/// this card), so it is worked out again after every action; only for the cards the board draws, because that is all
/// anyone can see.
/// </summary>
public sealed class CardShowValues
{
    private readonly Room _room;

    /// <summary>What each value was when the game was loaded: Normal, unless the maker says something else.</summary>
    private readonly Dictionary<(int Card, int Show), double> _started = new();

    /// <summary>As the game lists them, and v0.61: which of them each card has (by its name), kept only when some value picks its cards.</summary>
    private readonly List<CardShow> _listed;
    private readonly Dictionary<string, List<RoomCardShow>>? _onCards;

    /// <summary>Every value at least one card shows.</summary>
    public IReadOnlyList<RoomCardShow> Shows { get; }

    public CardShowValues(Room room, List<CardShow>? shows)
    {
        _room = room;
        _listed = shows ?? new();
        Shows = RoomCardShow.Of(shows, room.Grid.SelectMany(cell => cell.Cards).Select(card => card.Name), room.Columns, room.Variables, room.FormulaNames, room.Functions.All,
            AnimationCatalog.Of(room.Appearance, AnimationCatalog.Value));
        if (_listed.Exists(show => show?.Cards != null)) _onCards = new(StringComparer.OrdinalIgnoreCase);
        if (Shows.Count == 0) return;
        foreach (var card in room.Grid.SelectMany(cell => cell.Cards)) Of(card);
    }

    /// <summary>The values drawn on this card (a card keeps its name while it is played).</summary>
    public IReadOnlyList<RoomCardShow> On(Card card)
    {
        if (_onCards == null) return Shows;
        if (_onCards.TryGetValue(card.Name, out var known)) return known;
        var kept = CardShow.KeptOn(card.Name, _listed).ToHashSet();
        return _onCards[card.Name] = Shows.Where(show => kept.Contains(show.Show)).ToList();
    }

    /// <summary>Writes on every card the board draws what it shows now.</summary>
    public void Refresh()
    {
        if (Shows.Count == 0) return;
        foreach (var cell in _room.Grid)
            foreach (var card in cell.Cards.Take(_room.MostPlaces(cell)))
                card.Shows = Of(card);
    }

    /// <summary>The same for one card that comes up though the board doesn't draw it: one from inside a pile.</summary>
    public void Refresh(Card card, GridItem cell)
    {
        if (Shows.Count > 0 && cell.Cards.IndexOf(card) >= _room.MostPlaces(cell)) card.Shows = Of(card);
    }

    /// <summary>What a card shows now. A value whose formula fails is left out, and the host is told once.</summary>
    /// <param name="problems">Where to put a failed formula's problem instead (show id → problem).</param>
    /// <param name="hidden">For the builder: takes the ids of the values not shown now (also those of other cards), which are then in the answer too.</param>
    public List<ShownValue> Of(Card card, Dictionary<int, string>? problems = null, List<int>? hidden = null)
    {
        var on = On(card);
        var values = new List<ShownValue>(on.Count);
        if (on.Count == 0 && hidden == null) return values;
        var context = new ExpressionContext(_room, GameSnapshot.LiveOf(_room), card: card);
        foreach (var show in hidden == null ? on : Shows)
        {
            var reading = show.Show.Value ?? "";
            var elsewhere = hidden != null && !on.Contains(show);
            try
            {
                if (show.Show.IsState)
                {
                    // v0.59: a state is there or it isn't
                    var isSo = string.IsNullOrWhiteSpace(reading) || Expression.Evaluate(reading, context) is var given && (given.Bool ?? NumberOf(given) > 0);
                    if (isSo && !string.IsNullOrWhiteSpace(show.Show.When)) isSo = Expression.Evaluate(reading = show.Show.When, context).AsBool();
                    if (!isSo || elsewhere) hidden?.Add(show.Show.Id);
                    if (isSo || hidden != null) values.Add(new ShownValue(show.Show.Id, null, "Yes", null, null));
                    continue;
                }

                var value = Expression.Evaluate(reading, context);
                var number = NumberOf(value);
                if (number is { } n) _started.TryAdd((card.Id, show.Show.Id), n);
                double? Read(string? formula, double? otherwise)
                {
                    if (string.IsNullOrWhiteSpace(formula)) return otherwise;
                    reading = formula;
                    return Math.Round(Expression.Evaluate(formula, context).AsNumber());
                }

                var started = _started.TryGetValue((card.Id, show.Show.Id), out var first) ? first : (double?)null;
                var normal = Read(show.Show.Normal, started);
                var full = Read(show.Show.Full, show.Variable?.Max ?? normal);
                var empty = Read(show.Show.Empty, show.Variable?.Min);
                var shown = new ShownValue(show.Show.Id, number, WordOf(value), normal, full, empty == 0 ? null : empty);
                var when = show.Show.When?.Trim();
                // The builder draws it all the same, also when the condition fails
                if (hidden != null) values.Add(shown);
                var there = true;
                if (string.Equals(when, CardShow.WhenNotNormal, StringComparison.OrdinalIgnoreCase))
                {
                    there = number != normal;
                }
                else if (!string.IsNullOrEmpty(when))
                {
                    reading = when;
                    there = Expression.Evaluate(when, context).AsBool();
                }

                if (!there || elsewhere) hidden?.Add(show.Show.Id);
                else if (hidden == null) values.Add(shown);
            }
            catch (NothingYetException)
            {
                // A variable it reads is still empty: nothing to show for now
            }
            catch (Exception e) when (e is ExpressionException or ArgumentException)
            {
                if (elsewhere) hidden!.Add(show.Show.Id); // it needn't work for a card that doesn't show it
                else if (problems != null) problems.TryAdd(show.Show.Id, e.Message);
                else _room.ReportFormulaProblem($"The value \"{show.Name}\" on the cards", reading, e.Message);
            }
        }

        return values;
    }

    /// <summary>
    /// How long the longest change between what a card showed and shows takes to be seen (0: nothing one sees changing).
    /// v0.61: Later: something changes, and it does once the step's cards have landed, also when nothing waits for it.
    /// </summary>
    public (int Ms, bool Later) ChangeOf(List<ShownValue>? before, List<ShownValue>? after)
    {
        if (before == null || after == null) return (0, false);
        var (longest, later) = (0, false);
        foreach (var show in Shows)
        {
            var (old, now) = (before.Find(v => v.Id == show.Show.Id), after.Find(v => v.Id == show.Show.Id));
            // (v0.59: a state comes or goes)
            var changes = show.Show.IsState ? old == null != (now == null) : old != null && now != null && (old.Number != now.Number || old.Text != now.Text);
            if (!changes) continue;
            later |= show.Show.IsState || show.Show.DurationMs > 0;
            var ms = show.Show.IsState ? CardShow.StateMs : IsSeen(show.Show, old!, now!) ? show.Show.DurationMs : 0;
            // v0.61: the game may show it in half the time, or let nothing wait for it
            longest = Math.Max(longest, show.Animation switch { null => ms, AnimationCatalog.Fast => ms / 2, _ => 0 });
        }

        return (longest, later);
    }

    /// <summary>
    /// v0.61: whether the browser draws anything while a value changes (card-values.ts: play and start). A yes/no is there or
    /// it isn't; an amount that is simply there at once, without any effect, changes in no time.
    /// </summary>
    private static bool IsSeen(CardShow show, ShownValue old, ShownValue now)
    {
        if (old.Text == "No" || now.Text == "No") return false;
        if (show.Travel != "instant") return true;
        var (from, to) = (old.Number ?? 0, now.Number ?? 0);
        if (from == to) return true; // (another word: it pops)
        // (the number that rises off the card is only there for a plain number; left out: what the look comes with, always something)
        return (to > from ? show.Up : show.Down) is not { } effects ||
               effects.Any(e => e != "float" && CardShowNames.Of("up").Contains(e)) ||
               effects.Contains("float") && old.Number != null && now.Number != null && string.IsNullOrEmpty(now.Text);
    }

    /// <summary>The number a value counts as, or null when it is only a word.</summary>
    private static double? NumberOf(ExprValue value)
    {
        if (value.Def?.Type == VariableTypeEnum.Enum && value.Def.Options.All(o => o.Number == null)) return null;
        try
        {
            return Math.Round(value.AsNumber());
        }
        catch (ExpressionException) when (value.Number == null && value.Bool == null)
        {
            return null;
        }
    }

    /// <summary>The word a value reads as (a choice, a yes/no, a name), or null for a plain number.</summary>
    private static string? WordOf(ExprValue value) =>
        value.Bool is { } yes ? yes ? "Yes" : "No" : value.Number != null && value.Def?.Type != VariableTypeEnum.Enum ? null : value.ToString();

    /// <summary>The settings as the browser gets them, once per loaded game.</summary>
    public List<CardShowView> Views() => Shows.Select(s => new CardShowView(s.Show, s.Name, s.Animation)).ToList();
}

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

    public IReadOnlyList<RoomCardShow> Shows { get; }

    public CardShowValues(Room room, List<CardShow>? shows)
    {
        _room = room;
        Shows = RoomCardShow.Of(shows, room.Columns, room.Variables, room.FormulaNames, room.Functions.All);
        if (Shows.Count == 0) return;
        foreach (var card in room.Grid.SelectMany(cell => cell.Cards)) Of(card);
    }

    /// <summary>Writes on every card the board draws what it shows now.</summary>
    public void Refresh()
    {
        if (Shows.Count == 0) return;
        foreach (var cell in _room.Grid)
            foreach (var card in cell.Cards.Take(CellLayouts.ShownCount(cell.Layout)))
                card.Shows = Of(card);
    }

    /// <summary>The same for one card that comes up though the board doesn't draw it: one from inside a pile.</summary>
    public void Refresh(Card card, GridItem cell)
    {
        if (Shows.Count > 0 && cell.Cards.IndexOf(card) >= CellLayouts.ShownCount(cell.Layout)) card.Shows = Of(card);
    }

    /// <summary>What a card shows now. A value whose formula fails is left out, and the host is told once.</summary>
    /// <param name="problems">Where to put a failed formula's problem instead (show id → problem).</param>
    /// <param name="hidden">For the builder: takes the ids of the values not shown now, which are then in the answer too.</param>
    public List<ShownValue> Of(Card card, Dictionary<int, string>? problems = null, List<int>? hidden = null)
    {
        var values = new List<ShownValue>(Shows.Count);
        var context = new ExpressionContext(_room, GameSnapshot.LiveOf(_room), card: card);
        foreach (var show in Shows)
        {
            var reading = show.Show.Value ?? "";
            try
            {
                if (show.Show.IsState)
                {
                    // v0.59: a state is there or it isn't
                    var isSo = string.IsNullOrWhiteSpace(reading) || Expression.Evaluate(reading, context) is var given && (given.Bool ?? NumberOf(given) > 0);
                    if (isSo && !string.IsNullOrWhiteSpace(show.Show.When)) isSo = Expression.Evaluate(reading = show.Show.When, context).AsBool();
                    if (!isSo) hidden?.Add(show.Show.Id);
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

                if (!there) hidden?.Add(show.Show.Id);
                else if (hidden == null) values.Add(shown);
            }
            catch (NothingYetException)
            {
                // A variable it reads is still empty: nothing to show for now
            }
            catch (Exception e) when (e is ExpressionException or ArgumentException)
            {
                if (problems != null) problems.TryAdd(show.Show.Id, e.Message);
                else _room.ReportFormulaProblem($"The value \"{show.Name}\" on the cards", reading, e.Message);
            }
        }

        return values;
    }

    /// <summary>How long the longest change between what a card showed and shows takes to be seen (0: nothing changed).</summary>
    public int ChangeMs(List<ShownValue>? before, List<ShownValue>? after)
    {
        if (before == null || after == null) return 0;
        var longest = 0;
        foreach (var now in after)
            if (before.Find(v => v.Id == now.Id) is { } old && (old.Number != now.Number || old.Text != now.Text))
                longest = Math.Max(longest, Shows.First(s => s.Show.Id == now.Id).Show.DurationMs);
        // v0.59: a state that comes or goes
        return longest < CardShow.StateMs && Shows.Any(s => s.Show.IsState && before.Exists(v => v.Id == s.Show.Id) != after.Exists(v => v.Id == s.Show.Id)) ? CardShow.StateMs : longest;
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
    public List<CardShowView> Views() => Shows.Select(s => new CardShowView(s.Show, s.Name)).ToList();
}

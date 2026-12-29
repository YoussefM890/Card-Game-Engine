using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// A rule action's cells setting that isn't just numbers (v0.38): a Cards or Cell variable ("game.Taken",
/// "game.Played, game.Taken", "game.Pile"), "from(game.Played)" or any formula that gives a cell. Worked out when the action runs.
/// </summary>
public static class PickCells
{
    /// <summary>Whether a cells setting has a part that isn't a plain number.</summary>
    public static bool NeedsWorkingOut(string? text) =>
        !string.IsNullOrWhiteSpace(text) && Parts(text).Any(p => !int.TryParse(p, out _));

    /// <summary>
    /// The numbers the setting stands for, in order: cell numbers, and the numbers of Cards variables
    /// (<see cref="CardLists.IsNumber"/>) for the cards they name. Throws ArgumentException with a readable message.
    /// </summary>
    /// <param name="nothingYet">
    /// What a part gives that names a variable holding nothing yet: false = an error (a step needs its cells now),
    /// true = no cell (a list read as the game stands, v0.45).
    /// </param>
    public static List<int> Resolve(string? text, ExpressionContext formulas, string label, bool nothingYet = false)
    {
        var (numbers, cards) = Mixed(text, formulas, label, nothingYet);
        if (cards.Count > 0)
            throw new ArgumentException($"{label} \"{text}\" gives cards, and this setting takes cells. For the cell a card " +
                                        "lies in write .cell after it (e.g. game.Taken.first.cell).");
        return numbers;
    }

    /// <summary>
    /// The setting's parts: numbers (cells, and the numbers of Cards variables) and, since v0.47, cards a formula
    /// answers with (me.Hand.cards.where(c => c.rank = Joker), a function giving a list of card), in order.
    /// </summary>
    public static (List<int> Numbers, List<Card> Cards) Mixed(string? text, ExpressionContext formulas, string label,
        bool nothingYet = false)
    {
        var numbers = new List<int>();
        var cards = new List<Card>();
        foreach (var part in Parts(text ?? ""))
        {
            if (int.TryParse(part, out var number))
            {
                numbers.Add(number);
                continue;
            }

            // A list gives each of its cells (tables.Seats.Hand); anything else its one value
            Read(part, () => Expression.EvaluateMany(part, formulas), label, nothingYet, numbers, cards);
        }

        return (numbers, cards);
    }

    /// <summary>The cells and cards that one part gives; its values worked out by the caller, or here.</summary>
    internal static void Read(string part, Func<IEnumerable<ExprValue>> values, string label, bool nothingYet, List<int> numbers, List<Card> cards)
    {
        try
        {
            foreach (var value in values()) Add(value);
        }
        catch (NothingYetException) when (nothingYet)
        {
        }
        catch (ExpressionException e)
        {
            throw new ArgumentException($"{label} \"{part}\": {e.Message}");
        }

        void Add(ExprValue value)
        {
            if (value.Kind == ValueKind.Card)
            {
                if (value.Card != null) cards.Add(value.Card);
            }
            else if (value.Kind == ValueKind.List && value.Number == null)
            {
                foreach (var item in value.Items!) Add(item);
            }
            else
            {
                numbers.Add((int)Math.Round(value.AsNumber()));
            }
        }
    }

    /// <summary>
    /// A setting that takes cells only (Shuffle Deck, Sort Cards): cell numbers, a Cell variable or
    /// from(game.Played). A Cards variable is refused with a readable message.
    /// </summary>
    public static List<int> Cells(string? text, ExpressionContext formulas, string label, bool nothingYet = false)
    {
        var numbers = Resolve(text, formulas, label, nothingYet);
        if (numbers.FirstOrDefault(CardLists.IsNumber) is var cards && cards != 0)
            throw new ArgumentException($"{label} takes cells, and \"{text}\" names cards. " + CellHint(formulas, cards));
        return numbers;
    }

    /// <summary>"For the cell ... write from(game.Played)", naming the Cards variable that was given.</summary>
    public static string CellHint(ExpressionContext formulas, int cardsNumber) =>
        $"For the cell a card was picked from write from(game.{CardLists.VariableOf(formulas.Room, cardsNumber)?.Name.Trim() ?? "Cards_variable"}).";

    /// <summary>
    /// The cards a setting names, each with the cell to remember for it: the cards lying in a cell now (that cell),
    /// and the cards of a Cards variable (the cell each was taken from).
    /// </summary>
    public static List<PickedCard> Cards(string? text, ExpressionContext formulas, string label)
    {
        var cards = new List<PickedCard>();
        var (numbers, given) = Mixed(text, formulas, label);
        foreach (var number in numbers)
        {
            if (CardLists.VariableOf(formulas.Room, number) is { } variable)
            {
                cards.AddRange(formulas.Named(variable));
                continue;
            }

            if (number < 0 || number >= formulas.State.Grid.Count)
                throw new ArgumentException($"{label}: there is no cell {number}.");
            cards.AddRange(formulas.State.Grid[number].Cards.Select(c => new PickedCard(c.Id, number)));
        }

        // Cards a formula answered with (v0.47), each remembered with the cell it lies in now
        cards.AddRange(given.Select(c => new PickedCard(c.Id, CardLists.CellOf(c.Id, formulas.State.Grid))));
        return cards.DistinctBy(c => c.CardId).ToList();
    }

    /// <summary>The comma-separated parts, leaving commas inside ( ) and [ ] alone.</summary>
    public static IReadOnlyList<string> Parts(string text)
    {
        if (Known.TryGetValue(text, out var known)) return known;
        var parts = Split(text);
        if (Known.Count < 20_000) Known.TryAdd(text, parts);
        return parts;
    }

    /// <summary>v0.58: texts taken apart before: rules ask for the parts of the same few settings after every action.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string[]> Known = new();

    private static string[] Split(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (c == ',' && depth <= 0)
            {
                parts.Add(text[start..i].Trim());
                start = i + 1;
            }
        }

        parts.Add(text[start..].Trim());
        return parts.Where(p => p.Length > 0).ToArray();
    }
}

using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// A rule action's cells setting that isn't just numbers (v0.38): a Cards or Cell variable ("[Taken]",
/// "[Played], [Taken]", "[Pile]"), "from([Played])" or any formula that gives a cell. Worked out when the action runs.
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
        var result = new List<int>();
        foreach (var part in Parts(text ?? ""))
        {
            if (int.TryParse(part, out var number))
            {
                result.Add(number);
                continue;
            }

            try
            {
                // A table's column gives every row's cell ([Hand]); anything else its one number
                result.AddRange(Expression.EvaluateMany(part, formulas).Select(v => (int)Math.Round(v.AsNumber())));
            }
            catch (NothingYetException) when (nothingYet)
            {
            }
            catch (ExpressionException e)
            {
                throw new ArgumentException($"{label} \"{part}\": {e.Message}");
            }
        }

        return result;
    }

    /// <summary>
    /// A setting that takes cells only (Shuffle Deck, Sort Cards): cell numbers, a Cell variable or
    /// from([Played]). A Cards variable is refused with a readable message.
    /// </summary>
    public static List<int> Cells(string? text, ExpressionContext formulas, string label, bool nothingYet = false)
    {
        var numbers = Resolve(text, formulas, label, nothingYet);
        if (numbers.FirstOrDefault(CardLists.IsNumber) is var cards && cards != 0)
            throw new ArgumentException($"{label} takes cells, and \"{text}\" names cards. " + CellHint(formulas, cards));
        return numbers;
    }

    /// <summary>"For the cell ... write from([Played])", naming the Cards variable that was given.</summary>
    public static string CellHint(ExpressionContext formulas, int cardsNumber) =>
        $"For the cell a card was picked from write from([{CardLists.VariableOf(formulas.Room, cardsNumber)?.Name ?? "Cards variable"}]).";

    /// <summary>
    /// The cards a setting names, each with the cell to remember for it: the cards lying in a cell now (that cell),
    /// and the cards of a Cards variable (the cell each was taken from).
    /// </summary>
    public static List<PickedCard> Cards(string? text, ExpressionContext formulas, string label)
    {
        var cards = new List<PickedCard>();
        foreach (var number in Resolve(text, formulas, label))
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

        return cards.DistinctBy(c => c.CardId).ToList();
    }

    /// <summary>The comma-separated parts, leaving commas inside ( ) and [ ] alone.</summary>
    public static List<string> Parts(string text)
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
        return parts.Where(p => p.Length > 0).ToList();
    }
}

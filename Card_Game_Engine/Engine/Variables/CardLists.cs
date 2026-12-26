using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// Cards variables (v0.38). A Cards variable names cards wherever they lie, so in a formula it stands where a
/// cell number goes: it gives a number of its own (<see cref="NumberOf"/>) that the formula's context turns back
/// into its cards. Cell numbers start at 0, these numbers lie far below, so the two never meet.
/// </summary>
public static class CardLists
{
    private const int First = -1000;
    private const int Most = 100_000;

    /// <summary>The number that stands for a Cards variable where a cell number is expected.</summary>
    public static int NumberOf(Room room, VariableDefinition def) => First - room.Variables.IndexOf(def);

    public static bool IsNumber(int number) => number <= First && number > First - Most;

    /// <summary>The Cards variable a number stands for (null: none).</summary>
    public static VariableDefinition? VariableOf(Room room, int number)
    {
        var index = First - number;
        return IsNumber(number) && index < room.Variables.Count && room.Variables[index].Type == VariableTypeEnum.Cards
            ? room.Variables[index]
            : null;
    }

    public static string Store(IEnumerable<PickedCard> cards) =>
        string.Join(",", cards.DistinctBy(c => c.CardId).Select(c => $"{c.CardId}@{c.From}"));

    public static bool IsStored(string text) =>
        text.Split(',').All(part => part.Split('@') is { Length: 2 } pair && int.TryParse(pair[0], out _) && int.TryParse(pair[1], out _));

    public static List<PickedCard> Read(string? stored) =>
        string.IsNullOrEmpty(stored) || !IsStored(stored)
            ? new()
            : stored.Split(',').Select(part => part.Split('@')).Select(pair => new PickedCard(int.Parse(pair[0]), int.Parse(pair[1]))).ToList();

    /// <summary>These cards where they lie on this board now, in the list's order (a card that left the board is skipped).</summary>
    public static List<Card> OnBoard(IEnumerable<PickedCard> cards, List<GridItem> grid)
    {
        var found = new List<Card>();
        foreach (var (id, from) in cards)
            if (Find(id, from, grid) is { } card)
                found.Add(card);
        return found;
    }

    /// <summary>
    /// v0.58: one card on this board; first in the cell it was taken from, where it nearly always still lies while a
    /// formula about picked cards is worked out (Rummy 51's bots ask it thousands of times a move).
    /// </summary>
    private static Card? Find(int id, int from, List<GridItem> grid)
    {
        if (from >= 0 && from < grid.Count && In(grid[from]) is { } there) return there;
        foreach (var cell in grid)
            if (In(cell) is { } card)
                return card;
        return null;

        Card? In(GridItem cell)
        {
            foreach (var card in cell.Cards)
                if (card.Id == id)
                    return card;
            return null;
        }
    }

    /// <summary>The cell a card lies in now (-1: it left the board).</summary>
    public static int CellOf(int cardId, List<GridItem> grid) =>
        grid.FindIndex(cell => cell.Cards.Any(c => c.Id == cardId));
}

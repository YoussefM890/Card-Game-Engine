using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <param name="Variables">The card variables, in the game's order (the table's columns).</param>
/// <param name="Cards">One row per deck card, in deck order: its name and each variable's value as players read it.</param>
/// <param name="Problems">Formula problems (the failing value shows the type's default).</param>
public record CardValuesResult(List<CardVariableColumn> Variables, List<CardValueRow> Cards, List<string> Problems);

public record CardVariableColumn(int Id, string Name);

/// <param name="Index">The card's position in the starting deck (copies of one card have different indexes).</param>
/// <param name="Pinned">Ids of the variables whose value was typed by hand for this card.</param>
public record CardValueRow(int Index, string Name, int Rank, int Suit, Dictionary<int, string> Values, List<int> Pinned);

/// <summary>Works out a game's card values without a real room: the builder's preview and the checker use it.</summary>
public static class CardValueReport
{
    public static CardValuesResult For(CreateGame game)
    {
        var problems = new List<string>();
        var room = new Room("card-values")
        {
            Players = game.Players,
            Variables = game.Variables ?? new(),
            Columns = new CardColumns(game.CardColumns),
        };
        room.FormulaNames = Expression.MultiWordNames(room.Players ?? new(), game.Teams ?? new(),
            room.Variables.Concat(room.Columns.All));

        try
        {
            // Only the deck matters: a one-cell board holding every card.
            room.CardContainerService.ClearAndCreateEmptyGrid(1, 1, new());
            room.CardContainerService.SetStartingDeck(game.StartingDeck, 0, room.Columns);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return new CardValuesResult(new(), new(), new() { $"The deck can't be set up: {e.Message}" });
        }

        var (table, buildProblems) = CardValueTable.Build(room);
        problems.AddRange(buildProblems);

        var defs = room.Variables.Where(v => v.Scope == VariableScopeEnum.Card).ToList();
        // Deck cards get ids 1, 2, 3... in deck order.
        var rows = room.Grid.SelectMany(g => g.Cards).Select(card => new CardValueRow(
            card.Id - 1, card.Name, card.FaceValue, card.Suit,
            defs.ToDictionary(d => d.Id, d => Display(table, card, d, room)),
            defs.Where(d => card.PinnedValues.ContainsKey(d.Id)).Select(d => d.Id).ToList())).ToList();

        return new CardValuesResult(defs.Select(d => new CardVariableColumn(d.Id, d.Name)).ToList(), rows, problems);
    }

    private static string Display(CardValueTable table, Card card, VariableDefinition def, Room room)
    {
        try
        {
            return VariableValues.Display(def, table.Get(card, def), room.Players);
        }
        catch (ExpressionException)
        {
            return VariableValues.Display(def, VariableValues.Parse(def, null, room.Players), room.Players);
        }
    }
}

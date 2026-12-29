using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.CardShows;

/// <param name="Cards">What each deck card shows at the start, in deck order (with what is hidden then).</param>
/// <param name="Hidden">Per deck card, the ids of the values it does not show at the start: not yet, or it is not one of their cards.</param>
/// <param name="Values">How the values look, with the names players read (those every card leaves out are missing).</param>
/// <param name="Problems">Value id → why its formula can't be worked out.</param>
public record CardShowsResult(List<List<ShownValue>> Cards, List<List<int>> Hidden, List<CardShowView> Values, Dictionary<int, string> Problems);

/// <summary>What a game's cards would show, for the builder: worked out by the engine on the game as it is set up.</summary>
public static class CardShowReport
{
    /// <param name="game">A game of its own: loading it writes on it.</param>
    public static CardShowsResult For(global::CreateGame game)
    {
        var room = new Room("card-shows");
        room.LoadGame(game);
        var problems = new Dictionary<int, string>();
        // Deck cards get ids 1, 2, 3... in deck order
        var hidden = new List<List<int>>();
        var cards = room.Grid.SelectMany(cell => cell.Cards).OrderBy(card => card.Id).Select(card =>
        {
            hidden.Add(new());
            return room.CardShows!.Of(card, problems, hidden[^1]);
        }).ToList();
        return new CardShowsResult(cards, hidden, room.CardShows!.Views(), problems);
    }
}

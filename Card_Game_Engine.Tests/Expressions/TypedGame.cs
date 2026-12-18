namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// The game the typed formula tests share (v0.47). A 5 x 2 board: hands 0 (South) and 1 (West), meld spots 2, 3
/// and 4, a spare cell 5, the deck 9. Rummy-style functions: isSet, isRun (jokers fill gaps, Ace low or high),
/// fits, and a few that call themselves.
/// </summary>
public static class TypedGame
{
    public const string RummyFunctions = """
        {"id": 1, "name": "high", "description": "A card's rank as a number with the Ace on top",
         "inputs": [{"name": "card", "type": "card"}], "formula": "if(card.rank = Ace, 14, card.rank)"},
        {"id": 2, "name": "isSet", "description": "3 or 4 cards of one rank, every suit once; jokers stand for any card",
         "inputs": [{"name": "cards", "type": "list of card"}], "with": [{"name": "plain", "formula": "cards.where(c => c.rank <> Joker)"}],
         "formula": "cards.count >= 3 and cards.count <= 4 and plain.count >= 1 and plain.all(c => c.rank = plain.first.rank) and plain.distinct(c => c.suit).count = plain.count"},
        {"id": 3, "name": "isRun", "description": "3 or more cards of one suit in a row, Ace low or high; jokers fill gaps",
         "inputs": [{"name": "cards", "type": "list of card"}], "with": [
           {"name": "plain", "formula": "cards.where(c => c.rank <> Joker)"},
           {"name": "aceLow", "formula": "plain.max(c => c.rank) - plain.min(c => c.rank) < cards.count"},
           {"name": "aceHigh", "formula": "plain.max(c => high(c)) - plain.min(c => high(c)) < cards.count"}],
         "formula": "cards.count >= 3 and plain.count >= 1 and plain.all(c => c.suit = plain.first.suit) and plain.distinct(c => c.rank).count = plain.count and (aceLow or aceHigh)"},
        {"id": 4, "name": "fits", "description": "The card can be added to the meld",
         "inputs": [{"name": "card", "type": "card"}, {"name": "meld", "type": "list of card"}], "formula": "meld.count > 0 and (isSet(meld.plus(card)) or isRun(meld.plus(card)))"}
        """;

    public const string CountingFunctions = """
        {"id": 11, "name": "fact", "inputs": [{"name": "n", "type": "number"}], "formula": "if(n <= 1, 1, n * fact(n - 1))"},
        {"id": 12, "name": "fib", "inputs": [{"name": "n", "type": "number"}], "formula": "if(n < 2, n, fib(n - 1) + fib(n - 2))"},
        {"id": 13, "name": "points", "description": "What a list of cards is worth",
         "inputs": [{"name": "cards", "type": "list of card"}], "formula": "if(cards.count = 0, 0, cards.first.Points + points(cards.skip(1)))"},
        {"id": 14, "name": "scoreOf", "inputs": [{"name": "who", "type": "player"}], "formula": "who.Score + game.Round"},
        {"id": 15, "name": "hearts", "description": "The hearts of a list of cards",
         "inputs": [{"name": "cards", "type": "list of card"}], "formula": "cards.where(c => c.suit = Hearts)"}
        """;

    /// <param name="functions">The game's own functions, as written between the [ ] of the list (empty: the game has none).</param>
    public static string Json(string functions = "", string rules = "") => $$"""
        {
          "width": 5, "height": 2, "startingPosition": 9, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "West"}],
          "variables": [
            {"id": 1, "name": "Round", "type": 0, "scope": 0, "initialValue": "3"},
            {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "10"},
            {"id": 3, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-2"},
            {"id": 4, "name": "Order", "type": 4, "scope": 0, "initialValue": "-2,-1"},
            {"id": 5, "name": "Taken", "type": 5, "scope": 0},
            {"id": 6, "name": "Spot", "type": 6, "scope": 0, "initialValue": "1"},
            {"id": 7, "name": "Points", "type": 0, "scope": 3, "initialValue": "1",
             "exceptions": [{"when": "this.Rank = 7", "value": "5"}]},
            {"id": 8, "name": "Trick_Points", "type": 0, "scope": 3, "initialValue": "2"},
            {"id": 9, "name": "Lead", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Hearts"}]}
          ],
          "tables": [
            {"id": 1, "name": "Seats", "key": "Player",
             "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}, {"name": "Melds", "type": "cells"}],
             "rows": [{"id": 1, "Player": "South", "Hand": 0, "Melds": "2, 3"}, {"id": 2, "Player": "West", "Hand": 1, "Melds": "4"}]}
          ],
          "functions": [{{functions}}],
          "startingDeck": [
            {"value": 7, "suit": 1}, {"value": 7, "suit": 2}, {"value": 7, "suit": 3}, {"value": 7, "suit": 4},
            {"value": 5, "suit": 1}, {"value": 6, "suit": 1}, {"value": 8, "suit": 1}, {"value": 9, "suit": 1},
            {"value": 12, "suit": 4}, {"value": 13, "suit": 4}, {"value": 1, "suit": 4}, {"value": 2, "suit": 4},
            {"value": 3, "suit": 4}, {"value": 9, "suit": 3}, {"value": 14, "suit": 5}],
          "rules": [{{rules}}]
        }
        """;

    /// <summary>The game with cards laid out: a cell number and the cards put on it one by one (the last is on top).</summary>
    public static TestGame With(string functions, params (int Cell, string[] Cards)[] cells)
    {
        var game = new TestGame(Json(functions));
        foreach (var (cell, cards) in cells)
        foreach (var card in cards)
            game.Place(card, cell);
        return game;
    }
}

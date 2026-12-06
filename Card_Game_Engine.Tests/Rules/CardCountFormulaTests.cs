namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// Move Cards' Card Count is a number or a formula (v0.36): "draw as many cards as have piled up". A written 0
/// still means every card; a formula that gives 0 moves nothing.
/// </summary>
public class CardCountFormulaTests
{
    // Cell 0: the deck (5 cards), cell 1: a hand. The button moves [To Draw] cards from the deck to the hand.
    private static string Game(string toDraw, string count = "[To Draw]") => """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "To Draw", "type": 0, "scope": 0, "initialValue": "TODRAW"}],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1},
                           {"value": 5, "suit": 1}, {"value": 6, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Take", "visibleTo": [-1]}],
          "rules": [
            {"description": "Take", "triggers": [{"id": -1, "parameters": []}], "actions": [
              {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}, {"id": 0, "value": "COUNT"}]}],
             "rules": []}]
        }
        """.Replace("TODRAW", toDraw).Replace("COUNT", count);

    private static TestGame Taken(string toDraw, string count = "[To Draw]")
    {
        var game = new TestGame(Game(toDraw, count));
        game.Room.RuleService.FireTriggerIfFound(-1);
        return game;
    }

    [Theory]
    [InlineData("2", 2)]
    [InlineData("4", 4)]
    [InlineData("9", 5)] // more than the deck holds: all it has
    public void A_formula_says_how_many_cards_move(string toDraw, int moved)
    {
        var game = Taken(toDraw);
        Assert.Equal(moved, game.Room.Grid[1].Cards.Count);
        Assert.Equal(5 - moved, game.Room.Grid[0].Cards.Count);
    }

    [Fact]
    public void A_formula_that_gives_0_moves_nothing_but_a_written_0_moves_every_card()
    {
        Assert.Empty(Taken("0").Room.Grid[1].Cards);
        Assert.Equal(5, Taken("0", "0").Room.Grid[1].Cards.Count);
    }

    [Fact]
    public void A_formula_can_do_sums()
    {
        Assert.Equal(3, Taken("1", "[To Draw] + 2").Room.Grid[1].Cards.Count);
    }
}

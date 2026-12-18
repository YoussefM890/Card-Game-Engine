namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.46: Turn Cards' and Move Cards' "Visible To Players" take what Set Variable's players take: ids, names, "me"
/// or a Player variable. Before, only ids worked, and "[Player]" (AI, Old Maid "Offer") failed while playing.
/// </summary>
public class VisibleToPlayersTests
{
    private static TestGame Game(string turnTo, string moveTo)
    {
        var game = new TestGame("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}, {"id": -3, "role": "Seat 3"}],
              "variables": [{"id": 1, "name": "Who", "type": 3, "scope": 0, "initialValue": "Seat 2"}],
              "startingDeck": [{"value": 5, "suit": 1}],
              "manualTriggers": [{"id": -1, "name": "Turn", "visibleTo": [-1, -2, -3]},
                                 {"id": -2, "name": "Move", "visibleTo": [-1, -2, -3]}],
              "rules": [
                {"triggers": [{"id": -1, "parameters": []}], "actions": [
                  {"id": 14, "parameters": [{"id": 5, "value": "0"}, {"id": 11, "value": "TURNTO"}]}]},
                {"triggers": [{"id": -2, "parameters": []}], "actions": [
                  {"id": 2, "parameters": [{"id": 0, "value": "1"}, {"id": 1, "value": "0"}, {"id": 2, "value": "1"},
                                           {"id": 11, "value": "MOVETO"}]}]}
              ]
            }
            """.Replace("TURNTO", turnTo).Replace("MOVETO", moveTo));
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    [Theory]
    [InlineData("game.Who")]
    [InlineData("Seat 2")]
    [InlineData("-2")]
    public void Turn_cards_shows_them_to_a_player_given_by_variable_name_or_id(string players)
    {
        var game = Game(players, "-3");

        game.Room.RuleService.FireTriggerIfFound(-1);

        Assert.Equal(new[] { -2 }, game.Room.Grid[0].Cards.Single().VisibleTo);
    }

    [Fact]
    public void Move_cards_shows_them_to_a_player_given_by_a_variable()
    {
        var game = Game("-2", "game.Who, Seat 3");

        game.Room.RuleService.FireTriggerIfFound(-2);

        Assert.Equal(new[] { -2, -3 }, game.Room.Grid[1].Cards.Single().VisibleTo.OrderByDescending(x => x));
    }
}

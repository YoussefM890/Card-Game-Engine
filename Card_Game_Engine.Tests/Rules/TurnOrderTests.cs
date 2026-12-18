namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// Players who are out of a round leave the Turn_order list and "next turn" follows it (v0.46, the AI guide's way to
/// skip them). A player taken out on their own turn hands it on to the next seat still in the list, not to the
/// first of the list.
/// </summary>
public class TurnOrderTests
{
    // Four seats. Game Start sets the Turn_order; "Out" takes the player in Turn out, then advances Turn along the order.
    private static TestGame Started(string turn, string order)
    {
        var game = new TestGame("""
            {
              "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"},
                          {"id": -3, "role": "Seat 3"}, {"id": -4, "role": "Seat 4"}],
              "variables": [
                {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "TURN"},
                {"id": 2, "name": "Turn_order", "type": 4, "scope": 0, "initialValue": "ORDER"}],
              "startingDeck": [],
              "manualTriggers": [{"id": -1, "name": "Out", "visibleTo": [-1, -2, -3, -4]},
                                 {"id": -2, "name": "Next", "visibleTo": [-1, -2, -3, -4]}],
              "rules": [
                {"description": "Out", "triggers": [{"id": -1, "parameters": []}], "actions": [
                  {"id": 9, "parameters": [{"id": 12, "value": "2"}, {"id": 15, "value": "1"}, {"id": 16, "value": "game.Turn"}]},
                  {"id": 8, "parameters": [{"id": 12, "value": "1"}, {"id": 14, "value": "2"}]}]},
                {"description": "Next", "triggers": [{"id": -2, "parameters": []}], "actions": [
                  {"id": 8, "parameters": [{"id": 12, "value": "1"}, {"id": 14, "value": "2"}]}]}
              ]
            }
            """.Replace("TURN", turn).Replace("ORDER", order));
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    [Fact]
    public void A_player_who_goes_out_on_their_turn_hands_it_to_the_next_seat_still_in()
    {
        var game = Started("Seat 2", "Seat 1, Seat 2, Seat 3, Seat 4");

        game.Room.RuleService.FireTriggerIfFound(-1);

        Assert.Equal("Seat 3", game.Shown("Turn"));
        Assert.Equal("Seat 1, Seat 3, Seat 4", game.Shown("Turn_order"));
    }

    [Fact]
    public void Next_turn_skips_the_players_already_out()
    {
        var game = Started("Seat 1", "Seat 1, Seat 3, Seat 4");

        game.Room.RuleService.FireTriggerIfFound(-2);
        Assert.Equal("Seat 3", game.Shown("Turn"));
        game.Room.RuleService.FireTriggerIfFound(-2);
        game.Room.RuleService.FireTriggerIfFound(-2);
        Assert.Equal("Seat 1", game.Shown("Turn"));
    }

    [Fact]
    public void The_last_seat_going_out_wraps_round_to_the_first_still_in()
    {
        var game = Started("Seat 4", "Seat 2, Seat 3, Seat 4");

        game.Room.RuleService.FireTriggerIfFound(-1);

        Assert.Equal("Seat 2", game.Shown("Turn"));
    }

    [Theory]
    [InlineData("Seat 3, Seat 1")]
    [InlineData("-3,-1")]
    [InlineData("-3, -1")]
    public void A_rule_sets_the_turn_order_by_names_or_ids(string value)
    {
        var game = new TestGame("""
            {
              "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}, {"id": -3, "role": "Seat 3"}],
              "variables": [{"id": 2, "name": "Turn_order", "type": 4, "scope": 0, "initialValue": "-1,-2,-3"}],
              "startingDeck": [],
              "manualTriggers": [{"id": -1, "name": "Set", "visibleTo": [-1, -2, -3]}],
              "rules": [{"triggers": [{"id": -1, "parameters": []}], "actions": [
                {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "VALUE"}]}]}]
            }
            """.Replace("VALUE", value));
        game.Room.RuleService.FireTriggerIfFound(0);

        game.Room.RuleService.FireTriggerIfFound(-1);

        Assert.Equal("Seat 3, Seat 1", game.Shown("Turn_order"));
    }
}

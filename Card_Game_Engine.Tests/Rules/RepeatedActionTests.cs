namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// A rule that lists the same action twice runs it twice, whatever fires the rule (v0.35: a condition-fired rule
/// used to run identical actions once, so "deal a card, deal a card" dealt one).
/// </summary>
public class RepeatedActionTests
{
    // Cell 0: the deck, cell 1: a hand. Game Start sets Go, and the rule on game.Go moves one card, twice.
    private const string Game = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "Go", "type": 1, "scope": 0, "initialValue": "No"}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 4}],
          "rules": [
            {"description": "Start", "triggers": [{"id": 0, "parameters": []}], "actions": [
              {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "Yes"}]}], "rules": []},
            {"description": "Two cards", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Go = Yes"}]}], "actions": [
              {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]},
              {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}]
        }
        """;

    [Fact]
    public void A_condition_fired_rule_runs_the_same_action_as_often_as_it_is_listed()
    {
        var game = new TestGame(Game);
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Equal(2, game.Room.Grid[1].Cards.Count);
        Assert.Single(game.Room.Grid[0].Cards);
    }
}

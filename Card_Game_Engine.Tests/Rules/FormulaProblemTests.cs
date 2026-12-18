namespace Card_Game_Engine.Tests.Rules;

/// <summary>A formula that breaks while playing is reported to the host once, not only written to the server log.</summary>
public class FormulaProblemTests
{
    [Fact]
    public void A_broken_condition_is_reported_once()
    {
        var game = new TestGame("""
            {
              "width": 1, "height": 1,
              "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "variables": [{"id": 1, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"}],
              "rules": [
                {"triggers": [{"id": -1, "parameters": []}],
                 "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
                {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Round = Round two please"}]}],
                 "actions": [], "rules": []}
              ]
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(-1);
        game.Room.RuleService.FireTriggerIfFound(-1);
        var problem = Assert.Single(game.Room.PendingProblems);
        Assert.Contains("game.Round = Round two please", problem);
    }
}

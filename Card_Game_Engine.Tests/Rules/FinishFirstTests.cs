namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// "Finish this rule before others react": the Bid 15 case from the Crown &amp; Sabotage build. The button sets the
/// bid before resetting the passes, so for one action "3 passes and a bid" is true.
/// </summary>
public class FinishFirstTests
{
    private static TestGame NewGame(bool finishFirst) => new($$"""
        {
          "width": 1, "height": 1,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [
            {"id": 1, "name": "Passes", "type": 0, "scope": 0, "initialValue": "3"},
            {"id": 2, "name": "High_Bid", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 3, "name": "Bidding_Over", "type": 1, "scope": 0, "initialValue": "false"}
          ],
          "rules": [
            {"description": "Bid 15", "finishFirst": {{(finishFirst ? "true" : "false")}},
             "triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "15"}]},
               {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "0"}]}
             ], "rules": []},
            {"description": "Bidding ends after 3 passes and a bid",
             "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Passes = 3 and game.High_Bid > 0"}]}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "true"}]}],
             "rules": []}
          ]
        }
        """);

    [Fact]
    public void Without_finish_first_another_rule_sees_the_rule_half_done()
    {
        var game = NewGame(finishFirst: false);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal("Yes", game.Shown("Bidding_Over"));
    }

    [Fact]
    public void With_finish_first_other_rules_only_see_the_finished_rule()
    {
        var game = NewGame(finishFirst: true);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal("No", game.Shown("Bidding_Over"));
        Assert.Equal("15", game.Shown("High_Bid"));
        Assert.Equal("0", game.Shown("Passes"));
    }

    [Fact]
    public void With_finish_first_a_condition_true_at_the_end_still_fires_once_after()
    {
        var game = NewGame(finishFirst: true);
        game.Set("Passes", "2");
        game.Room.Rules[0].Actions.RemoveAt(1); // the bid no longer resets the passes
        game.Set("Passes", "3");
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal("Yes", game.Shown("Bidding_Over"));
    }
}

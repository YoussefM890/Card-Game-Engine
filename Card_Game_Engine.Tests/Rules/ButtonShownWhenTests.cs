namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// Buttons: "shown when" decides whether a player sees the button at all, "available when" whether it works (else
/// greyed out). The bidding case: Bid buttons show during bidding, greyed when it isn't your turn, gone afterwards.
/// </summary>
public class ButtonShownWhenTests
{
    private static TestGame NewGame() => new("""
        {
          "width": 1, "height": 1, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Bidding",
             "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "Playing"}]},
            {"id": 2, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"}
          ],
          "manualTriggers": [{"id": -1, "name": "Bid 15", "visibleTo": [-1, -2], "shownWhen": "game.Phase = Bidding",
                              "availableWhen": "game.Turn = me", "whenUnavailable": 0}],
          "rules": []
        }
        """);

    [Fact]
    public void Shown_in_its_phase_greyed_when_not_your_turn()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.True(Assert.Single(game.Room.GetManualTriggersByPlayer(-1)).Available);
        Assert.False(Assert.Single(game.Room.GetManualTriggersByPlayer(-2)).Available);
    }

    [Fact]
    public void Gone_outside_its_phase()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Set("Phase", "Playing");
        Assert.Empty(game.Room.GetManualTriggersByPlayer(-1));
        Assert.False(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[0], -1));
    }
}

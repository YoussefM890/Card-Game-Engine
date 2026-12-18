using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Enums;
using System.Text.Json;
using Xunit;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.50 (PO finding 30): a player or side whose name has a space ("Player 1", "Team Gold") is written in a formula
/// with _ for the space, like every other name: Player_1.Score.
/// </summary>
public class SpacedNameTests
{
    private const string Game = """
        {
          "width": 3, "height": 2, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Player 1", "teamId": 1}, {"id": -2, "role": "Player 2", "teamId": 2}],
          "teams": [{"id": 1, "name": "Team Gold"}, {"id": 2, "name": "Team Blue"}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 2, "name": "Damage_1", "type": 0, "scope": 1, "initialValue": "4"},
            {"id": 3, "name": "Gold", "type": 0, "scope": 2, "initialValue": "7"}
          ],
          "startingDeck": [{"value": 2, "suit": 1}],
          "rules": [
            {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "Player_1.Damage_1 > 0 and game.Turn = Player_1 and Team_Gold.Gold = 7"}]}],
             "actions": [], "rules": []}
          ]
        }
        """;

    [Fact]
    public void A_name_with_a_space_is_written_with_underscores()
    {
        var game = new TestGame(Game);
        Assert.Equal("4", game.Eval("Player_1.Damage_1").ToString());
        Assert.Equal("4", game.Eval("player_1.Damage_1").ToString());
        Assert.True(game.Eval("game.Turn = Player_1").Bool);
        Assert.Equal("7", game.Eval("Team_Gold.Gold").ToString());
    }

    [Fact]
    public void The_checker_takes_it_and_suggests_it_as_it_is_typed()
    {
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error);
        var wrong = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game.Replace("Player_1.Damage_1 > 0", "Player_3.Damage_1 > 0"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.Contains(wrong, c => c.Message.Contains("Players: Player_1, Player_2"));
    }
}

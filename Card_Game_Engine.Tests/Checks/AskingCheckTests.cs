using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The checker on options and the Ask action (v0.41).</summary>
public class AskingCheckTests
{
    private static List<GameCheck> Check(string variables, string actions = "") => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>($$"""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
              "variables": [{{variables}}],
              "startingDeck": [{"value": 5, "suit": 1}],
              "manualTriggers": [{"id": -1, "name": "Go", "visibleTo": [-1, -2]}],
              "rules": [{"triggers": [{"id": -1, "parameters": []}], "actions": [{{actions}}], "rules": []}]
            }
            """, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    [Fact]
    public void An_option_must_be_a_game_variable_players_can_choose()
    {
        var checks = Check("""{"id": 1, "name": "Bid", "type": 0, "scope": 1, "initialValue": "0", "askAtStart": true}""");
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("\"Bid\" is marked"));
    }

    [Fact]
    public void An_option_starting_where_players_cannot_choose_is_flagged()
    {
        var checks = Check("""{"id": 1, "name": "Goal", "type": 0, "scope": 0, "initialValue": "12", "askAtStart": true, "choices": [8, 10, 15]}""");
        Assert.Contains(checks, c => c.Message.Contains("Option \"Goal\" starts at 12"));
    }

    [Fact]
    public void A_number_option_without_limits_gets_a_tip()
    {
        var checks = Check("""{"id": 1, "name": "Lives", "type": 0, "scope": 0, "initialValue": "3", "askAtStart": true}""");
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("\"Lives\" takes any number"));
        var limited = Check("""{"id": 1, "name": "Lives", "type": 0, "scope": 0, "initialValue": "3", "askAtStart": true, "min": 1, "max": 5}""");
        Assert.DoesNotContain(limited, c => c.Message.Contains("takes any number"));
    }

    [Fact]
    public void A_rule_changing_an_option_gets_a_tip()
    {
        var checks = Check("""{"id": 1, "name": "Lives", "type": 0, "scope": 0, "initialValue": "3", "askAtStart": true, "min": 1, "max": 5}""",
            """{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "-1"}]}""");
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("changes option \"Lives\""));
    }

    [Fact]
    public void Every_player_answers_only_a_per_player_variable()
    {
        var checks = Check("""{"id": 1, "name": "Colour", "type": 1, "scope": 0, "initialValue": "false"}""",
            """{"id": 15, "parameters": [{"id": 12, "value": "1"}, {"id": 29, "value": "every"}]}""");
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("every player can answer only"));
    }

    [Fact]
    public void Ask_cannot_ask_a_player_list()
    {
        var checks = Check("""{"id": 1, "name": "Order", "type": 4, "scope": 0, "initialValue": "-1,-2"}""",
            """{"id": 15, "parameters": [{"id": 12, "value": "1"}, {"id": 16, "value": "South"}]}""");
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("can't use \"Order\""));
    }
}

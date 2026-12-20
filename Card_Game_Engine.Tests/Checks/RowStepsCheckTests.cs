using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>v0.53: same-named choices of one Choice variable, and a player's variable changed for everyone once per row.</summary>
public class RowStepsCheckTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static List<GameCheck> Check(string options, string rule) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [{"id": 1, "name": "Mode", "type": 2, "scope": 0, "options": [{{options}}]},
                        {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "tables": [{"id": 1, "name": "Seats", "key": "Player",
                      "columns": [{"name": "Player", "type": "player"}],
                      "rows": [{"id": 1, "Player": "Red"}, {"id": 2, "Player": "Blue"}]}],
          "rules": [{{rule}}]
        }
        """, Json)!);

    private static string Add(string players) =>
        $$"""{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}{{players}}]}""";

    [Fact]
    public void Two_choices_with_one_name_are_an_error()
    {
        var said = Assert.Single(Check("""{"id": 1, "name": "Place"}, {"id": 2, "name": " place "}""", ""), c => c.Message.Contains("choices are called"));
        Assert.Equal(CheckSeverityEnum.Error, said.Severity);
        Assert.Contains("\"Mode\"", said.Message);
        Assert.DoesNotContain(Check("""{"id": 1, "name": "Place"}, {"id": 2, "name": "Move"}""", ""), c => c.Message.Contains("choices are called"));
    }

    private static List<GameCheck> Said(string each, string players) =>
        Check("", $$"""{"description": "Pay", "triggers": [{"id": 0, "parameters": []}], {{each}}, "actions": [{{Add(players)}}]}""")
            .Where(c => c.Message.Contains("left empty inside")).ToList();

    [Fact]
    public void A_player_variable_for_everyone_inside_a_for_each_row_rule_is_a_warning_naming_the_row()
    {
        var said = Assert.Single(Said("\"each\": \"Seats\", \"as\": \"seat\"", ""));
        Assert.Equal(CheckSeverityEnum.Warning, said.Severity);
        Assert.Contains("seat.Player", said.Message);
        Assert.Contains("Rule 1 (Pay)", said.Message);
        // set to the row's player: nothing to say
        Assert.Empty(Said("\"each\": \"Seats\", \"as\": \"seat\"", """, {"id": 10, "value": "seat.Player"}"""));
        // not a for each rule at all
        Assert.Empty(Said("\"x\": 0", ""));
    }
}

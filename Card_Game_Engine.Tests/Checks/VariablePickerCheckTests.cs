using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The checker flags a variable action pointed at a variable type it can't change.</summary>
public class VariablePickerCheckTests
{
    [Fact]
    public void Advance_on_a_yes_no_variable_is_an_error()
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>("""
            {
              "width": 1, "height": 1, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "variables": [{"id": 1, "name": "Broken", "type": 1, "scope": 0, "initialValue": "false"}],
              "rules": [{"triggers": [{"id": 0, "parameters": []}],
                         "actions": [{"id": 8, "parameters": [{"id": 12, "value": "1"}]}], "rules": []}]
            }
            """, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var checks = GameChecker.Check(game);
        Assert.Contains(checks, c => c.Message.Contains("can't use \"Broken\" (a Yes/No variable)"));
    }
}

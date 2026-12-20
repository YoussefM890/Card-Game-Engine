using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.53 (PO: "if it is for sure that it creates a loop it has to be an error, if not a warning with mark as safe"): a
/// loop nothing along the way can stop is tried by the engine itself. A loop it runs into is an Error; a chain that ends
/// at every value tried says nothing; what it can't try stays a Warning the person may mark as safe.
/// </summary>
public class LoopTrialTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static List<GameCheck> Check(string trigger, string steps, string? safe = null) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [
            {"id": 2, "name": "Phase", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "Place"}, {"id": 2, "name": "Attack_1"}, {"id": 3, "name": "Attack_2"}]},
            {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "rules": [{"description": "Strike", "triggers": [{{trigger}}], "actions": [{{steps}}]}],
          "safeChecks": [{{safe ?? ""}}]
        }
        """, Json)!).Where(c => c.Message.Contains("keep starting") || c.Message.Contains("forever")).ToList();

    private const string Advance = """{"id": 8, "parameters": [{"id": 12, "value": "2"}]}""";

    [Fact]
    public void A_loop_the_engine_runs_into_is_an_error()
    {
        // Whenever Phase changes it moves on again: Attack_1 -> Attack_2 -> Place -> ... (Place is where it starts: no change)
        var check = Assert.Single(Check("""{"id": 7, "parameters": [{"id": 19, "value": "2"}, {"id": 11, "value": "2"}]}""", Advance));
        Assert.Equal(CheckSeverityEnum.Error, check.Severity);
        Assert.False(check.Markable);
        Assert.StartsWith("As soon as Phase is Attack_1, Rule 1 (Strike) starts itself forever (the engine tried it", check.Message);
    }

    [Fact]
    public void A_chain_that_ends_at_every_value_is_not_said()
    {
        // Waits for Attack_1 and moves on to Attack_2: once, then nothing waits for it
        Assert.Empty(Check("""{"id": 7, "parameters": [{"id": 19, "value": "2"}, {"id": 7, "value": "Attack_1"}]}""", Advance));
    }

    [Fact]
    public void Another_rules_loop_is_not_blamed_on_this_one()
    {
        // Rule 2 counts Total up whenever it changes, and the game starts by setting it: the start loops in rule 2, which
        // says nothing about rule 1's own chain (rule 1 keeps the guess, rule 2 its own warning)
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
              "variables": [
                {"id": 2, "name": "Phase", "type": 2, "scope": 0, "initialValue": "1",
                 "options": [{"id": 1, "name": "Place"}, {"id": 2, "name": "Attack_1"}, {"id": 3, "name": "Attack_2"}]},
                {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"}
              ],
              "rules": [
                {"description": "Strike", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "2"}, {"id": 11, "value": "2"}]}],
                 "actions": [{"id": 8, "parameters": [{"id": 12, "value": "2"}]}]},
                {"description": "Spin", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "4"}, {"id": 11, "value": "2"}]}],
                 "actions": [{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}]},
                {"description": "Start", "triggers": [{"id": 0, "parameters": []}],
                 "actions": [{"id": 6, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}]}
              ]
            }
            """, Json)!);
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Rule 1 (Strike)"));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.StartsWith("Rule 1 (Strike) can keep starting itself"));
    }

    [Fact]
    public void What_the_engine_cant_try_stays_a_warning_that_can_be_marked_safe()
    {
        // A number the rule counts up on every change: the engine tries only choices and yes/no
        const string trigger = """{"id": 7, "parameters": [{"id": 19, "value": "4"}, {"id": 11, "value": "2"}]}""";
        const string add = """{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}""";
        var check = Assert.Single(Check(trigger, add));
        Assert.Equal(CheckSeverityEnum.Warning, check.Severity);
        Assert.True(check.Markable);
        Assert.False(check.Safe);

        var marked = Assert.Single(Check(trigger, add, JsonSerializer.Serialize(check.Message)));
        Assert.True(marked.Safe);
    }
}

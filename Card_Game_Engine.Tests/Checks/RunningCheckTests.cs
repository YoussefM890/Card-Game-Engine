using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The checks for the rule-order mistakes of the Haiku and Sonnet runs (v0.31), found before playing.</summary>
public class RunningCheckTests
{
    private static List<GameCheck> Check(string json) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    // Phase (choice: Setup, Play) starts as Setup; Count (number) starts at 0; Leader (player) starts empty.
    private const string Game = """
        "width": 3, "height": 1, "modules": ["variables"],
        "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
        "variables": [
          {"id": 1, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Setup",
           "options": [{"id": 1, "name": "Setup"}, {"id": 2, "name": "Play"}]},
          {"id": 2, "name": "Count", "type": 0, "scope": 0, "initialValue": "0"},
          {"id": 3, "name": "Leader", "type": 3, "scope": 0, "initialValue": ""}],
        """;

    private static string Set(int variable, string value) =>
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}]}""";

    private static string When(string condition) =>
        $$"""[{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}]}]""";

    private static string Rule(string triggers, string actions = "", string inner = "") =>
        $$"""{"triggers": {{triggers}}, "actions": [{{actions}}], "rules": [{{inner}}]}""";

    private const string GameStart = """[{"id": 0, "parameters": []}]""";
    private const string Button = """[{"id": -1, "parameters": []}]""";

    [Fact]
    public void Game_Start_setting_the_starting_value_that_a_condition_waits_for_is_flagged()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(1, "Setup"))}}, {{Rule(When("[Phase] = Setup"), Set(2, "5"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("already true before"));
    }

    [Fact]
    public void Game_Start_changing_the_value_is_fine()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(1, "Play"))}}, {{Rule(When("[Phase] = Play"), Set(2, "5"))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("already true before"));
    }

    [Fact]
    public void An_inner_rule_reading_what_its_rule_just_set_is_flagged()
    {
        var checks = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, """{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}""",
                Rule(When("[Count] = 4"), Set(1, "Setup")))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("Rule 1.1 checks Count"));
    }

    [Fact]
    public void An_inner_rule_waiting_for_a_sibling_result_is_flagged_but_either_or_branches_only_get_a_tip()
    {
        var waits = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, "",
                Rule(When("cards(0) > 0"), Set(3, "Seat 1")) + "," + Rule(When("[Leader] = Seat 1"), Set(2, "1")))}}]}
            """);
        Assert.Contains(waits, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("Rule 1.2 checks Leader"));

        var branches = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, "",
                Rule(When("cards(0) = 0"), Set(2, "3")) + "," + Rule(When("cards(0) > 0 and [Count] > 2"), Set(1, "Play")))}}]}
            """);
        Assert.DoesNotContain(branches, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("checks Count"));
        Assert.Contains(branches, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("1.2 (Count)"));
    }

    [Fact]
    public void Setting_a_variable_back_to_its_start_is_not_a_change_inner_rules_miss()
    {
        var checks = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, Set(2, "0"), Rule(When("[Count] = 0"), Set(1, "Play")))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("checks Count"));
    }

    [Fact]
    public void A_player_variable_set_to_something_that_is_not_a_player_is_flagged()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(3, "0") + "," + Set(3, "[Count]") + "," + Set(3, "Seat 2"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("\"0\" is not a player"));
        Assert.Contains(checks, c => c.Message.Contains("Count is not a player variable"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("Leader to Seat 2"));
    }
}

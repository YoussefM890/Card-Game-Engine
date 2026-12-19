using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>v0.52 (n-loop-warning): rules that can keep starting each other with nobody playing.</summary>
public class LoopCheckTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static List<GameCheck> Check(params string[] rules) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [
            {"id": 2, "name": "Phase", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 5, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "manualTriggers": [{"id": -9, "name": "Go", "visibleTo": [-1, -2]}],
          "rules": [{{string.Join(", ", rules)}}]
        }
        """, Json)!).Where(c => c.Message.Contains("keep starting")).ToList();

    private static string When(string condition) => $$"""[{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}]}]""";

    /// <summary>A Variable trigger with no comparison: every change of the variable.</summary>
    private static string Changes(int variable) => $$"""[{"id": 7, "parameters": [{"id": 19, "value": "{{variable}}"}]}]""";

    private static string Set(int variable, string value) =>
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}]}""";

    private static string Add(int variable, string value) =>
        $$"""{"id": 7, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}]}""";

    private static string Inner(string triggers, string items) =>
        "{\"rule\": {\"triggers\": " + triggers + ", \"actions\": [" + items + "]}}";

    private static string Rule(string description, string triggers, params string[] items) =>
        $$"""{"description": "{{description}}", "triggers": {{triggers}}, "actions": [{{string.Join(", ", items)}}]}""";

    [Fact]
    public void A_rule_changing_what_it_watches_on_every_change_starts_itself()
    {
        var check = Assert.Single(Check(Rule("Count up", Changes(2), Add(2, "1"))));
        Assert.Equal(CheckSeverityEnum.Warning, check.Severity);
        Assert.StartsWith("Rule 1 (Count up) can keep starting itself: it changes Phase", check.Message);
    }

    [Fact]
    public void Two_rules_that_set_what_the_other_waits_for_are_named_as_a_chain()
    {
        var check = Assert.Single(Check(
            Rule("Draw", When("game.Phase = 1"), Set(2, "2")),
            Rule("Play", When("game.Phase = 2"), Set(2, "1"))));
        Assert.Equal(CheckSeverityEnum.Warning, check.Severity);
        Assert.Contains("Rules 1 → 2 → 1 can keep starting each other: rule 1 changes Phase (watched by rule 2), rule 2 changes Phase (watched by rule 1)", check.Message);
    }

    [Theory]
    [InlineData("game.Phase = 3")] // rule 1 never sets 3
    [InlineData("game.Phase <> 2")] // rule 1 only sets 2
    [InlineData("game.Phase = 2 and game.Seen = 5")] // waits for Seen, which only the button changes
    public void A_chain_that_waits_for_another_value_or_a_player_is_no_loop(string condition)
    {
        Assert.Empty(Check(
            Rule("Draw", When("game.Phase = 1"), Set(2, "2")),
            Rule("Play", When(condition), Set(2, "1")),
            Rule("Button", """[{"id": -9, "parameters": []}]""", Add(5, "1"))));
    }

    [Fact]
    public void A_condition_that_turns_true_again_needs_two_changes()
    {
        // One change can only keep it true or make it false
        Assert.Empty(Check(Rule("Once", When("game.Phase = 1"), Add(2, "1"))));
        // Two can make it false, then true again
        Assert.Single(Check(Rule("Twice", When("game.Phase = 1"), Set(2, "2"), Set(2, "1"))));
    }

    [Fact]
    public void A_chain_with_a_condition_along_it_is_a_tip_naming_it()
    {
        var check = Assert.Single(Check(
            Rule("The dealer looks", When("game.Phase = 1"), Inner(When("game.Total < 17"), Add(4, "3") + ", " + Set(2, "2"))),
            Rule("The dealer draws", When("game.Phase = 2"), Set(2, "1"))));
        Assert.Equal(CheckSeverityEnum.Tip, check.Severity);
        Assert.Contains("It goes round while \"game.Total < 17\" holds", check.Message);
    }

    [Fact]
    public void A_stopped_chain_names_the_rules_that_kept_starting_each_other()
    {
        var game = new TestGame($$"""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Red"}],
              "variables": [{"id": 2, "name": "Phase", "type": 0, "scope": 0, "initialValue": "0"}],
              "rules": [
                {{Rule("Start", """[{"id": 0, "parameters": []}]""", Set(2, "1"))}},
                {{Rule("Draw", When("game.Phase = 1"), Set(2, "2"))}},
                {{Rule("Play", When("game.Phase = 2"), Set(2, "1"))}}
              ]
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);

        var problem = Assert.Single(game.Room.PendingProblems);
        Assert.Contains("Rule 2 \"Draw\" and Rule 3 \"Play\" keep starting each other", problem);
    }
}

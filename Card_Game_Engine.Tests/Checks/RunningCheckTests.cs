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
            "rules": [{{Rule(GameStart, Set(1, "Setup"))}}, {{Rule(When("game.Phase = Setup"), Set(2, "5"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("already true before"));
    }

    [Fact]
    public void Game_Start_changing_the_value_is_fine()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(1, "Play"))}}, {{Rule(When("game.Phase = Play"), Set(2, "5"))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("already true before"));
    }

    // v0.50: "Phase = Setup, On change" while Phase starts as Setup never fires at the start (a starting value is no change)
    private static string VariableIs(int variable, string value, int behaviour) =>
        $$"""[{"id": 7, "parameters": [{"id": 19, "value": "{{variable}}"}, {"id": 7, "value": "{{value}}"}, {"id": 11, "value": "{{behaviour}}"}]}]""";

    [Fact]
    public void An_on_change_trigger_waiting_for_the_starting_value_gets_a_tip()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(VariableIs(1, "Setup", 0), Set(2, "5"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("starts as Setup")
                                                                       && c.Message.Contains("set it at Game Start"));
    }

    [Fact]
    public void The_starting_value_tip_stays_quiet_for_other_values_after_every_action_and_when_Game_Start_sets_it()
    {
        Assert.DoesNotContain(Check("{" + Game + $$"""
            "rules": [{{Rule(VariableIs(1, "Play", 0), Set(2, "5"))}}]}
            """), c => c.Message.Contains("starts as"));
        Assert.DoesNotContain(Check("{" + Game + $$"""
            "rules": [{{Rule(VariableIs(1, "Setup", 1), Set(2, "5"))}}]}
            """), c => c.Message.Contains("starts as"));
        Assert.DoesNotContain(Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(1, "Play"))}}, {{Rule(VariableIs(1, "Setup", 0), Set(2, "5"))}}]}
            """), c => c.Message.Contains("starts as"));
    }

    // v0.46 (Opus, Old Maid "Offer"): "the player takes the offered card" written inside "the offer is placed"
    private const string Moved = """[{"id": 1, "parameters": [{"id": 1, "value": "1"}, {"id": 2, "value": "2"}]}]""";

    [Fact]
    public void An_inner_rule_waiting_for_a_later_card_move_under_a_button_is_an_error()
    {
        var checks = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Offer", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, Set(1, "Play"), Rule(Moved, Set(2, "1")))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Rule 1.1 waits for a card move"));
    }

    [Fact]
    public void An_inner_card_move_under_a_rule_a_move_can_start_is_fine()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(Moved, Set(1, "Play"), Rule(Moved, Set(2, "1")))}}, {{Rule(When("game.Phase = Play"), "", Rule(Moved, Set(2, "2")))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("waits for a card move"));
    }

    [Fact]
    public void An_unreadable_formula_says_which_choice_is_missing_or_how_to_name_a_variable_inside_another()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(When("game.Phase = Find Target and game.Count = 1"), Set(2, "2"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("\"Find Target\" is not one of Phase's choices (Setup, Play)"));
    }

    // v0.46 (Opus, Old Maid "Offer"): "Set Target to game.Turn, then Advance Target" while a rule waits for Target = Turn
    [Fact]
    public void Copying_a_variable_then_changing_it_while_a_rule_waits_for_them_equal_is_warned_unless_it_finishes_first()
    {
        string Next(bool finishFirst) => $$"""
            {"description": "Next", "finishFirst": {{(finishFirst ? "true" : "false")}}, "triggers": {{Button}}, "actions": [
              {{Set(4, "game.Turn")}}, {"id": 8, "parameters": [{"id": 12, "value": "4"}]}], "rules": []}
            """;
        string Game2(bool finishFirst, string waitsFor) => "{" + Game.Replace("\"initialValue\": \"\"}],",
            "\"initialValue\": \"\"}, {\"id\": 4, \"name\": \"Target\", \"type\": 3, \"scope\": 0, \"initialValue\": \"\"}, " +
            "{\"id\": 5, \"name\": \"Turn\", \"type\": 3, \"scope\": 0, \"initialValue\": \"\"}],") + $$"""
            "manualTriggers": [{"id": -1, "name": "Next", "visibleTo": [-1, -2]}],
            "rules": [{{Next(finishFirst)}}, {{Rule(When(waitsFor), Set(1, "Play"))}}]}
            """;
        Assert.Contains(Check(Game2(false, "game.Target = game.Turn")), c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("for a moment game.Target = game.Turn"));
        Assert.DoesNotContain(Check(Game2(true, "game.Target = game.Turn")), c => c.Message.Contains("for a moment"));
        Assert.DoesNotContain(Check(Game2(false, "game.Target = Seat 1")), c => c.Message.Contains("for a moment"));
    }

    // v0.46 (Opus, Old Maid "Offer", round 2): two rules on one phase; the lower one reads what the upper one changes
    [Fact]
    public void Two_rules_on_one_phase_where_the_lower_reads_what_the_upper_changes_are_warned()
    {
        string Game2(string lower) => "{" + Game + $$"""
            "rules": [{{Rule(When("game.Phase = Play"), Set(2, "4"))}}, {{Rule(When(lower), Set(3, "Seat 1"))}}]}
            """;
        Assert.Contains(Check(Game2("game.Phase = Play and game.Count = 4")), c => c.Severity == CheckSeverityEnum.Tip
            && c.Message.Contains("Rule 2 reads Count when game.Phase = Play starts") && c.Message.Contains("sees the old Count"));
        Assert.DoesNotContain(Check(Game2("game.Phase = Play and game.Leader = Seat 1")), c => c.Message.Contains("at the same moment as rule"));
        Assert.DoesNotContain(Check(Game2("game.Phase = Setup and game.Count = 4")), c => c.Message.Contains("at the same moment as rule"));
    }

    [Fact]
    public void Comparing_a_rank_with_a_count_of_ranks_is_warned()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(When("cell(16).top.Rank = rank(16, cell(16).top.Rank)"), Set(2, "2"))}}, {{Rule(When("rank(16, cell(16).top.Rank) = 2"), Set(2, "3"))}}]}
            """);
        Assert.Single(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("give how many cards match"));
    }


    // ChatGPT's Old Maid (v0.46): a condition reading the hand of the player in Turn, stepping Turn, was warned as a
    // loop: the checker saw Turn only by its own name, not as whose value is read (today game.Leader.Score).
    [Theory]
    [InlineData("game.Leader.Score = 0", 3, false)]
    [InlineData("game.Leader.Score = 0", 2, true)]
    public void A_continuous_condition_reading_through_a_player_variable_can_be_changed_by_it(string condition, int setsVariable, bool warned)
    {
        var continuous = $$"""[{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}, {"id": 11, "value": "1"}]}]""";
        var checks = Check($$"""
            {"width": 1, "height": 1, "modules": ["variables"],
             "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
             "variables": [
               {"id": 2, "name": "Count", "type": 0, "scope": 0, "initialValue": "0"},
               {"id": 3, "name": "Leader", "type": 3, "scope": 0, "initialValue": "Seat 1"},
               {"id": 4, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
             "startingDeck": [],
             "rules": [{{Rule(continuous, Set(setsVariable, setsVariable == 3 ? "Seat 2" : "1"))}}]}
            """);
        Assert.Equal(warned, checks.Any(c => c.Message.Contains("keeps firing itself")));
    }

    [Theory]
    [InlineData("-1,-2", false)]
    [InlineData("Seat 2, Seat 1", false)]
    [InlineData("game.Who, -1", false)]
    [InlineData("game.Nobody, -1", true)]
    public void A_player_list_is_set_with_ids_names_or_variables_each_checked_alone(string value, bool error)
    {
        var checks = Check($$"""
            {"width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
             "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
             "variables": [{"id": 1, "name": "Order", "type": 4, "scope": 0, "initialValue": "-1,-2"},
                           {"id": 2, "name": "Who", "type": 3, "scope": 0, "initialValue": "-2"}],
             "startingDeck": [],
             "rules": [{"triggers": [{"id": 0, "parameters": []}], "actions": [
               {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "{{value}}"}]}]}]}
            """);
        Assert.Equal(error, checks.Any(c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Rule 1")));
    }

    [Fact]
    public void A_one_word_choice_the_variable_does_not_have_is_an_error()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(When("game.Phase = Playing"), Set(2, "2"))}}, {{Rule(When("game.Phase = Play"), Set(2, "3"))}}]}
            """);
        Assert.Single(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("\"Playing\" is not one of Phase's choices"));
    }

    [Fact]
    public void An_inner_rule_reading_what_a_step_above_it_set_is_fine()
    {
        // v0.52: an inner rule is checked when the list reaches it, so it sees the steps above it: nothing to say
        var checks = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, """{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}""",
                Rule(When("game.Count = 4"), Set(1, "Setup")))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("checks Count") || c.Message.Contains("check Count"));
    }

    [Fact]
    public void Either_or_inner_rules_without_otherwise_get_a_tip()
    {
        // Under 17: draw (Count goes up); 17 or more: stand. Both read Count and the first changes it
        const string draw = """{"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Count < 17"}]}], "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "9"}]}], "rules": []}""";
        const string stand = """{"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Count >= 17"}]}], "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "Play"}]}], "rules": []}""";
        var tip = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, "", draw + "," + stand)}}]}
            """);
        Assert.Contains(tip, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("1.1 and 1.2 both check Count") &&
                                  c.Message.Contains("\"Otherwise\""));

        var otherwise = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, "", draw + "," + stand.Replace("{\"triggers\"", "{\"otherwise\": true, \"triggers\""))}}]}
            """);
        Assert.DoesNotContain(otherwise, c => c.Message.Contains("both check Count"));
    }

    [Fact]
    public void Setting_a_variable_back_to_its_start_is_not_a_change_inner_rules_miss()
    {
        var checks = Check("{" + Game + $$"""
            "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2]}],
            "rules": [{{Rule(Button, Set(2, "0"), Rule(When("game.Count = 0"), Set(1, "Play")))}}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("checks Count"));
    }

    [Fact]
    public void A_player_variable_set_to_something_that_is_not_a_player_is_flagged()
    {
        var checks = Check("{" + Game + $$"""
            "rules": [{{Rule(GameStart, Set(3, "0") + "," + Set(3, "game.Count") + "," + Set(3, "Seat 2"))}}]}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("\"0\" is not a player"));
        Assert.Contains(checks, c => c.Message.Contains("Count is not a player variable"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("Leader to Seat 2"));
    }
}

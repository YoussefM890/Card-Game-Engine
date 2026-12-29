using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// A broken action or condition must never crash the room (v0.30, Haiku gauntlet): it is skipped, the host is told,
/// and the game checker reports it before anyone plays.
/// </summary>
public class BrokenRuleTests
{
    // Cell 0: the deck, cell 1: a pile. Game Start runs a Move Cards with no target, then one that works.
    private const string NoTarget = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "rules": [{"description": "Deal", "triggers": [{"id": 0, "parameters": []}], "actions": [
            {"id": 2, "parameters": [{"id": 1, "value": "0"}]},
            {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}]
        }
        """;

    [Fact]
    public void A_move_with_no_target_is_skipped_and_reported()
    {
        var game = new TestGame(NoTarget);
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Single(game.Room.Grid[1].Cards); // the next action still ran
        var problem = Assert.Single(game.Room.PendingProblems);
        Assert.Contains("Deal", problem);
        Assert.Contains("Move Cards", problem);
    }

    [Fact]
    public void A_move_with_no_target_is_an_error_in_the_checker()
    {
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(NoTarget,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("needs \"To Position\""));
    }

    [Fact]
    public void Several_cells_in_a_one_cell_setting_is_an_error_in_the_checker()
    {
        var json = NoTarget.Replace("""{"id": 2, "value": "1"}""", """{"id": 2, "value": "0,1"}""");
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("takes one cell")
                                     && c.Message.Contains("To Positions"));
    }

    [Fact]
    public void A_move_off_the_board_is_skipped_and_reported()
    {
        var game = new TestGame(NoTarget.Replace("""{"id": 1, "value": "0"}]}""", """{"id": 1, "value": "0"}, {"id": 8, "value": "1,9"}]}"""));
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Contains(game.Room.PendingProblems, p => p.Contains("Move Cards"));
    }

    private static TestGame ConditionGame(string condition) => new($$"""
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "Phase", "type": 0, "scope": 0, "initialValue": "0"}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "rules": [
            {"triggers": [{"id": 0, "parameters": []}], "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
            {"description": "Score", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}, {"id": 11, "value": "1"}]}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}]
        }
        """);

    [Fact]
    public void A_condition_over_a_variable_and_a_cell_starts_its_rule()
    {
        var game = ConditionGame("game.Phase = 1 and cards(1) = 0");
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Single(game.Room.Grid[1].Cards);
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void A_formula_that_gives_no_true_or_false_is_reported_not_thrown()
    {
        var game = ConditionGame("{not a condition}");
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Empty(game.Room.Grid[1].Cards);
        Assert.Contains(game.Room.PendingProblems, p => p.Contains("A rule's condition") && p.Contains("not a condition"));
    }
}

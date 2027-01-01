using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.51: a rule knows what started it. Card Moved gives moved (the cards that moved); a Variable trigger on a
/// player's or a side's variable gives changed (whose value changed), and "Whenever it changes" needs no comparison.
/// </summary>
public class WhatHappenedTests
{
    // 3 x 1: the deck 0, the pile 1, a spare cell 2. Two Hearts and a Spade.
    private static string Game(string rules) => $$"""
        {
          "width": 3, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 2, "name": "Hearts_Seen", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 3, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 4, "name": "Changes", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 5, "name": "Who", "type": 3, "scope": 0, "initialValue": ""},
            {"id": 6, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"},
            {"id": 7, "name": "Inner_Hearts", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 9, "suit": 1}, {"value": 3, "suit": 4}],
          "rules": [{{rules}}]
        }
        """;

    private const string CountMoved = """
        {"description": "Count what lands on the pile",
         "triggers": [{"id": 1, "parameters": [{"id": 2, "value": "1"}, {"id": 0, "value": "0"}]}],
         "actions": [
           {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "count(moved)"}]},
           {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "count(moved.where(c => c.Suit = Hearts))"}]}
         ],
         "rules": [
           {"description": "A Heart came first",
            "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "moved.first.Suit = Hearts or moved.first.Suit = Spades"}]}],
            "actions": [{"id": 6, "parameters": [{"id": 12, "value": "7"}, {"id": 9, "value": "1"}]}], "rules": []}
         ]}
        """;

    private static string ScoreWatched(string behaviour = "2", string comparison = "") => $$"""
        {"description": "Score changed",
         "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "3"}, {"id": 11, "value": "{{behaviour}}"}{{comparison}}]}],
         "actions": [
           {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]},
           {"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "changed"}]}
         ], "rules": []}
        """;

    private static void Move(TestGame game, int from, int to, int count) =>
        game.Room.RuleService.ProcessActions(new List<Action>
        {
            new() { Id = 2, Parameters = new() { new() { Id = 1, Value = from.ToString() }, new() { Id = 2, Value = to.ToString() }, new() { Id = 0, Value = count.ToString() } } },
        });

    /// <summary>Set Variable Score to a value, for the players named (none: everyone).</summary>
    private static void SetScore(TestGame game, string value, string? players = null)
    {
        var parameters = new List<Parameter> { new() { Id = 12, Value = "3" }, new() { Id = 9, Value = value } };
        if (players != null) parameters.Add(new() { Id = 10, Value = players });
        game.Room.RuleService.ProcessActions(new List<Action> { new() { Id = 6, Parameters = parameters } });
    }

    private static List<GameCheck> Check(string rules) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(Game(rules), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    [Fact]
    public void Moved_is_the_cards_that_moved_in_a_Card_Moved_rule()
    {
        var game = new TestGame(Game(CountMoved));
        Move(game, 0, 1, 2);
        Assert.Equal("2", game.Shown("Seen"));
        var hearts = game.Room.Grid[1].Cards.Count(c => c.Suit == 1);
        Assert.Equal(hearts.ToString(), game.Shown("Hearts_Seen"));
    }

    [Fact]
    public void An_inner_rule_reads_the_moved_cards_of_its_rule()
    {
        var game = new TestGame(Game(CountMoved));
        Move(game, 0, 1, 1);
        Assert.Equal("1", game.Shown("Inner_Hearts"));
    }

    [Fact]
    public void Moved_outside_a_Card_Moved_rule_is_said_by_the_checker()
    {
        var checks = Check("""
            {"description": "Wrong place",
             "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Round = 2"}]}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "count(moved)"}]}], "rules": []}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("\"moved\" is the cards that moved"));
        Assert.DoesNotContain(Check(CountMoved), c => c.Message.Contains("\"moved\""));
    }

    [Fact]
    public void Whenever_it_changes_runs_once_for_each_player_whose_value_changed()
    {
        var game = new TestGame(Game(ScoreWatched()));
        SetScore(game, "5");
        Assert.Equal("2", game.Shown("Changes"));
        SetScore(game, "5"); // the same value again is no change
        Assert.Equal("2", game.Shown("Changes"));
    }

    [Fact]
    public void Changed_is_the_player_whose_value_changed()
    {
        var game = new TestGame(Game(ScoreWatched()));
        SetScore(game, "3", "North");
        Assert.Equal("1", game.Shown("Changes"));
        Assert.Equal("North", game.Shown("Who"));
    }

    [Fact]
    public void On_change_with_a_comparison_gives_changed_too()
    {
        var game = new TestGame(Game(ScoreWatched("0", """, {"id": 6, "value": "2"}""")));
        SetScore(game, "1", "South");
        Assert.Equal("0", game.Shown("Changes"));
        SetScore(game, "4", "South");
        Assert.Equal("1", game.Shown("Changes"));
        Assert.Equal("South", game.Shown("Who"));
    }

    /// <summary>v0.63: the builder puts Equal To there when the trigger is picked: left empty it is no 0.</summary>
    [Fact]
    public void An_empty_comparison_is_none()
    {
        var game = new TestGame(Game(ScoreWatched("0", """, {"id": 7, "value": ""}""")));
        SetScore(game, "3", "South");
        SetScore(game, "0", "South");
        Assert.Equal("0", game.Shown("Changes"));
        game = new TestGame(Game(ScoreWatched("0", """, {"id": 7, "value": ""}, {"id": 6, "value": "2"}""")));
        SetScore(game, "3", "South");
        Assert.Equal("1", game.Shown("Changes"));
    }

    [Fact]
    public void For_players_may_be_worked_out()
    {
        var watched = ScoreWatched().Replace("""{"id": 11, "value": "2"}""", """{"id": 11, "value": "2"}, {"id": 17, "value": "game.Who"}""");
        var game = new TestGame(Game(watched));
        game.Set("Who", "North");
        SetScore(game, "7", "South");
        Assert.Equal("0", game.Shown("Changes"));
        SetScore(game, "7", "North");
        Assert.Equal("1", game.Shown("Changes"));
    }

    [Fact]
    public void A_rule_that_changes_what_it_watches_is_stopped_and_named()
    {
        var game = new TestGame(Game("""
            {"description": "Keeps adding",
             "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "3"}, {"id": 11, "value": "2"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "1"}, {"id": 10, "value": "changed"}]}],
             "rules": []}
            """));
        SetScore(game, "1", "South");
        Assert.Contains(game.Room.PendingMessages, m => m.Text.Contains("\"Keeps adding\""));
    }

    [Fact]
    public void The_checker_says_what_the_Variable_trigger_needs()
    {
        Assert.Contains(Check(ScoreWatched("2", """, {"id": 7, "value": "3"}""")),
            c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("its comparison is not used"));
        Assert.Contains(Check(ScoreWatched("0")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("has no comparison, so it never fires"));
        Assert.DoesNotContain(Check(ScoreWatched()), c => c.Message.Contains("comparison") || c.Message.Contains("\"changed\""));
    }

    [Fact]
    public void Changed_on_a_game_variable_is_said_by_the_checker()
    {
        var checks = Check("""
            {"description": "Round changed",
             "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "6"}, {"id": 11, "value": "2"}]}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "changed"}]}], "rules": []}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("\"changed\" is the player, side or card"));
    }
}

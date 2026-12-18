using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// The Ask action (v0.41): the rules stop at a question, the asked players answer, and the rules carry on with the
/// next action. Answers are checked; bots answer at once with the default; Undo takes the question back.
/// </summary>
public class AskTests
{
    // "Wild" asks game.Turn (South) for the Colour, then counts; "Bid" asks every player for their own Bid (0-3).
    private static TestGame NewGame(string colourDefault = "") => new("""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"], "allowUndo": true,
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 2, "name": "Colour", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}, {"id": 3, "name": "Green"}]},
            {"id": 3, "name": "Count", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 4, "name": "Bid", "type": 0, "scope": 1, "initialValue": "0", "min": 0, "max": 3},
            {"id": 5, "name": "Blue_picks", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "startingDeck": [{"value": 5, "suit": 1}],
          "manualTriggers": [
            {"id": -1, "name": "Wild", "visibleTo": [-1, -2]},
            {"id": -2, "name": "Bid", "visibleTo": [-1, -2]}],
          "rules": [
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 15, "parameters": [{"id": 12, "value": "2"}, {"id": 16, "value": "game.Turn"},
                                         {"id": 27, "value": "Choose a colour"}DEFAULT]},
               {"id": 7, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "1"}]}
             ], "rules": []},
            {"triggers": [{"id": -2, "parameters": []}],
             "actions": [
               {"id": 15, "parameters": [{"id": 12, "value": "4"}, {"id": 29, "value": "every"}]},
               {"id": 7, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "1"}]}
             ], "rules": []},
            {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Colour = Blue"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}], "rules": []}
          ]
        }
        """.Replace("DEFAULT", colourDefault == "" ? "" : $$""", {"id": 28, "value": "{{colourDefault}}"}"""));

    private static TestGame Started(string colourDefault = "")
    {
        var game = NewGame(colourDefault);
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    [Fact]
    public void The_rules_wait_for_the_answer_and_then_carry_on()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.True(game.Room.IsAsking);
        Assert.Equal("0", game.Shown("Count"));
        Assert.Equal(new[] { -1 }, game.Room.RuleService.Asking!.Waiting);
        Assert.Equal("Choose a colour", game.Room.RuleService.Asking.Text);
        // Nobody plays meanwhile
        Assert.False(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[0], -1));

        Assert.Null(game.Room.RuleService.Answer(-1, "Blue"));
        Assert.False(game.Room.IsAsking);
        Assert.Equal("Blue", game.Shown("Colour"));
        Assert.Equal("1", game.Shown("Count"));
        // The answer is a change like any other: rules that react to it run
        Assert.Equal("1", game.Shown("Blue_picks"));
    }

    [Fact]
    public void Only_the_asked_player_answers_and_only_with_an_allowed_value()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.NotNull(game.Room.RuleService.Answer(-2, "Blue"));
        Assert.NotNull(game.Room.RuleService.Answer(-1, "Purple"));
        Assert.True(game.Room.IsAsking);
        Assert.Equal("Red", game.Shown("Colour"));
    }

    [Fact]
    public void Every_player_answers_their_own_value_and_the_rules_wait_for_the_last()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-2);
        Assert.Equal(new[] { -1, -2 }, game.Room.RuleService.Asking!.Waiting);
        Assert.NotNull(game.Room.RuleService.Answer(-1, "4")); // out of 0-3
        Assert.Null(game.Room.RuleService.Answer(-1, "2"));
        Assert.True(game.Room.IsAsking);
        Assert.Equal("0", game.Shown("Count"));
        Assert.Null(game.Room.RuleService.Answer(-2, "3"));
        Assert.False(game.Room.IsAsking);
        Assert.Equal("1", game.Shown("Count"));
        var bid = game.Var("Bid");
        Assert.Equal("2", game.Room.VariableValues.Get(bid.Id, -1));
        Assert.Equal("3", game.Room.VariableValues.Get(bid.Id, -2));
    }

    [Fact]
    public void A_bot_answers_at_once_with_the_default()
    {
        var game = NewGame("Green");
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.False(game.Room.IsAsking);
        Assert.Equal("Green", game.Shown("Colour"));
        Assert.Equal("1", game.Shown("Count"));
    }

    [Fact]
    public void The_default_is_shown_picked_for_the_asked_player()
    {
        var game = Started("game.Colour");
        game.Set("Colour", "Blue");
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal("2", game.Room.RuleService.Asking!.Defaults[-1]);
    }

    [Fact]
    public void A_bot_added_while_the_rules_wait_answers_too()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.True(game.Room.IsAsking);
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.RuleService.AnswerBots();
        Assert.False(game.Room.IsAsking);
        Assert.Equal("1", game.Shown("Count"));
    }

    [Fact]
    public void Undo_takes_the_question_back()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-1, "someone");
        Assert.True(game.Room.IsAsking);
        Assert.Null(game.Room.Undo("someone"));
        Assert.False(game.Room.IsAsking);
        Assert.Equal("0", game.Shown("Count"));
    }

    [Fact]
    public void The_debugger_cannot_step_past_a_question()
    {
        var game = Started();
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.False(game.Room.RuleService.Step());
        Assert.False(game.Room.RuleService.Continue());
        Assert.True(game.Room.IsAsking);
    }

    [Fact]
    public void A_question_for_a_variable_players_cannot_choose_is_a_problem_not_a_stop()
    {
        var game = new TestGame("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "South"}],
              "variables": [{"id": 1, "name": "Order", "type": 4, "scope": 0, "initialValue": "-1"}],
              "startingDeck": [{"value": 5, "suit": 1}],
              "manualTriggers": [{"id": -1, "name": "Go", "visibleTo": [-1]}],
              "rules": [{"triggers": [{"id": -1, "parameters": []}],
                         "actions": [{"id": 15, "parameters": [{"id": 12, "value": "1"}, {"id": 16, "value": "South"}]}],
                         "rules": []}]
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.False(game.Room.IsAsking);
        Assert.NotEmpty(game.Room.PendingProblems);
    }
}

namespace Card_Game_Engine.Tests.Rules;

/// <summary>End Game stops the game with a win card; Restart (Play again) rebuilds it from the saved game.</summary>
public class EndAndRestartTests
{
    private static TestGame NewGame() => new("""
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 0, "initialValue": "0"}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Score a point", "visibleTo": [-1]}],
          "rules": [
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]},
               {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}
             ], "rules": []},
            {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Score = 2"}]}],
             "actions": [{"id": 12, "parameters": [{"id": 18, "value": "Victory!"}, {"id": 9, "value": "You scored {game.Score}"}]}],
             "rules": []}
          ]
        }
        """);

    private static void Press(TestGame game) => game.Room.RuleService.FireTriggerIfFound(-1);

    [Fact]
    public void End_game_shows_the_win_card_and_stops_buttons()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        Press(game);
        Assert.True(game.Room.Ended);
        Assert.Equal("Victory!", game.Room.EndTitle);
        Assert.Equal("You scored 2", game.Room.EndText);
        Assert.False(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[0], -1));
    }

    [Fact]
    public void End_game_stops_the_rules_that_were_still_waiting()
    {
        // A third rule fires on the same change as the End Game rule and would run after it.
        var game = new TestGame("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 0, "initialValue": "0"}],
              "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 1}],
              "manualTriggers": [{"id": -1, "name": "Score a point", "visibleTo": [-1]}],
              "rules": [
                {"triggers": [{"id": -1, "parameters": []}],
                 "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
                {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Score = 1"}]}],
                 "actions": [{"id": 12, "parameters": [{"id": 18, "value": "Victory!"}, {"id": 9, "value": "Done"}]},
                             {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "50"}]}], "rules": []},
                {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Score = 1"}]}],
                 "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}
              ]
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        Assert.True(game.Room.Ended);
        Assert.Equal("1", game.Shown("Score")); // the action after End Game in the same rule didn't run
        Assert.Empty(game.Room.Grid[1].Cards); // nor the other rule the same change set off
    }

    [Fact]
    public void A_new_game_in_the_room_has_a_new_number_and_a_move_keeps_it()
    {
        var game = NewGame();
        int Number() => Card_Game_Engine.Services.GameBroadcaster.Build(game.Room, "someone").GameNumber;
        var first = Number();
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        Assert.Equal(first, Number());
        game.Room.Restart();
        Assert.Equal(first + 1, Number());
        game.Room.LoadGame(game.Room.SavedGame!); // back to the lobby, or another game in the room
        Assert.Equal(first + 2, Number());
    }

    [Fact]
    public void Restart_puts_board_and_variables_back_and_starts_again()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        Press(game);
        game.Room.Restart();
        Assert.False(game.Room.Ended);
        Assert.True(game.Room.Started);
        Assert.Equal("0", game.Shown("Score"));
        Assert.Equal(2, game.Room.Grid[0].Cards.Count);
        Assert.Empty(game.Room.Grid[1].Cards);
        Assert.True(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[0], -1));
    }

    [Fact]
    public void Restart_shows_the_cards_flying_back_to_the_starting_pile_without_running_rules()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        game.Room.PendingMotions.Clear();
        var piles = Enumerable.Range(0, game.Room.Grid.Count)
            .Where(i => i != 0 && game.Room.Grid[i].Cards.Count > 0).ToList();
        Assert.NotEmpty(piles);

        game.Room.SetUpAgain();

        // One move per pile back to the starting pile, all in one step; nothing else happened yet.
        var motions = game.Room.PendingMotions;
        Assert.Equal(piles, motions.Select(m => m.From).ToList());
        Assert.All(motions, m => Assert.Equal(0, m.To));
        Assert.Single(motions.Select(m => m.Step).Distinct());
        Assert.Equal(2, game.Room.Grid[0].Cards.Count);
        Assert.Equal("0", game.Shown("Score"));
        Assert.True(game.Room.Started);
    }
}

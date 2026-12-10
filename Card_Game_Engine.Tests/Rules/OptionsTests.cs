using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// Options asked at the start (v0.41): game variables marked askAtStart are chosen by the host in the lobby, and
/// the game starts with what was chosen. Values are checked; a variable without the mark can't be chosen.
/// </summary>
public class OptionsTests
{
    // Mode (Easy/Hard), Lives (1-5), Goal (8, 10 or 15), Ebb (yes/no), First (a seat), Score (not an option).
    private static TestGame NewGame() => new("""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Mode", "type": 2, "scope": 0, "initialValue": "1", "askAtStart": true,
             "options": [{"id": 1, "name": "Easy"}, {"id": 2, "name": "Hard"}]},
            {"id": 2, "name": "Lives", "type": 0, "scope": 0, "initialValue": "3", "askAtStart": true, "min": 1, "max": 5},
            {"id": 3, "name": "Goal", "type": 0, "scope": 0, "initialValue": "10", "askAtStart": true, "choices": [8, 10, 15]},
            {"id": 4, "name": "Ebb", "type": 1, "scope": 0, "initialValue": "false", "askAtStart": true},
            {"id": 5, "name": "First", "type": 3, "scope": 0, "initialValue": "-1", "askAtStart": true},
            {"id": 6, "name": "Score", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "startingDeck": [{"value": 5, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Score", "visibleTo": [-1, -2]}],
          "rules": [
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [{"id": 12, "parameters": [{"id": 18, "value": "Done"}, {"id": 9, "value": "Over"}]}], "rules": []}
          ]
        }
        """);

    private static void Start(TestGame game) => game.Room.RuleService.FireTriggerIfFound(0);

    [Fact]
    public void A_game_starts_with_the_chosen_options()
    {
        var game = NewGame();
        Assert.Null(game.Room.SetOption(1, "Hard"));
        Assert.Null(game.Room.SetOption(2, "5"));
        Assert.Null(game.Room.SetOption(3, "15"));
        Assert.Null(game.Room.SetOption(4, "yes"));
        Assert.Null(game.Room.SetOption(5, "North"));
        Start(game);
        Assert.Equal("Hard", game.Shown("Mode"));
        Assert.Equal("5", game.Shown("Lives"));
        Assert.Equal("15", game.Shown("Goal"));
        Assert.Equal("Yes", game.Shown("Ebb"));
        Assert.Equal("North", game.Shown("First"));
    }

    [Fact]
    public void The_lobby_shows_the_chosen_options_before_the_start()
    {
        var game = NewGame();
        Assert.Null(game.Room.SetOption(2, "5"));
        Assert.Equal("5", game.Shown("Lives")); // the Variables panel shows what the game starts with
    }

    [Fact]
    public void Untouched_options_start_at_their_defaults()
    {
        var game = NewGame();
        Start(game);
        Assert.Equal("Easy", game.Shown("Mode"));
        Assert.Equal("3", game.Shown("Lives"));
        Assert.Equal("10", game.Shown("Goal"));
    }

    [Fact]
    public void Play_again_keeps_the_chosen_options()
    {
        var game = NewGame();
        game.Room.SetOption(2, "1");
        Start(game);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.True(game.Room.Ended);
        game.Room.Restart();
        Assert.Equal("1", game.Shown("Lives"));
    }

    [Fact]
    public void A_value_that_is_not_allowed_is_refused_and_the_default_stays()
    {
        var game = NewGame();
        Assert.NotNull(game.Room.SetOption(2, "9"));
        Assert.NotNull(game.Room.SetOption(2, "0"));
        Assert.NotNull(game.Room.SetOption(3, "12"));
        Assert.NotNull(game.Room.SetOption(1, "Impossible"));
        Assert.NotNull(game.Room.SetOption(5, "West"));
        Start(game);
        Assert.Equal("3", game.Shown("Lives"));
        Assert.Equal("10", game.Shown("Goal"));
        Assert.Equal("Easy", game.Shown("Mode"));
    }

    [Fact]
    public void A_variable_without_the_mark_is_not_an_option()
    {
        var game = NewGame();
        Assert.NotNull(game.Room.SetOption(6, "7"));
        Assert.DoesNotContain(game.Room.OptionFields(), f => f.Name == "Score");
        Assert.Equal(5, game.Room.OptionFields().Count);
    }

    [Fact]
    public void Options_change_only_before_the_game_starts_or_after_it_ended()
    {
        var game = NewGame();
        Start(game);
        Assert.NotNull(game.Room.SetOption(2, "4"));
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Null(game.Room.SetOption(2, "4"));
    }

    [Fact]
    public void A_random_seat_is_one_of_the_seats()
    {
        var game = NewGame();
        Assert.Null(game.Room.SetOption(5, Asking.RandomSeat));
        Start(game);
        Assert.Contains(game.Shown("First"), new[] { "South", "North" });
    }

    [Fact]
    public void The_lobby_shows_each_option_with_its_widget()
    {
        var fields = NewGame().Room.OptionFields().ToDictionary(f => f.Name);
        Assert.Equal("choice", fields["Mode"].Kind);
        Assert.Equal("number", fields["Lives"].Kind);
        Assert.Equal((1, 5), (fields["Lives"].Min, fields["Lives"].Max));
        Assert.Equal(new[] { "8", "10", "15" }, fields["Goal"].Choices.Select(c => c.Value));
        Assert.Equal("yesno", fields["Ebb"].Kind);
        Assert.Contains(fields["First"].Choices, c => c.Label == "Random");
    }

    [Fact]
    public void Vary_the_options_draws_only_allowed_values()
    {
        var game = NewGame();
        var random = new Random(7);
        foreach (var def in game.Room.Variables.Where(Asking.IsOption))
        {
            for (var i = 0; i < 50; i++)
            {
                var value = Asking.RandomValue(def, game.Room.Players, random);
                Assert.NotNull(value);
                Assert.True(Asking.Allowed(def, value, game.Room.Players), $"{def.Name}: {value}");
            }
        }

        // A free number field (no list, no range) keeps its default: there is nothing sensible to draw
        Assert.Null(Asking.RandomValue(new VariableDefinition { Name = "Free", Type = VariableTypeEnum.Number },
            game.Room.Players, random));
    }
}

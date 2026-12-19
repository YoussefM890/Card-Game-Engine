using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// v0.51, the PO's notes 32 and 33: a cell answers how many cards lie there (row.Lane.count, as it answers top), and a
/// player answers who sits after and before (me.next: the other player of two), going round as Advance Variable does.
/// </summary>
public class SeatsAndPilesTests
{
    private static TestGame NewGame() => new("""
        {
          "width": 4, "height": 1, "startingPosition": 3,
          "modules": ["variables"],
          "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "East"}, {"id": 3, "role": "South"}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
                        {"id": 2, "name": "Pile", "type": 6, "scope": 0, "initialValue": "3"}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}],
          "rules": []
        }
        """);

    [Fact]
    public void A_cell_answers_how_many_cards_lie_there()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Equal(3, game.Eval("cell(3).count").AsNumber());
        Assert.Equal(3, game.Eval("game.Pile.count").AsNumber());
        Assert.Equal(0, game.Eval("cell(0).count").AsNumber());
        Assert.True(game.Eval("cell(3).count = cell(3).cards.count").AsBool());
    }

    [Theory]
    [InlineData("North.next", "2")]
    [InlineData("South.next", "1")]
    [InlineData("North.previous", "3")]
    [InlineData("North.next(2)", "3")]
    [InlineData("East.previous(4)", "1")]
    public void A_player_answers_who_sits_after_and_before(string formula, string player) =>
        Assert.Equal(player, NewGame().Eval(formula).ToString());

    [Fact]
    public void Me_next_reads_the_next_players_values()
    {
        var game = NewGame();
        game.Room.VariableValues.Set(1, 2, "7");
        Assert.Equal(7, game.Eval("me.next.Score", me: 1).AsNumber());
    }

    [Fact]
    public void The_checks_take_them_without_a_word()
    {
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>("""
            {
              "width": 4, "height": 1, "startingPosition": 3,
              "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "East"}],
              "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1},
                            {"id": 2, "name": "Pile", "type": 6, "scope": 0, "initialValue": "3"}],
              "manualTriggers": [{"id": 1, "name": "Pass", "availableWhen": "me.next.Score < game.Pile.count and me.previous(2) <> me"}],
              "rules": []
            }
            """, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var said = Card_Game_Engine.Engine.Checks.GameChecker.Check(game).Select(c => c.Message).ToList();
        Assert.DoesNotContain(said, m => m.Contains("Pass") && (m.Contains("next") || m.Contains("count") || m.Contains("previous")));
    }

    [Fact]
    public void A_table_of_players_without_a_key_gets_a_tip()
    {
        static List<string> Tips(string key) => Card_Game_Engine.Engine.Checks.GameChecker.Check(
            System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>($$"""
                {
                  "width": 2, "height": 1,
                  "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
                  "tables": [{"id": 1, "name": "Opposing", {{key}} "columns": [{"name": "Player", "type": "player"},
                                                                     {"name": "Opponent", "type": "player"}],
                              "rows": [{"id": 1, "Player": "North", "Opponent": "South"}, {"id": 2, "Player": "South", "Opponent": "North"}]}],
                  "rules": []
                }
                """, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!)
            .Select(c => c.Message).Where(m => m.Contains("but no key")).ToList();
        Assert.Contains("Make Player the table's key and me.Opponent", Assert.Single(Tips("")));
        Assert.Empty(Tips("\"key\": \"Player\","));
    }
}

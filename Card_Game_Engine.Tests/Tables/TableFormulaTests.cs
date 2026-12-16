using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// Tables of the game's own (v0.45) as formulas read them: a row by its key ([Hand:me]), by its number, a column
/// where a list goes, formula columns, a row's own value over the column's formula, and what is refused.
/// </summary>
public class TableFormulaTests
{
    // 4 x 3. Hands 0, 1, 2; the deck 3; spots 4, 5, 6; extra cells 8, 9, 10.
    public const string Game = """
        {
          "width": 4, "height": 3, "startingPosition": 3, "modules": ["variables", "teams"],
          "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Shadow"}],
          "players": [{"id": -1, "role": "South", "teamId": 1}, {"id": -2, "role": "West", "teamId": 2},
                      {"id": -3, "role": "North", "teamId": 1}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-2"},
            {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 3, "name": "Bonus", "type": 0, "scope": 0, "initialValue": "5"},
            {"id": 4, "name": "Lead", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Hearts"}, {"id": 3, "name": "Spades"}]},
            {"id": 5, "name": "Pile", "type": 6, "scope": 0}
          ],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 4},
                           {"value": 5, "suit": 4}, {"value": 6, "suit": 1}, {"value": 7, "suit": 1}],
          "tables": [
            {"id": 1, "name": "Seats", "key": "Player",
             "columns": [
               {"name": "Player", "type": "player"},
               {"name": "Hand", "type": "cell"},
               {"name": "Spot", "type": "cell"},
               {"name": "Extra", "type": "cells"},
               {"name": "Held", "type": "number", "formula": "cards([Hand])"},
               {"name": "Double", "type": "number", "formula": "[Held] * 2"},
               {"name": "Reward", "type": "number"},
               {"name": "Trump", "type": "choice", "of": "Lead"},
               {"name": "Says", "type": "text"}],
             "rows": [
               {"id": 1, "Player": "South", "Hand": 0, "Spot": 4, "Extra": "8, 9", "Reward": "[Bonus]", "Trump": "Hearts",
                "Says": "{[Player]} holds {[Held]}"},
               {"id": 2, "Player": "West", "Hand": 1, "Spot": 5, "Held": "7", "Reward": 1, "Trump": "[Lead]"},
               {"id": 3, "Player": -3, "Hand": 2, "Spot": 6, "Extra": [10]}]},
            {"id": 2, "name": "Sides", "key": "Team",
             "columns": [{"name": "Team", "type": "team"}, {"name": "Won", "type": "cell"}],
             "rows": [{"Team": "Gold", "Won": 7}, {"Team": "Shadow", "Won": 11}]},
            {"id": 3, "name": "Loop",
             "columns": [{"name": "A", "type": "number", "formula": "[B] + 1"}, {"name": "B", "type": "number", "formula": "[A] + 1"}],
             "rows": [{}]}
          ],
          "manualTriggers": [], "rules": []
        }
        """;

    private static TestGame NewGame()
    {
        var game = new TestGame(Game);
        game.Place("2 of Hearts", 0);
        game.Place("3 of Hearts", 0);
        game.Place("4 of Spades", 1);
        game.Place("5 of Spades", 5);
        game.Place("6 of Hearts", 8);
        return game;
    }

    private static string Refused(TestGame game, string formula, int? me = null) =>
        Assert.Throws<ExpressionException>(() => game.Eval(formula, me)).Message;

    [Fact]
    public void Two_columns_count_together_in_one_formula()
    {
        // v0.46, for the AI guide: Opus typed eight cell numbers for "every hand and every spot" instead
        var game = NewGame();
        Assert.Equal(4, game.Eval("cards([Hand], [Spot])").AsNumber());
        Assert.Equal(game.Eval("cards(0, 1, 2, 4, 5, 6)").AsNumber(), game.Eval("cards([Hand], [Spot])").AsNumber());
        Assert.Equal(2, game.Eval("cards([Hand:me], [Spot:me])", me: -2).AsNumber());
    }

    [Fact]
    public void A_row_is_found_by_its_key_like_a_players_variable()
    {
        var game = NewGame();
        Assert.Equal(1, game.Eval("[Hand:me]", me: -2).AsNumber());
        Assert.Equal(0, game.Eval("[Hand:South]").AsNumber());
        Assert.Equal(2, game.Eval("[Hand:-3]").AsNumber());
        Assert.Equal(1, game.Eval("[Hand:Turn]").AsNumber()); // a Player variable by its name, as in [Score:Turn]
        Assert.Equal(6, game.Eval("[Seats.Spot:North]").AsNumber());
    }

    [Fact]
    public void A_row_is_found_by_its_number()
    {
        var game = NewGame();
        Assert.Equal(2, game.Eval("[Hand:#3]").AsNumber());
        Assert.Contains("no row #4", Refused(game, "[Hand:#4]"));
    }

    [Fact]
    public void A_team_table_finds_the_row_of_a_players_team()
    {
        var game = NewGame();
        Assert.Equal(11, game.Eval("[Won:me]", me: -2).AsNumber());
        Assert.Equal(7, game.Eval("[Won:Gold]").AsNumber());
        Assert.Equal(7, game.Eval("[Won:North]").AsNumber());
    }

    [Fact]
    public void A_column_where_a_list_goes_is_every_rows_cell()
    {
        var game = NewGame();
        Assert.Equal(3, game.Eval("cards([Hand])").AsNumber());
        Assert.Equal(3, game.Eval("count([Hand])").AsNumber()); // how many seats
        Assert.Equal(15, game.Eval("sum([Spot])").AsNumber());
        Assert.Equal(2, game.Eval("suit([Hand], Hearts)").AsNumber());
        Assert.Equal(9, game.Eval("total([Rank], [Hand])").AsNumber());
    }

    [Fact]
    public void A_list_column_holds_several_cells_in_one_row()
    {
        var game = NewGame();
        Assert.Equal(1, game.Eval("cards([Extra:South])").AsNumber());
        Assert.Equal(3, game.Eval("count([Extra])").AsNumber()); // 8, 9 and 10; West's is empty
        Assert.Contains("holds 2 values", Refused(game, "[Extra:South] + 1"));
        Assert.Contains("empty", Refused(game, "[Extra:West] + 1"));
    }

    [Fact]
    public void A_formula_column_is_worked_out_for_its_row_each_time_it_is_read()
    {
        var game = NewGame();
        Assert.Equal(2, game.Eval("[Held:South]").AsNumber());
        Assert.Equal(4, game.Eval("[Double:South]").AsNumber());
        game.Place("7 of Hearts", 0);
        Assert.Equal(6, game.Eval("[Double:South]").AsNumber());
        Assert.Equal(0, game.Eval("[Held:North]").AsNumber());
    }

    [Fact]
    public void A_row_may_give_its_own_value_over_the_columns_formula()
    {
        var game = NewGame();
        Assert.Equal(7, game.Eval("[Held:West]").AsNumber());
        Assert.Equal(14, game.Eval("[Double:West]").AsNumber());
        Assert.Equal(7, game.Eval("max([Held])").AsNumber());
        Assert.Equal(7, game.Eval("max([Held:all])").AsNumber()); // as the trick-taking recipe writes it
    }

    [Fact]
    public void A_cell_that_points_at_a_variable_reads_what_the_variable_holds_now()
    {
        var game = NewGame();
        Assert.Equal(5, game.Eval("[Reward:South]").AsNumber());
        game.Set("Bonus", "9");
        Assert.Equal(9, game.Eval("[Reward:South]").AsNumber());
        Assert.Equal(1, game.Eval("[Reward:West]").AsNumber());
        Assert.Contains("empty", Refused(game, "[Reward:North]"));
    }

    [Fact]
    public void A_player_cell_is_a_player_and_a_choice_cell_a_choice()
    {
        var game = NewGame();
        Assert.True(game.Eval("[Player:#2] = [Turn]").AsBool());
        Assert.False(game.Eval("[Player:#1] = [Turn]").AsBool());
        Assert.True(game.Eval("[Trump:South] = Hearts").AsBool());
        game.Set("Lead", "Spades");
        Assert.True(game.Eval("[Trump:West] = Spades").AsBool());
        var context = new ExpressionContext(game.Room, GameSnapshot.LiveOf(game.Room));
        Assert.Equal("West and Spades", ShowMessageAction.Fill("{[Player:#2]} and {[Trump:West]}", context));
    }

    [Fact]
    public void A_text_cell_fills_in_its_formulas_for_its_row()
    {
        var game = NewGame();
        Assert.Equal("South holds 2", game.Eval("[Says:South]").ToString());
    }

    [Fact]
    public void A_column_after_a_colon_names_the_card_or_the_owner()
    {
        var game = NewGame();
        Assert.Equal(5, game.Eval("[Rank:Spot:me]", me: -2).AsNumber());   // the card at my spot
        Assert.Equal(5, game.Eval("[Rank:Seats.Spot:#2]").AsNumber());
        var score = game.Var("Score");
        game.Room.VariableValues.Set(score.Id, -2, "12");
        Assert.Equal(12, game.Eval("[Score:Seats.Player:#2]").AsNumber());
    }

    [Fact]
    public void A_column_read_as_one_value_must_say_which_row()
    {
        var game = NewGame();
        Assert.Contains("say which row", Refused(game, "[Hand] + 1"));
        Assert.Contains("No row of Seats has Player = West", Refused(new TestGame(Game.Replace("\"Player\": \"West\"", "\"Player\": \"South\"")), "[Hand:West]"));
        Assert.Contains("not a player", Refused(game, "[Hand:East]"));
    }

    [Fact]
    public void Columns_that_need_each_other_in_a_circle_are_refused_not_run_forever()
    {
        var game = NewGame();
        Assert.Contains("circle", Refused(game, "[A:#1]"));
        Assert.Equal(2, game.Eval("[Held:South]").AsNumber()); // and the next formula works as always
    }

    [Fact]
    public void A_table_without_a_key_names_its_rows_by_number_only()
    {
        var game = NewGame();
        Assert.Contains("no key column", Refused(game, "[A:South]"));
    }
}

using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// Tables of the game's own (v0.45) as formulas read them: a row by its key (me.Hand), by its number, a column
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
               {"name": "Held", "type": "number", "formula": "cards(row.Hand)"},
               {"name": "Double", "type": "number", "formula": "row.Held * 2"},
               {"name": "Reward", "type": "number"},
               {"name": "Trump", "type": "choice", "of": "Lead"},
               {"name": "Says", "type": "text"}],
             "rows": [
               {"id": 1, "Player": "South", "Hand": 0, "Spot": 4, "Extra": "8, 9", "Reward": "game.Bonus", "Trump": "Hearts",
                "Says": "{row.Player} holds {row.Held}"},
               {"id": 2, "Player": "West", "Hand": 1, "Spot": 5, "Held": "7", "Reward": 1, "Trump": "game.Lead"},
               {"id": 3, "Player": -3, "Hand": 2, "Spot": 6, "Extra": [10]}]},
            {"id": 2, "name": "Sides", "key": "Team",
             "columns": [{"name": "Team", "type": "team"}, {"name": "Won", "type": "cell"}],
             "rows": [{"Team": "Gold", "Won": 7}, {"Team": "Shadow", "Won": 11}]},
            {"id": 3, "name": "Loop",
             "columns": [{"name": "A", "type": "number", "formula": "row.B + 1"}, {"name": "B", "type": "number", "formula": "row.A + 1"}],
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
        Assert.Equal(4, game.Eval("cards(tables.Seats.Hand, tables.Seats.Spot)").AsNumber());
        Assert.Equal(game.Eval("cards(0, 1, 2, 4, 5, 6)").AsNumber(), game.Eval("cards(tables.Seats.Hand, tables.Seats.Spot)").AsNumber());
        Assert.Equal(2, game.Eval("cards(me.Hand, me.Spot)", me: -2).AsNumber());
    }

    [Fact]
    public void A_row_is_found_by_its_key_like_a_players_variable()
    {
        var game = NewGame();
        Assert.Equal(1, game.Eval("me.Hand", me: -2).AsNumber());
        Assert.Equal(0, game.Eval("South.Hand").AsNumber());
        Assert.Equal(2, game.Eval("North.Hand").AsNumber());
        Assert.Equal(1, game.Eval("game.Turn.Hand").AsNumber()); // a Player variable by its name, as in game.Turn.Score
        Assert.Equal(6, game.Eval("North.Spot").AsNumber());
    }

    [Fact]
    public void A_row_is_found_by_its_number()
    {
        var game = NewGame();
        Assert.Equal(2, game.Eval("tables.Seats.at(2).Hand").AsNumber());
        Assert.Contains("past the end of its list", Refused(game, "tables.Seats.at(3).Hand"));
    }

    [Fact]
    public void A_team_table_finds_the_row_of_a_players_team()
    {
        var game = NewGame();
        Assert.Equal(11, game.Eval("me.team.Won", me: -2).AsNumber());
        Assert.Equal(7, game.Eval("Gold.Won").AsNumber());
        Assert.Equal(7, game.Eval("North.team.Won").AsNumber());
    }

    [Fact]
    public void A_column_where_a_list_goes_is_every_rows_cell()
    {
        var game = NewGame();
        Assert.Equal(3, game.Eval("cards(tables.Seats.Hand)").AsNumber());
        Assert.Equal(3, game.Eval("count(tables.Seats.Hand)").AsNumber()); // how many seats
        Assert.Equal(15, game.Eval("sum(tables.Seats.Spot)").AsNumber());
        Assert.Equal(2, game.Eval("suit(tables.Seats.Hand, Hearts)").AsNumber());
        Assert.Equal(9, game.Eval("total(c => c.Rank, tables.Seats.Hand)").AsNumber());
    }

    [Fact]
    public void A_list_column_holds_several_cells_in_one_row()
    {
        var game = NewGame();
        Assert.Equal(1, game.Eval("cards(South.Extra)").AsNumber());
        Assert.Equal(3, game.Eval("count(tables.Seats.Extra)").AsNumber()); // 8, 9 and 10; West's is empty
        Assert.Contains("A list is not a number", Refused(game, "South.Extra + 1")); // was "holds 2 values"
        Assert.Contains("A list is not a number", Refused(game, "West.Extra + 1")); // was "empty"
    }

    [Fact]
    public void A_formula_column_is_worked_out_for_its_row_each_time_it_is_read()
    {
        var game = NewGame();
        Assert.Equal(2, game.Eval("South.Held").AsNumber());
        Assert.Equal(4, game.Eval("South.Double").AsNumber());
        game.Place("7 of Hearts", 0);
        Assert.Equal(6, game.Eval("South.Double").AsNumber());
        Assert.Equal(0, game.Eval("North.Held").AsNumber());
    }

    [Fact]
    public void A_row_may_give_its_own_value_over_the_columns_formula()
    {
        var game = NewGame();
        Assert.Equal(7, game.Eval("West.Held").AsNumber());
        Assert.Equal(14, game.Eval("West.Double").AsNumber());
        Assert.Equal(7, game.Eval("max(tables.Seats.Held)").AsNumber());
        Assert.Equal(7, game.Eval("max(tables.Seats.Held)").AsNumber()); // as the trick-taking recipe writes it
    }

    [Fact]
    public void A_cell_that_points_at_a_variable_reads_what_the_variable_holds_now()
    {
        var game = NewGame();
        Assert.Equal(5, game.Eval("South.Reward").AsNumber());
        game.Set("Bonus", "9");
        Assert.Equal(9, game.Eval("South.Reward").AsNumber());
        Assert.Equal(1, game.Eval("West.Reward").AsNumber());
        Assert.Contains("empty", Refused(game, "North.Reward"));
    }

    [Fact]
    public void A_player_cell_is_a_player_and_a_choice_cell_a_choice()
    {
        var game = NewGame();
        Assert.True(game.Eval("tables.Seats.at(1).Player = game.Turn").AsBool());
        Assert.False(game.Eval("tables.Seats.at(0).Player = game.Turn").AsBool());
        Assert.True(game.Eval("South.Trump = Hearts").AsBool());
        game.Set("Lead", "Spades");
        Assert.True(game.Eval("West.Trump = Spades").AsBool());
        var context = new ExpressionContext(game.Room, GameSnapshot.LiveOf(game.Room));
        Assert.Equal("West and Spades", ShowMessageAction.Fill("{tables.Seats.at(1).Player} and {West.Trump}", context));
    }

    [Fact]
    public void A_text_cell_fills_in_its_formulas_for_its_row()
    {
        var game = NewGame();
        Assert.Equal("South holds 2", game.Eval("South.Says").ToString());
    }

    [Fact]
    public void A_column_after_a_dot_names_the_card_or_the_owner()
    {
        var game = NewGame();
        Assert.Equal(5, game.Eval("me.Spot.top.Rank", me: -2).AsNumber());   // the card at my spot
        Assert.Equal(5, game.Eval("tables.Seats.at(1).Spot.top.Rank").AsNumber());
        var score = game.Var("Score");
        game.Room.VariableValues.Set(score.Id, -2, "12");
        Assert.Equal(12, game.Eval("tables.Seats.at(1).Player.Score").AsNumber());
    }

    [Fact]
    public void A_column_read_as_one_value_must_say_which_row()
    {
        var game = NewGame();
        Assert.Contains("A list is not a number", Refused(game, "tables.Seats.Hand + 1"));
        Assert.Contains("No row of Seats has Player = West", Refused(new TestGame(Game.Replace("\"Player\": \"West\"", "\"Player\": \"South\"")), "West.Hand"));
        Assert.Contains("is not a player's or a side's name", Refused(game, "East.Hand"));
    }

    [Fact]
    public void Columns_that_need_each_other_in_a_circle_are_refused_not_run_forever()
    {
        var game = NewGame();
        Assert.Contains("circle", Refused(game, "tables.Loop.at(0).A"));
        Assert.Equal(2, game.Eval("South.Held").AsNumber()); // and the next formula works as always
    }

    [Fact]
    public void A_table_without_a_key_names_its_rows_by_number_only()
    {
        var game = NewGame();
        Assert.Contains("A player has no \".A\"", Refused(game, "South.A"));
    }
}

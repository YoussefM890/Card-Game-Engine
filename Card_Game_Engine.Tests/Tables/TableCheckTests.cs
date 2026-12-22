using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Variants;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// The checker, moving cells and variants on a game with tables (v0.45): a fixed value that can't be right is an
/// error, a worked-out one is checked as a formula, and a table follows its game to another board or variant.
/// </summary>
public class TableCheckTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // 4 x 3. Hands 0, 1, 2; the deck 3; spots 4, 5, 6.
    private static string Game(string columns = "", string south = "", string rules = "", string more = "", string key = "\"key\": \"Player\",") => $$"""
        {
          "width": 4, "height": 3, "startingPosition": 3, "modules": ["variables", "permissions"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "West"}, {"id": -3, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 3, "name": "Lead", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Hearts"}]}
          ],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}],
          "tables": [
            {"id": 1, "name": "Seats", {{key}}
             "columns": [
               {"name": "Player", "type": "player"},
               {"name": "Hand", "type": "cell"},
               {"name": "Spot", "type": "cell"}{{(columns == "" ? "" : ", " + columns)}}],
             "rows": [
               {"id": 1, "Player": "South", "Hand": 0, "Spot": 4{{(south == "" ? "" : ", " + south)}}},
               {"id": 2, "Player": "West", "Hand": 1, "Spot": 5},
               {"id": 3, "Player": "North", "Hand": 2, "Spot": 6}]}{{(more == "" ? "" : ", " + more)}}
          ],
          "manualTriggers": [],
          "permissions": {"denyByDefault": true, "entries": [
            {"each": "Seats", "effect": 0, "playerIds": ["row.Player"], "cells": ["row.Hand", "row.Spot"], "direction": 0}]},
          "rules": [
            {"description": "Deal", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 2, "each": "Seats", "parameters": [{"id": 1, "value": "3"}, {"id": 2, "value": "row.Hand"}, {"id": 0, "value": "1"}]}],
             "rules": []}{{(rules == "" ? "" : ", " + rules)}}
          ]
        }
        """;

    private static List<GameCheck> Check(string game) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(game, Json)!);

    private static List<string> Errors(string game) =>
        Check(game).Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();

    private static string Rule(string condition) => $$"""
        {"description": "Watch", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}]}],
         "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}], "rules": []}
        """;

    [Fact]
    public void A_game_with_a_good_table_has_no_errors()
    {
        var checks = Check(Game(
            columns: """{"name": "Held", "type": "number", "formula": "cards(row.Hand)"}, {"name": "Trump", "type": "choice", "of": "Lead"}""",
            south: "\"Trump\": \"Hearts\"",
            // (v0.54: a player by name: in a rule a condition starts nobody acts, so "me" there is a checker error)
            rules: Rule("South.Held > 0 and cards(tables.Seats.Spot) = 3 and South.Spot.top.Rank = 5 and tables.Seats.at(1).Player.Score = 0")));
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error);
        // The cells a table names are cells the game uses
        Assert.DoesNotContain(checks, c => c.Message.Contains("plain cell") && c.Message.Contains(" 4,"));
    }

    [Fact]
    public void A_fixed_cell_outside_the_board_is_an_error()
    {
        Assert.Contains(Errors(Game(south: "\"Spot\": 40").Replace("\"Spot\": 4, \"Spot\": 40", "\"Spot\": 40")),
            m => m.Contains("Table \"Seats\", row 1, Spot") && m.Contains("cell 40 is outside the board"));
        // A formula of only written numbers is as fixed as a number
        Assert.Contains(Errors(Game().Replace("\"Spot\": 6", "\"Spot\": \"10 + 6\"")), m => m.Contains("row 3, Spot") && m.Contains("cell 16"));
        Assert.DoesNotContain(Errors(Game().Replace("\"Spot\": 6", "\"Spot\": \"5 + 6\"")), m => m.Contains("Spot"));
    }

    [Fact]
    public void A_rules_cell_worked_out_from_written_numbers_is_checked_like_a_number()
    {
        var rule = """
            {"description": "Far", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "3"}, {"id": 2, "value": "90 + 1"}, {"id": 0, "value": "1"}]}], "rules": []}
            """;
        Assert.Contains(Errors(Game(rules: rule)), m => m.Contains("uses cell 91") && m.Contains("outside the board"));
    }

    [Fact]
    public void A_fixed_value_that_is_not_of_the_columns_type_is_an_error()
    {
        Assert.Contains(Errors(Game().Replace("\"Player\": \"West\"", "\"Player\": \"East\"")), m => m.Contains("\"East\" is not a player"));
        Assert.Contains(Errors(Game(columns: """{"name": "Trump", "type": "choice", "of": "Lead"}""", south: "\"Trump\": \"Clubs\"")),
            m => m.Contains("\"Clubs\" is not one of Lead's choices"));
        Assert.Contains(Errors(Game(columns: """{"name": "Trump", "type": "choice"}""")), m => m.Contains("whose choices"));
        Assert.Contains(Errors(Game(columns: """{"name": "Size", "type": "amount"}""")), m => m.Contains("has the type \"amount\""));
        Assert.Contains(Errors(Game().Replace("\"Hand\": 0", "\"Hand\": \"0, 8\"")), m => m.Contains("holds one cell"));
    }

    [Fact]
    public void A_cell_that_is_worked_out_is_checked_as_a_formula()
    {
        Assert.Contains(Errors(Game(columns: """{"name": "Held", "type": "number", "formula": "cards(row.Hnad)"}""")),
            m => m.Contains("Table \"Seats\", column Held") && m.Contains("Hnad"));
        Assert.DoesNotContain(Errors(Game().Replace("\"Player\": \"West\"", "\"Player\": \"game.Turn\"")), m => m.Contains("Table"));
    }

    [Fact]
    public void Names_that_can_not_be_read_are_errors()
    {
        // v0.49: a game variable's name; a player variable's too in a table found by its key (both are me.Score)
        // v0.50: a column may share a game variable's name (game.Lead and row.Lead are different)
        Assert.DoesNotContain(Errors(Game(columns: """{"name": "Lead", "type": "number"}""")), m => m.Contains("Lead"));
        Assert.Contains(Errors(Game(columns: """{"name": "Score", "type": "number"}""")), m => m.Contains("has the name of a player variable, and both are written me.Score"));
        Assert.Contains(Errors(Game(columns: """{"name": "Hand", "type": "cell"}""")), m => m.Contains("two columns named Hand"));
        Assert.Contains(Errors(Game(columns: """{"name": "id", "type": "number"}""")), m => m.Contains("can't be a column's name"));
        Assert.Contains(Errors(Game(key: "\"key\": \"Seat\",")), m => m.Contains("its key is \"Seat\""));
        Assert.Contains(Errors(Game().Replace("\"Player\": \"West\"", "\"Player\": \"South\"")), m => m.Contains("rows 1 and 2 both have Player = South"));
    }

    [Fact]
    public void A_row_with_a_cell_no_column_has_gets_a_warning()
    {
        Assert.Contains(Check(Game(south: "\"Hnad\": 7")), c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("\"Hnad\", which is not a column"));
    }

    [Fact]
    public void Columns_that_need_each_other_in_a_circle_are_an_error()
    {
        Assert.Contains(Errors(Game(columns: """
            {"name": "Total", "type": "number", "formula": "row.Bonus + 1"}, {"name": "Bonus", "type": "number", "formula": "row.Total * 2"}
            """)), m => m.Contains("need each other in a circle") && m.Contains("Total") && m.Contains("Bonus"));
        // One row giving its own value breaks the circle for that row only
        Assert.DoesNotContain(Errors(Game(columns: """
            {"name": "Next", "type": "number", "formula": "tables.Seats.at(0).Held + 1"}, {"name": "Held", "type": "number", "formula": "row.Next + 1"}
            """, south: "\"Held\": 3")), m => m.Contains("circle"));
    }

    [Fact]
    public void A_column_read_as_one_value_must_say_which_row()
    {
        Assert.Contains(Errors(Game(rules: Rule("tables.Seats.Hand = 2"))), m => m.Contains("compares a list of cells with a number"));
        Assert.DoesNotContain(Errors(Game(rules: Rule("cards(tables.Seats.Hand) = 2"))), m => m.Contains("say which row"));
        Assert.Contains(Errors(Game(rules: Rule("tables.Seats.at(6).Hand = 2"))), m => m.Contains("tables.Seats.at(6) is no row: Seats has"));
        Assert.Contains(Errors(Game(rules: Rule("row.Spot.top.Rank = 2"))), m => m.Contains("is the row of a table"));
        Assert.Contains(Errors(Game(rules: Rule("me.Player.top.Rank = 2"))), m => m.Contains("A player has no \".top\""));
        Assert.Contains(Errors(Game(rules: Rule("me.Seat = 2"))), m => m.Contains("A player has no \".Seat\""));
    }

    [Fact]
    public void A_column_two_tables_share_must_say_which_table()
    {
        var more = """{"id": 2, "name": "Piles", "columns": [{"name": "Spot", "type": "cell"}], "rows": [{"Spot": 8}]}""";
        // (deleted v0.50: a column two tables share can no longer be unclear, tables.T.Col always names its table)
        Assert.DoesNotContain(Errors(Game(more: more, rules: Rule("cards(tables.Piles.Spot) = 2 and cards(tables.Seats.Spot) = 0"))), m => m.Contains("say which"));
    }

    [Fact]
    public void A_list_of_players_or_cells_may_hold_parts_that_are_worked_out()
    {
        // Written once, a whole column of fixed cells is put in as numbers: every row's player, every row's cells
        var once = Game().Replace("{\"each\": \"Seats\", \"effect\": 0, \"playerIds\": [\"row.Player\"], \"cells\": [\"row.Hand\", \"row.Spot\"]",
            "{\"effect\": 0, \"playerIds\": [\"tables.Seats.Player\"], \"cells\": [\"tables.Seats.Hand\", \"tables.Seats.Spot\"]");
        Assert.Empty(Errors(once));
        // A cell that is worked out stays as written and is read while playing (layer 3): no error any more
        var worked = Game().Replace("\"Player\": \"West\"", "\"Player\": \"game.Turn\"");
        Assert.DoesNotContain(Errors(worked), m => m.Contains("playerIds"));
        Assert.Contains(Errors(Game(rules: Rule("tables.Seats.Hand = 2"))), m => m.Contains("compares a list of cells with a number"));
    }

    [Fact]
    public void A_part_for_each_row_of_no_table_is_an_error_and_a_skipped_row_a_tip()
    {
        Assert.Contains(Errors(Game().Replace("\"each\": \"Seats\", \"effect\"", "\"each\": \"Chairs\", \"effect\"")), m => m.Contains("\"Chairs\", which is not a table"));
        var skipped = Check(Game(columns: """{"name": "Pile", "type": "cell"}""", south: "\"Pile\": 8", rules: """
            {"each": "Seats", "description": "Sweep", "triggers": [{"id": -9, "parameters": []}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "row.Spot"}, {"id": 2, "value": "row.Pile"}, {"id": 6, "value": "true"}]}], "rules": []}
            """));
        Assert.Contains(skipped, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("\"Sweep\"") && c.Message.Contains("West, North"));
    }

    [Fact]
    public void The_copies_of_one_rule_keep_the_number_it_has_in_the_file()
    {
        var checks = Check(Game(rules: """
            {"each": "Seats", "description": "Broken", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Nope = row.Hand"}]}], "actions": [], "rules": []},
            {"description": "After", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Nope = 1"}]}], "actions": [], "rules": []}
            """));
        Assert.Contains(checks, c => c.Message.StartsWith("Rule 2 (Broken (North))"));
        Assert.Contains(checks, c => c.Message.StartsWith("Rule 3 (After)"));
    }

    // ---------------------------------------------------------------- cells that move, and variants

    [Fact]
    public void Moving_a_cell_moves_it_in_the_table_too()
    {
        var game = (JsonObject)JsonNode.Parse(Game(
            columns: """{"name": "Extra", "type": "cells"}, {"name": "Top", "type": "number", "formula": "row.Spot.top.Rank + cards(4)"}, {"name": "Reward", "type": "number"}""",
            south: "\"Extra\": [4, 9], \"Reward\": 4",
            rules: Rule("tables.Seats.at(3).Reward = 4 and me.Hand = 4")))!;
        var result = CellMoves.Apply(game, new Dictionary<int, int> { [4] = 10, [10] = 4 });
        Assert.Empty(result.Problems);
        var table = result.Game!["tables"]![0]!;
        var south = table["rows"]![0]!;
        Assert.Equal(10, south["Spot"]!.GetValue<int>());
        Assert.Equal("[10,9]", south["Extra"]!.ToJsonString());
        Assert.Equal(4, south["Reward"]!.GetValue<int>()); // a number, not a cell
        Assert.Equal("row.Spot.top.Rank + cards(10)", table["columns"]![4]!["formula"]!.GetValue<string>());
        // tables.Seats.at(3).Reward and = 4 are a row and a number
        Assert.Contains("tables.Seats.at(3).Reward = 4", result.Game["rules"]![1]!["triggers"]![0]!["parameters"]![0]!["value"]!.GetValue<string>());
    }

    [Fact]
    public void A_variant_changes_one_row_of_a_table()
    {
        var file = (JsonObject)JsonNode.Parse(Game())!;
        file["variants"] = JsonNode.Parse("""
            [{"id": "2p", "name": "2 players", "changes": {
               "players": [{"id": -3, "remove": true}],
               "tables": [{"id": 1, "rows": [{"id": 3, "remove": true}, {"id": 2, "Spot": 6}]}]}}]
            """);
        var result = VariantMerge.Resolve(file, "2p");
        Assert.Empty(result.Problems);
        var rows = result.Game!["tables"]![0]!["rows"]!.AsArray();
        Assert.Equal(2, rows.Count);
        Assert.Equal(6, rows[1]!["Spot"]!.GetValue<int>());
        Assert.Equal(1, rows[1]!["Hand"]!.GetValue<int>());

        // And the variant is checked as the game it is: its rows, its players
        var typed = file.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.DoesNotContain(GameChecker.Check(typed), c => c.Severity == CheckSeverityEnum.Error);
        var room = new Card_Game_Engine.Models.Global.Classes.Room("test");
        Assert.Empty(room.LoadGame(typed));
        Assert.Equal(3, room.Permissions.Entries.Count);
        Assert.Null(room.SetVariant("2p", out var found));
        Assert.Empty(found);
        Assert.Equal(2, room.Permissions.Entries.Count);
    }

    [Fact]
    public void The_difference_between_two_games_names_only_the_row_that_changed()
    {
        var game = (JsonObject)JsonNode.Parse(Game())!;
        var other = (JsonObject)JsonNode.Parse(Game().Replace("\"Spot\": 5", "\"Spot\": 9"))!;
        var diff = VariantMerge.Diff(game, other);
        var rows = diff.Changes["tables"]![0]!["rows"]!.AsArray();
        Assert.Single(rows);
        Assert.Equal(2, rows[0]!["id"]!.GetValue<int>());
        Assert.Equal(9, rows[0]!["Spot"]!.GetValue<int>());
    }

    [Fact]
    public void A_column_the_parts_table_lacks_is_said_once_with_the_table()
    {
        // PO finding 18: -row.top.Score in a rule for each row of Seats blamed "row" once per row
        var rule = """
            {"description": "Pay", "each": "Seats", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "-row.top.Score"}]}], "rules": []}
            """;
        var errors = Errors(Game(rules: rule));
        Assert.Single(errors, e => e.Contains("Seats has no column top") && e.Contains("top comes after a cell, e.g. row.Hand.top"));
        Assert.DoesNotContain(errors, e => e.Contains("\"row\" is the row of a table"));
    }

    [Fact]
    public void A_column_the_parts_table_lacks_in_braces_is_said_once_with_the_table()
    {
        // Review of finding 18: a {row.X} in a name or a message is a formula of its own, so it is said the same way
        var rule = """
            {"description": "Pay {row.Bogus}", "each": "Seats", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}], "rules": []}
            """;
        var errors = Errors(Game(rules: rule));
        Assert.Single(errors, e => e.Contains("Seats has no column Bogus"));
    }

    [Fact]
    public void A_problem_every_row_has_is_one_line()
    {
        // PO finding 18b: the same problem in each row's copy of a part is one line, naming the rows only when not all
        var rule = """
            {"description": "Pay", "each": "Seats", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 99, "value": "x"}]}], "rules": []}
            """;
        var lines = Check(Game(rules: rule)).Where(c => c.Message.Contains("no parameter 99")).ToList();
        Assert.True(lines.Count == 1, string.Join(" | ", lines.Select(l => l.Message)));
        Assert.Contains("every row of Seats", lines[0].Message);
    }
}

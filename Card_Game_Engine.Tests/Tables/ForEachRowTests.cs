using System.Text.Json;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// "For each row" (v0.45): a rule, a step, a button, a permission line or a test written once and opened out into
/// one ordinary part per row when the game is loaded.
/// </summary>
public class ForEachRowTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // 4 x 3. Hands 0, 1, 2; the deck 3; spots 4, 5, 6; extra cells 8, 9, 10.
    private static string Game(string rules = "", string buttons = "", string permissions = "", string tests = "") => $$"""
        {
          "width": 4, "height": 3, "startingPosition": 3, "modules": ["variables", "permissions"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "West"}, {"id": -3, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-2"},
            {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 3, "name": "Bonus", "type": 0, "scope": 0, "initialValue": "5"},
            {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 5, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 6, "name": "Go", "type": 0, "scope": 0, "initialValue": "0"}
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
               {"name": "Reward", "type": "number"}],
             "rows": [
               {"Player": "South", "Hand": 0, "Spot": 4, "Extra": "8, 9", "Reward": "[Bonus]"},
               {"Player": "West", "Hand": 1, "Spot": 5, "Reward": 1},
               {"Player": "North", "Hand": 2, "Spot": 6, "Extra": 10}]}
          ],
          "manualTriggers": [{{buttons}}],
          "permissions": {"denyByDefault": true, "entries": [{{permissions}}]},
          "tests": [{{tests}}],
          "rules": [{{rules}}]
        }
        """;

    private static int Score(TestGame game, int player) =>
        int.Parse(game.Room.VariableValues.Get(game.Var("Score").Id, player) ?? "0");

    private static void Move(TestGame game, int from, int to) =>
        game.Room.RuleService.ProcessActions(new List<Action>
        {
            new() { Id = 2, Parameters = new() { new() { Id = 1, Value = from.ToString() }, new() { Id = 2, Value = to.ToString() }, new() { Id = 0, Value = "1" } } },
        });

    private static string Setting(Action action, int id) => action.Parameters.First(p => p.Id == id).Value;

    [Fact]
    public void A_rule_written_once_runs_for_the_row_it_is_about()
    {
        var game = new TestGame(Game(rules: """
            {"each": "Seats", "description": "Plays a card",
             "triggers": [{"id": 1, "parameters": [{"id": 2, "value": "[Spot]"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}, {"id": 10, "value": "[Player]"}]}],
             "rules": []}
            """));
        Assert.Equal(new[] { "Plays a card (South)", "Plays a card (West)", "Plays a card (North)" },
            game.Room.Rules.Select(r => r.Description));
        Assert.Equal("5", game.Room.Rules[1].Triggers[0].Parameters[0].Value); // a fixed cell is put in as its number

        Move(game, 3, 5);
        Assert.Equal((0, 1, 0), (Score(game, -1), Score(game, -2), Score(game, -3)));
    }

    [Fact]
    public void A_problem_while_playing_names_the_rule_by_its_number_in_the_file()
    {
        var game = new TestGame(Game(rules: """
            {"each": "Seats", "description": "Plays", "triggers": [{"id": 1, "parameters": [{"id": 2, "value": "[Spot]"}]}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "[Spot]"}, {"id": 2, "value": "99"}, {"id": 0, "value": "1"}]}], "rules": []},
            {"description": "After", "triggers": [{"id": -9, "parameters": []}], "actions": [], "rules": []}
            """, buttons: """{"id": -9, "name": "After", "visibleTo": [-1]}"""));
        Assert.Equal(new[] { "1", "1", "1", "2" }, game.Room.Rules.Select(r => game.Room.RuleNumber(r)));
        Assert.Equal(new[] { "1", "2", "3", "4" }, game.Room.Rules.Select(r => game.Room.RulePath(r)));
    }

    [Fact]
    public void The_room_keeps_the_game_as_it_was_written()
    {
        var game = new TestGame(Game(rules: """
            {"each": "Seats", "triggers": [{"id": 0, "parameters": []}], "actions": [], "rules": []}
            """));
        Assert.Equal(3, game.Room.Rules.Count);
        Assert.Single(game.Room.SavedGame!.Rules);
        Assert.Equal("Seats", game.Room.SavedGame.Rules[0].Each);
    }

    [Fact]
    public void A_single_step_can_be_for_each_row()
    {
        var game = new TestGame(Game(rules: """
            {"description": "Deal", "triggers": [{"id": 0, "parameters": []}],
             "actions": [
               {"id": 2, "each": "Seats", "parameters": [{"id": 1, "value": "3"}, {"id": 2, "value": "[Hand]"}, {"id": 0, "value": "1"}]},
               {"id": 6, "parameters": [{"id": 12, "value": "6"}, {"id": 9, "value": "1"}]}],
             "rules": []}
            """));
        Assert.Equal(4, game.Room.Rules[0].Actions.Count);
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Equal(new[] { 1, 1, 1, 3 }, new[] { 0, 1, 2, 3 }.Select(c => game.Room.Grid[c].Cards.Count));
    }

    [Fact]
    public void An_inner_rule_can_be_for_each_row()
    {
        var game = new TestGame(Game(rules: """
            {"description": "Count", "triggers": [{"id": -9, "parameters": []}], "actions": [],
             "rules": [
               {"each": "Seats", "description": "Holds a card",
                "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards([Hand]) > 0"}]}],
                "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}, {"id": 10, "value": "[Player]"}]}],
                "rules": []}]}
            """, buttons: """{"id": -9, "name": "Count", "visibleTo": [-1]}"""));
        game.Place("2 of Hearts", 0);
        game.Place("3 of Hearts", 2);
        game.Room.RuleService.FireTriggerIfFound(-9);
        Assert.Equal((1, 0, 1), (Score(game, -1), Score(game, -2), Score(game, -3)));
    }

    [Fact]
    public void A_row_further_on_is_named_by_how_far_going_round()
    {
        var game = new TestGame(Game(rules: """
            {"description": "Pass on", "triggers": [{"id": -9, "parameters": []}],
             "actions": [
               {"id": 2, "each": "Seats", "parameters": [{"id": 1, "value": "[Hand]"}, {"id": 2, "value": "[Hand:+1]"}, {"id": 0, "value": "1"}]},
               {"id": 2, "each": "Seats", "parameters": [{"id": 1, "value": "[Spot]"}, {"id": 2, "value": "[Hand:-1]"}, {"id": 0, "value": "1"}]}],
             "rules": []}
            """, buttons: """{"id": -9, "name": "Pass", "visibleTo": [-1]}"""));
        var steps = game.Room.Rules[0].Actions;
        Assert.Equal(new[] { "1", "2", "0" }, steps.Take(3).Select(s => Setting(s, 2)));
        Assert.Equal(new[] { "2", "0", "1" }, steps.Skip(3).Select(s => Setting(s, 2)));
    }

    [Fact]
    public void A_column_after_a_colon_is_put_in_for_the_row()
    {
        var game = new TestGame(Game(rules: """
            {"each": "Seats", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "[Rank:Spot] = 5 and [Score:Player] = 0"}]}],
             "actions": [], "rules": []}
            """));
        Assert.Equal("[Rank:5] = 5 and [Score:West] = 0", game.Room.Rules[1].Triggers[0].Parameters[0].Value);
    }

    [Fact]
    public void A_cell_that_is_worked_out_is_read_for_its_row_when_the_rule_runs()
    {
        var game = new TestGame(Game(rules: """
            {"description": "Reward", "triggers": [{"id": -9, "parameters": []}],
             "actions": [{"id": 7, "each": "Seats", "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "[Reward] + 1"}, {"id": 10, "value": "[Player]"}]}],
             "rules": []}
            """, buttons: """{"id": -9, "name": "Reward", "visibleTo": [-1]}"""));
        // North's Reward is empty: no step is made for that row
        Assert.Equal(new[] { "[Seats.Reward:South] + 1", "1 + 1" }, game.Room.Rules[0].Actions.Select(s => Setting(s, 9)));
        game.Set("Bonus", "9");
        game.Room.RuleService.FireTriggerIfFound(-9);
        Assert.Equal((10, 2, 0), (Score(game, -1), Score(game, -2), Score(game, -3)));
    }

    [Fact]
    public void A_button_for_each_row_starts_its_rows_copy_of_a_rule()
    {
        var game = new TestGame(Game(
            buttons: """
                {"id": -4, "name": "Other", "visibleTo": [-1]},
                {"id": -1, "each": "Seats", "name": "Take", "visibleTo": ["[Player]"], "availableWhen": "cards([Hand]) = 0"}
                """,
            rules: """
                {"each": "Seats", "description": "Take", "triggers": [{"id": -1, "parameters": []}],
                 "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "5"}, {"id": 10, "value": "[Player]"}]}],
                 "rules": []},
                {"description": "Anyone took", "triggers": [{"id": -1, "parameters": []}],
                 "actions": [{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}], "rules": []}
                """));
        var takes = game.Room.ManualTriggers.Where(b => b.Name == "Take").ToList();
        Assert.Equal(new[] { -1, -5, -6 }, takes.Select(b => b.Id)); // new ids under every id the game uses
        Assert.Equal(new[] { -1, -2, -3 }, takes.Select(b => b.VisibleTo.Single()));
        Assert.Equal("cards(1) = 0", takes[1].AvailableWhen);

        game.Room.RuleService.FireTriggerIfFound(takes[1].Id);
        Assert.Equal((0, 5, 0), (Score(game, -1), Score(game, -2), Score(game, -3)));
        Assert.Equal("1", game.Shown("Total")); // the rule written once starts with any of the copies
    }

    [Fact]
    public void A_permission_line_for_each_row_gets_the_rows_players_and_cells()
    {
        var game = new TestGame(Game(permissions: """
            {"each": "Seats", "effect": 0, "playerIds": ["[Player]"], "cells": ["[Hand]", "[Extra]"], "direction": 0,
             "when": "[Turn] = [Player]", "description": "Play from your cells"}
            """));
        var lines = game.Room.Permissions.Entries;
        Assert.Equal(3, lines.Count);
        Assert.Equal(new[] { 0, 8, 9 }, lines[0].Cells);
        Assert.Equal(new[] { 1 }, lines[1].Cells); // West's Extra is empty: it adds nothing
        Assert.Equal(new[] { -3 }, lines[2].PlayerIds);
        Assert.Equal("[Turn] = West", lines[1].When);
        Assert.Equal("Play from your cells (West)", lines[1].Description);
        Assert.All(lines, l => Assert.Empty(l.Cells.Texts));
    }

    [Fact]
    public void A_list_left_empty_by_an_empty_cell_makes_no_part_for_that_row()
    {
        var game = new TestGame(Game(permissions: """
            {"each": "Seats", "effect": 0, "playerIds": ["[Player]"], "cells": ["[Extra]"], "direction": 0}
            """));
        Assert.Equal(new[] { -1, -3 }, game.Room.Permissions.Entries.Select(l => l.PlayerIds.Single()));
    }

    [Fact]
    public void A_list_written_once_may_name_a_whole_column_of_fixed_cells()
    {
        var game = new TestGame(Game(
            buttons: """{"id": -1, "name": "Deal", "visibleTo": ["[Player]"]}""",
            permissions: """
                {"effect": 0, "playerIds": ["[Seats.Player:all]"], "cells": [3, "[Spot]"], "direction": 1},
                {"each": "Seats", "effect": 1, "playerIds": ["[Player]"], "cells": ["[Hand:all]"], "direction": 0, "when": "[Turn] <> [Player]"}
                """));
        Assert.Equal(new[] { -1, -2, -3 }, game.Room.ManualTriggers[0].VisibleTo);
        Assert.Equal(new[] { 3, 4, 5, 6 }, game.Room.Permissions.Entries[0].Cells);
        Assert.Equal(new[] { -1, -2, -3 }, game.Room.Permissions.Entries[0].PlayerIds);
        Assert.Equal(new[] { 0, 1, 2 }, game.Room.Permissions.Entries[2].Cells); // in a part for each row, :all is every row's
        Assert.Equal(3, game.Eval("count([Hand:all])").AsNumber());
    }

    [Fact]
    public void A_test_can_be_for_each_row()
    {
        var file = JsonSerializer.Deserialize<global::CreateGame>(Game(tests: """
            {"each": "Seats", "name": "Hand size", "kind": 0, "formula": "cards([Hand]) <= 5"}
            """), Json)!;
        var opened = TableOpening.Open(file).Game;
        Assert.Equal(new[] { "Hand size (South)", "Hand size (West)", "Hand size (North)" }, opened.Tests!.Select(t => t.Name));
        Assert.Equal("cards(2) <= 5", opened.Tests![2].Formula);
        Assert.Single(file.Tests!); // the file itself is not changed
    }

    [Fact]
    public void A_part_for_each_row_of_a_table_that_is_not_there_is_left_out_and_said()
    {
        var room = new Room("test");
        var problems = room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(Game(rules: """
            {"each": "Chairs", "description": "Lost", "triggers": [{"id": 0, "parameters": []}], "actions": [], "rules": []}
            """), Json)!);
        Assert.Empty(room.Rules);
        Assert.Contains(problems, p => p.Contains("\"Chairs\"") && p.Contains("Lost"));
    }

    [Fact]
    public void A_game_without_tables_is_not_touched()
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>("""{"width": 1, "height": 1, "rules": []}""", Json)!;
        Assert.Same(game, TableOpening.Open(game).Game);
    }

    // "Go" sets Go to 1; the rule for each row then adds 1 to Total; "Half done" fires when Total becomes exactly 1.
    private static TestGame Counting(bool finishFirst) => new(Game(
        buttons: """{"id": -9, "name": "Go", "visibleTo": [-1]}""",
        rules: $$"""
            {"description": "Go", "triggers": [{"id": -9, "parameters": []}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "6"}, {"id": 9, "value": "1"}]}], "rules": []},
            {"each": "Seats", "description": "Count the row", "finishFirst": {{(finishFirst ? "true" : "false")}},
             "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "[Go] = 1"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}], "rules": []},
            {"description": "Half done", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "[Total] = 1"}]}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}], "rules": []}
            """));

    [Fact]
    public void With_finish_first_all_the_rows_run_before_another_rule_reacts()
    {
        var game = Counting(finishFirst: true);
        game.Room.RuleService.FireTriggerIfFound(-9);
        Assert.Equal("3", game.Shown("Total"));
        Assert.Equal("0", game.Shown("Seen")); // Total was never seen at 1
    }

    [Fact]
    public void Without_finish_first_other_rules_react_between_the_rows_as_with_rules_written_by_hand()
    {
        var game = Counting(finishFirst: false);
        game.Room.RuleService.FireTriggerIfFound(-9);
        Assert.Equal("3", game.Shown("Total"));
        Assert.Equal("1", game.Shown("Seen"));
    }
}

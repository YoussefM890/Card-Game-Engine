using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Picks;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// The places that took only fixed numbers (v0.45, layer 3): Card Moved's cells (now also several, or worked
/// out), a permission line's players, teams and cells, where a pick is from, who sees a button, and a step's
/// players and teams. A part that is not a number is worked out when it is needed, for the player it is about.
/// </summary>
public class WorkedOutListsTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // 4 x 3. Hands 0, 1, 2; the deck 3; spots 4, 5, 6; a pile 7.
    private static string Game(string rules = "", string buttons = "", string permissions = "") => $$"""
        {
          "width": 4, "height": 3, "startingPosition": 3, "modules": ["variables", "permissions", "teams"],
          "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Shadow"}],
          "players": [{"id": -1, "role": "South", "teamId": 1}, {"id": -2, "role": "West", "teamId": 2},
                      {"id": -3, "role": "North", "teamId": 1}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-2"},
            {"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 3, "name": "Pile", "type": 6, "scope": 0},
            {"id": 4, "name": "Tricks", "type": 0, "scope": 2, "initialValue": "0"},
            {"id": 5, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 6, "name": "Chosen", "type": 5, "scope": 0}
          ],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 4},
                           {"value": 5, "suit": 4}, {"value": 6, "suit": 1}, {"value": 7, "suit": 1}],
          "tables": [
            {"id": 1, "name": "Seats", "key": "Player",
             "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"},
                         {"name": "Spot", "type": "cell"}, {"name": "Side", "type": "team"}],
             "rows": [
               {"id": 1, "Player": "South", "Hand": 0, "Spot": 4, "Side": "Gold"},
               {"id": 2, "Player": "West", "Hand": 1, "Spot": 5, "Side": "Shadow"},
               {"id": 3, "Player": "North", "Hand": 2, "Spot": 6, "Side": "Gold"}]}
          ],
          "manualTriggers": [{{buttons}}],
          "permissions": {"denyByDefault": true, "entries": [{{permissions}}]},
          "rules": [{{rules}}]
        }
        """;

    private static string Counts(string from = "", string to = "") => $$"""
        {"description": "Count", "triggers": [{"id": 1, "parameters": [{"id": 1, "value": "{{from}}"}, {"id": 2, "value": "{{to}}"}]}],
         "actions": [{"id": 7, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}], "rules": []}
        """;

    private static TestGame Started(string rules = "", string buttons = "", string permissions = "")
    {
        var game = new TestGame(Game(rules, buttons, permissions));
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    private static void Move(TestGame game, int from, int to) =>
        game.Room.RuleService.ProcessActions(new List<Action>
        {
            new() { Id = 2, Parameters = new() { new() { Id = 1, Value = from.ToString() }, new() { Id = 2, Value = to.ToString() }, new() { Id = 0, Value = "1" } } },
        });

    private static int Score(TestGame game, int player) =>
        int.Parse(game.Room.VariableValues.Get(game.Var("Score").Id, player) ?? "0");

    // ---------------------------------------------------------------- Card Moved

    [Fact]
    public void Card_moved_takes_several_cells_and_fires_for_any_of_them()
    {
        var game = Started(Counts(to: "4, 5"));
        Move(game, 3, 5);
        Assert.Equal("1", game.Shown("Seen"));
        Move(game, 3, 6);
        Assert.Equal("1", game.Shown("Seen"));
        Move(game, 3, 4);
        Assert.Equal("2", game.Shown("Seen"));
    }

    [Fact]
    public void Card_moved_takes_a_whole_column_and_a_cell_variable()
    {
        var game = Started(Counts(from: "tables.Seats.Spot", to: "game.Pile"));
        Move(game, 3, 5);
        Move(game, 5, 7);
        Assert.Equal("0", game.Shown("Seen")); // Pile names no cell yet: the trigger never fires
        game.Set("Pile", "7");
        Move(game, 3, 6);
        Move(game, 6, 7);
        Assert.Equal("1", game.Shown("Seen"));
        Move(game, 3, 7);
        Assert.Equal("1", game.Shown("Seen")); // from the deck, not from a spot
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void Card_moved_to_a_cell_outside_the_board_does_nothing_and_says_so()
    {
        var game = Started(Counts(to: "4 + game.Seen * 0 + 90"));
        Move(game, 3, 5);
        Assert.Equal("0", game.Shown("Seen"));
        Assert.Contains(game.Room.PendingProblems, p => p.Contains("Card Moved") && p.Contains("cell 94") && p.Contains("outside the board"));
    }

    // ---------------------------------------------------------------- permission lines

    [Fact]
    public void One_permission_line_covers_every_seats_own_hand()
    {
        var game = Started(permissions: """
            {"effect": 0, "cells": ["me.Hand"], "direction": 0},
            {"effect": 0, "cells": ["me.Spot"], "direction": 1}
            """);
        game.Place("2 of Hearts", 0);
        game.Place("3 of Hearts", 1);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 0, 4, 2));
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 1, 4, 2)); // West's hand
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 0, 5, 2)); // West's spot
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -2, 1, 5, 2));
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void A_permission_lines_players_and_teams_may_be_worked_out()
    {
        var game = Started(permissions: """
            {"effect": 0, "playerIds": ["game.Turn"], "cells": [3], "direction": 0},
            {"effect": 0, "teamIds": ["game.Turn.Side"], "cells": [7], "direction": 1}
            """);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -2, 3, 7, 2));    // West has the turn
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 3, 7, 2));
        game.Set("Turn", "South");
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 3, 7, 2));
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -2, 3, 7, 2));
        // North is on South's team: may drop on the pile, but may not take from the deck
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -3, 3, 7, 2));
        Assert.Equal(new[] { 7 }, MovePermissionEngine.LegalMoves(game.Room, -1).SelectMany(m => m.Targets.Select(t => t.To)).Distinct());
    }

    [Fact]
    public void Cells_that_come_to_nothing_cover_no_cell_not_every_cell()
    {
        var game = Started(permissions: """
            {"effect": 0, "cells": [3], "direction": 0},
            {"effect": 0, "cells": ["game.Pile"], "direction": 1}
            """);
        Assert.Empty(MovePermissionEngine.LegalMoves(game.Room, -1));
        Assert.Empty(game.Room.PendingProblems); // a Cell variable with no cell yet names nothing: not a problem
        game.Set("Pile", "7");
        Assert.Contains(MovePermissionEngine.LegalMoves(game.Room, -1), m => m.From == 3 && m.Targets.Any(t => t.To == 7));
    }

    [Fact]
    public void A_row_whose_player_is_worked_out_keeps_its_line_for_each_row()
    {
        var file = Game(permissions: """{"each": "Seats", "effect": 0, "playerIds": ["row.Player"], "cells": ["row.Hand", 3], "direction": 2}""")
            .Replace("\"Player\": \"West\"", "\"Player\": \"game.Turn\"").Replace("\"key\": \"Player\",", "");
        var game = new TestGame(file);
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Equal(new[] { "tables.Seats.at(1).Player" }, game.Room.Permissions.Entries[1].PlayerIds.Texts);
        game.Place("3 of Hearts", 1);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -2, 1, 3, 2));
        game.Set("Turn", "North");
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -2, 1, 3, 2));
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -3, 1, 3, 2));
    }

    // ---------------------------------------------------------------- buttons and picks

    [Fact]
    public void A_button_is_for_the_players_its_list_works_out_to()
    {
        var game = Started(buttons: """{"id": -1, "name": "Deal", "visibleTo": ["game.Turn"]}""",
            rules: """{"triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": []}""");
        Assert.Empty(game.Room.GetManualTriggersByPlayer(-1));
        var button = Assert.Single(game.Room.GetManualTriggersByPlayer(-2));
        Assert.Equal(new[] { -2 }, button.VisibleTo); // what a player is sent is numbers only
        Assert.Empty(button.VisibleTo.Texts);
        game.Set("Turn", "South");
        Assert.Single(game.Room.GetManualTriggersByPlayer(-1));
        Assert.False(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[0], -2));
    }

    [Fact]
    public void A_pick_is_from_the_cells_worked_out_for_the_player()
    {
        var game = Started(buttons: """
            {"id": -1, "name": "Play", "visibleTo": ["tables.Seats.Player"], "startsWith": 1,
             "picks": [{"variable": 6, "from": ["me.Hand"]}]}
            """, rules: """{"triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": []}""");
        var action = game.Room.ManualTriggers[0];
        Assert.Equal(new[] { -1, -2, -3 }, action.VisibleTo); // a whole column of fixed players, put in when loaded
        Assert.Equal(new[] { 0 }, PickEngine.From(game.Room, -1, action, 0));
        Assert.Equal(new[] { 2 }, PickEngine.From(game.Room, -3, action, 0));
        game.Place("2 of Hearts", 0);
        game.Place("3 of Hearts", 1);
        var picks = PickSet.For(action);
        Assert.True(PickEngine.Accepts(game.Room, -1, action, picks, 0, 0, game.Room.Grid[0].Cards[0]));
        Assert.False(PickEngine.Accepts(game.Room, -1, action, picks, 0, 1, game.Room.Grid[1].Cards[0]));
        Assert.Equal(new[] { 1 }, Assert.Single(game.Room.GetManualTriggersByPlayer(-2)).Picks[0].From);
    }

    // ---------------------------------------------------------------- a step's players and teams

    [Fact]
    public void A_steps_players_may_be_a_variable_or_a_column()
    {
        var game = Started(buttons: """{"id": -1, "name": "Go", "visibleTo": [-1]}""", rules: """
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "5"}, {"id": 10, "value": "game.Turn"}]},
               {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}, {"id": 10, "value": "South, tables.Seats.at(2).Player"}]}],
             "rules": []}
            """);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal((1, 5, 1), (Score(game, -1), Score(game, -2), Score(game, -3)));
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void A_steps_teams_may_be_a_name_or_a_column()
    {
        var game = Started(buttons: """{"id": -1, "name": "Go", "visibleTo": [-1]}""", rules: """
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "2"}, {"id": 13, "value": "Gold"}]},
               {"id": 7, "each": "Seats", "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}, {"id": 13, "value": "row.Side"}]},
               {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "10"}, {"id": 13, "value": "game.Turn.Side"}]}],
             "rules": []}
            """);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal(4, game.Eval("Gold.Tricks").AsNumber());    // 2, and 1 for each of its two seats
        Assert.Equal(11, game.Eval("Shadow.Tricks").AsNumber()); // 1 for its seat, and 10 for the turn's side
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void A_player_where_a_team_goes_means_that_players_team()
    {
        var game = Started(buttons: """{"id": -1, "name": "Go", "visibleTo": [-1]}""", rules: """
            {"triggers": [{"id": -1, "parameters": []}],
             "actions": [
               {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "2"}, {"id": 13, "value": "West"}]},
               {"id": 7, "each": "Seats", "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}, {"id": 13, "value": "row.Player"}]},
               {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "10"}, {"id": 13, "value": "game.Turn"}]}],
             "rules": []}
            """);
        game.Room.RuleService.FireTriggerIfFound(-1);
        Assert.Equal(2, game.Eval("Gold.Tricks").AsNumber());    // 1 for each of its two seats
        Assert.Equal(13, game.Eval("Shadow.Tricks").AsNumber()); // 2 for West, 1 for its seat, 10 for the turn's player
        Assert.Empty(game.Room.PendingProblems);
    }

    // ---------------------------------------------------------------- the checker and cells that move

    private static List<string> Errors(string game) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(game, Json)!)
            .Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();

    [Fact]
    public void The_checker_reads_worked_out_lists_as_what_they_hold()
    {
        var good = Game(
            rules: Counts(from: "tables.Seats.Spot", to: "7, game.Pile") + """
                , {"triggers": [{"id": -1, "parameters": []}],
                   "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}, {"id": 10, "value": "game.Turn, tables.Seats.at(0).Player"}]}], "rules": []}
                """,
            buttons: """{"id": -1, "name": "Go", "visibleTo": ["game.Turn"], "availableWhen": "game.Seen = 0"}""",
            permissions: """{"effect": 0, "playerIds": ["game.Turn"], "teamIds": ["game.Turn.Side"], "cells": ["me.Hand", 3], "direction": 2}""");
        Assert.Empty(Errors(good));

        Assert.Contains(Errors(Game(rules: Counts(to: "4, 99"))), m => m.Contains("uses cell 99, outside the board"));
        Assert.Contains(Errors(Game(rules: Counts(to: "tables.Seats.Player"))), m => m.Contains("takes cells") && m.Contains("list of players"));
        Assert.Contains(Errors(Game(permissions: """{"effect": 0, "cells": ["me.Hnad"], "direction": 2}""")), m => m.Contains("Hnad"));
        Assert.Contains(Errors(Game(permissions: """{"effect": 0, "playerIds": ["game.Seen"], "cells": [3], "direction": 2}""")),
            m => m.Contains("takes players") && m.Contains("game.Seen"));
        Assert.Contains(Errors(Game(buttons: """{"id": -1, "name": "Go", "visibleTo": ["me.Hand"]}""")), m => m.Contains("takes players") && m.Contains("gives a cell"));
    }

    [Fact]
    public void Moving_a_cell_moves_it_in_card_moved_and_in_worked_out_lists()
    {
        var game = (JsonObject)JsonNode.Parse(Game(
            rules: Counts(from: "4, game.Pile", to: "7"),
            permissions: """{"effect": 0, "cells": ["me.Hand", "from(game.Chosen)", 4], "direction": 2, "when": "cards(4) = 0"}"""))!;
        var result = CellMoves.Apply(game, new Dictionary<int, int> { [4] = 10, [10] = 4 });
        Assert.Empty(result.Problems);
        var trigger = result.Game!["rules"]![0]!["triggers"]![0]!["parameters"]!;
        Assert.Equal("10, game.Pile", trigger[0]!["value"]!.GetValue<string>());
        var line = result.Game["permissions"]!["entries"]![0]!;
        Assert.Equal("""["me.Hand","from(game.Chosen)",10]""", line["cells"]!.ToJsonString());
        Assert.Equal("cards(10) = 0", line["when"]!.GetValue<string>());
        Assert.Equal(10, result.Game["tables"]![0]!["rows"]![0]!["Spot"]!.GetValue<int>());
    }
}

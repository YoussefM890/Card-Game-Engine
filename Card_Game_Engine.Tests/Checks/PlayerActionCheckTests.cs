using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The checker knows player actions (v0.38): their picks, and the variables the picks fill.</summary>
public class PlayerActionCheckTests
{
    // A 3 x 1 board: a hand, a table and a pile. One action, one rule it starts, and room for more of both.
    private static List<GameCheck> Check(string action, string ruleActions, string moreRules = "",
        string permissions = """{"denyByDefault": true, "entries": []}""")
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>("""
            {
              "width": 3, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "permissions": PERMISSIONS,
              "variables": [{"id": 1, "name": "Played", "type": 5, "scope": 0}, {"id": 2, "name": "Taken", "type": 5, "scope": 0},
                            {"id": 3, "name": "Spot", "type": 6, "scope": 0}, {"id": 4, "name": "Kept", "type": 5, "scope": 0},
                            {"id": 5, "name": "Round", "type": 0, "scope": 0}],
              "grid": {"0": {"id": 0, "layout": "fan", "label": "Hand"}, "1": {"id": 1, "layout": "row", "label": "Table"},
                       "2": {"id": 2, "label": "Pile"}},
              "manualTriggers": [ACTION],
              "rules": [{"description": "Take", "triggers": [{"id": -1, "parameters": []}], "actions": [ACTIONS], "rules": []}MORE]
            }
            """.Replace("ACTION]", action + "]").Replace("ACTIONS", ruleActions).Replace("MORE", moreRules)
                .Replace("PERMISSIONS", permissions),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        return GameChecker.Check(game);
    }

    private const string Take = """
        {"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 1,
         "picks": [{"variable": 1, "from": [0]},
                   {"variable": 2, "from": [1], "max": 0, "which": "this.Rank <= game.Played.first.Rank - total(c => c.Rank, game.Taken)",
                    "prompt": "So far {total(c => c.Rank, game.Taken)}"}],
         "readyWhen": "total(c => c.Rank, game.Taken) = game.Played.first.Rank"}
        """;

    private static string Move(string from, string to) =>
        $$"""{"id": 2, "parameters": [{"id": 7, "value": "{{from}}"}, {"id": 2, "value": "{{to}}"}]}""";

    // The small test game has warnings of its own (no private cell, no move permissions): only the picks count here
    private static bool Wrong(List<GameCheck> checks) =>
        checks.Any(c => c.Severity == CheckSeverityEnum.Error ||
                        c.Message.Contains("pick", StringComparison.OrdinalIgnoreCase) || c.Message.Contains("Take"));

    private static string Set(int variable, string value) =>
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}]}""";

    [Fact]
    public void A_capture_by_picking_has_nothing_to_report()
    {
        var checks = Check(Take, Move("game.Played, game.Taken", "2") + "," + Move("game.Played", "from(game.Taken)") + "," +
                                 Set(4, "game.Played") + "," + Set(3, "from(game.Played)"));
        Assert.False(Wrong(checks), string.Join("\n", checks.Select(c => c.Message)));
    }

    // What the check says about the keys (v0.62) of the last action, after the action's name
    private static string Keys(string keys, string start = "\"startsWith\": 1, \"picks\": [{\"variable\": 1, \"from\": [0, 1]}]", string before = "")
    {
        var checks = Check(before + $$"""{"id": -9, "name": "Last", "visibleTo": [-1], {{start}}, "keys": {{keys}}}""", Move("0", "2"));
        const string name = "Player action \"Last\", key ";
        Assert.All(checks.Where(c => c.Message.StartsWith(name)), c => Assert.StartsWith($"/manualTriggers/{(before == "" ? 0 : 1)}/keys", c.At));
        return string.Join("; ", checks.Where(c => c.Message.StartsWith(name)).Select(c => $"{c.Severity} {c.Message[name.Length..]}"));
    }

    [Theory]
    [InlineData("""[{"key": "Space"}, {"key": "Up", "taps": [1]}, {"key": "a", "taps": ["me.Hand"]}]""", "", "me.Hand")]
    [InlineData("""[{"key": "Shift"}]""", "Error \"Shift\": a game can't have this key", null)]
    [InlineData("""[{"key": "{row.Key}"}]""", "Error \"{row.Key}\": a game can't have this key", null)]
    [InlineData("""[{"key": "f"}]""", "Error F: the play screen has this key for itself (full screen)", null)]
    [InlineData("""[{"key": "K"}, {"key": "k"}]""", "Warning K: it is there twice", null)]
    [InlineData("""[{"key": "Up", "taps": [7]}]""", "Error Up: it taps cell 7, outside the board", null)]
    [InlineData("""[{"key": "Up", "taps": [2]}]""", "Warning Up: it taps cell 2, but the action only takes from cells 0, 1", null)]
    [InlineData("""[{"key": "Up", "taps": [2, 1]}]""", "", null)]
    public void A_key_must_be_one_and_tap_what_the_action_takes(string keys, string says, string? alsoAbout)
    {
        var found = Keys(keys);
        if (alsoAbout != null) Assert.Contains(alsoAbout, found); // (this game has no variable Hand: a formula in "taps" is checked as every other)
        else if (says == "") Assert.Equal("", found);
        else Assert.StartsWith(says, found);
    }

    [Theory]
    [InlineData("\"startsWith\": 0", true)] // a button that can always be pressed
    [InlineData("\"availableWhen\": \"game.Round = 1\"", false)]
    [InlineData("\"startsWith\": 1, \"picks\": [{\"variable\": 1}]", true)] // takes any card anywhere
    [InlineData("\"startsWith\": 1, \"picks\": [{\"variable\": 1, \"from\": [0]}]", false)] // (a card in cell 1 is still this one's)
    [InlineData("\"startsWith\": 1, \"picks\": [{\"variable\": 1, \"which\": \"this.Rank = 1\"}]", false)]
    [InlineData("\"startsWith\": 1, \"picks\": [{\"variable\": 3}]", false)] // (a cell, where this one takes a card)
    public void A_key_that_another_action_always_answers_is_told(string other, bool never)
    {
        var said = Keys("""[{"key": "Space"}]""", before: $$"""{"id": -1, "name": "Take", "visibleTo": [-1], {{other}}, "keys": [{"key": "Space"}]},""");
        Assert.Equal(never, said.StartsWith("Warning Space: it never does this action. \"Take\" stands before it"));
        Assert.Equal(never, said != "");
    }

    [Fact]
    public void An_action_for_each_row_is_told_once_and_where_it_is_written()
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "South"}],
              "variables": [{"id": 1, "name": "Played", "type": 5, "scope": 0}],
              "tables": [{"id": 1, "name": "Lanes", "columns": [{"name": "Key", "type": "text"}],
                          "rows": [{"Key": "S"}, {"Key": "F"}, {"Key": "Shift"}]}],
              "manualTriggers": [{"id": -1, "name": "First", "visibleTo": [-1]},
                {"id": -2, "name": "Play", "visibleTo": [-1], "each": "Lanes", "startsWith": 1, "picks": [{"variable": 1, "from": [0]}],
                 "keys": [{"key": "{row.Key}", "taps": [5]}]},
                {"id": -3, "name": "Last", "visibleTo": [-1], "keys": [{"key": "Esc"}]}]
            }
            """, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var found = GameChecker.Check(game).Where(c => c.At?.EndsWith("/keys") == true).Select(c => $"{c.At} {c.Message.Split(": ")[0]}");
        Assert.Equal(new[] { "1 Play S", "1 Play F", "1 Play F", "1 Play Shift", "1 Play Shift", "2 Last Esc" },
            found.Select(f => f.Replace("/manualTriggers/", "").Replace("/keys Player action", "").Replace(", key", "").Replace("\"", "")));
    }

    [Fact]
    public void The_cells_of_a_buttons_key_do_nothing() =>
        Assert.StartsWith("Tip Up: it presses the button", Keys("""[{"key": "Up", "taps": [1]}]""", "\"startsWith\": 0"));

    [Fact]
    public void A_pick_needs_a_cards_or_cell_variable_of_its_own()
    {
        Assert.Contains(Check("""{"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 1, "picks": [{"from": [0]}]}""", Move("0", "2")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("has no variable"));
        Assert.Contains(Check("""{"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 5}]}""", Move("0", "2")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Number variable"));
        Assert.Contains(Check("""{"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 1}, {"variable": 1}]}""", Move("game.Played", "2")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("two picks"));
    }

    [Fact]
    public void Cards_are_not_a_cell_to_move_to()
    {
        Assert.Contains(Check(Take, Move("1", "game.Played")), c =>
            c.Severity == CheckSeverityEnum.Error && c.Message.Contains("from(game.Played)"));
        // A Cell variable holds one cell, and cards are not a cell
        Assert.Contains(Check(Take, Move("game.Played", "2") + "," + Set(3, "game.Taken")), c =>
            c.Severity == CheckSeverityEnum.Error && c.Message.Contains("from(game.Taken)"));
    }

    [Fact]
    public void A_rule_no_action_starts_is_warned_when_it_reads_a_pick()
    {
        var later = """, {"description": "Later", "triggers": [{"id": 0, "parameters": []}], "actions": [MOVE], "rules": []}""";
        var checks = Check(Take, Move("game.Played, game.Taken", "2"), later.Replace("MOVE", Move("game.Taken", "2")));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("Later") &&
                                     c.Message.Contains("a pick of \"Take\""));
        // A variable a rule fills is not a pick: reading it anywhere is fine
        checks = Check(Take, Move("game.Played, game.Taken", "2") + "," + Set(4, "game.Taken"), later.Replace("MOVE", Move("game.Kept", "2")));
        Assert.DoesNotContain(checks, c => c.Message.Contains("Later") && c.Message.Contains("pick"));
    }

    [Fact]
    public void A_rule_of_the_action_cannot_store_into_its_own_pick()
    {
        Assert.Contains(Check(Take, Move("game.Played", "2") + "," + Set(1, "1")), c =>
            c.Severity == CheckSeverityEnum.Error && c.Message.Contains("is a pick of the action"));
    }

    [Fact]
    public void An_action_started_by_a_click_needs_a_card_to_click()
    {
        Assert.Contains(Check("""{"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 2}""", Move("0", "2")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("double click") && c.Message.Contains("asks for no cards"));
        // A click can be one on a cell (v0.61), a double click can't
        string Picks(int start) => $$"""{"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": {{start}}, "picks": [{"variable": 3}]}""";
        Assert.Contains(Check(Picks(2), Move("0", "2")), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("first pick must be cards"));
        Assert.DoesNotContain(Check(Picks(1), Move("0", "2")), c => c.Severity == CheckSeverityEnum.Error);
    }

    [Fact]
    public void A_picks_cells_and_formulas_are_checked()
    {
        var checks = Check("""
            {"id": -1, "name": "Take", "visibleTo": [-1], "startsWith": 1,
             "picks": [{"variable": 1, "from": [9], "which": "this.Nope = 1", "min": 3, "max": 2}], "readyWhen": "cards(game.Nope) = 1"}
            """, Move("game.Played", "2"));
        Assert.Contains(checks, c => c.Message.Contains("pick 1 (Played)") && c.Message.Contains("cell 9"));
        Assert.Contains(checks, c => c.Message.Contains("pick 1 (Played) (which)") && c.Message.Contains("Nope"));
        Assert.Contains(checks, c => c.Message.Contains("at least 3 and at most 2"));
        Assert.Contains(checks, c => c.Message.Contains("ready when") && c.Message.Contains("Nope"));
    }

    [Fact]
    public void A_buttons_available_when_cannot_read_a_pick()
    {
        var checks = Check(Take.Replace("\"startsWith\": 1,", "\"startsWith\": 1, \"availableWhen\": \"cards(game.Played) = 0\","),
            Move("game.Played, game.Taken", "2"));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("available when") &&
                                     c.Message.Contains("always empty"));
    }

    [Fact]
    public void A_click_that_is_also_a_hand_move_is_warned_about()
    {
        // No move permissions: every card can be moved by hand, so a click on a hand card means two things
        var open = Check(Take, Move("game.Played, game.Taken", "2"), permissions: """{"denyByDefault": false, "entries": []}""");
        Assert.Contains(open, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("may also move those cards by hand"));
        // Hand moves denied: a click is only the action
        Assert.DoesNotContain(Check(Take, Move("game.Played, game.Taken", "2")), c => c.Message.Contains("by hand"));
        // Taking from the hand allowed for good: warned, with the cell
        var allowed = Check(Take, Move("game.Played, game.Taken", "2"),
            permissions: """{"denyByDefault": true, "entries": [{"effect": 0, "cells": [0], "direction": 0}]}""");
        Assert.Contains(allowed, c => c.Message.Contains("in cell 0") && c.Message.Contains("by hand"));
    }

    [Fact]
    public void A_cards_or_cell_variable_is_one_for_the_game()
    {
        var checks = Check(Take.Replace("\"variable\": 1", "\"variable\": 1"), Move("game.Played", "2"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("one for the whole game"));
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string source = "") => source;

    [Fact]
    public void The_sample_game_of_this_version_has_nothing_to_report_about_its_actions()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(ThisFile())!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp"))) dir = dir.Parent;
        var json = File.ReadAllText(Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets",
            "sample-games", "v0.38-card-actions.json"));
        var game = JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var checks = GameChecker.Check(game);
        Assert.False(Wrong(checks) || checks.Any(c => c.Message.Contains("by hand")), string.Join(" | ", checks.Select(c => c.Message)));
    }
}

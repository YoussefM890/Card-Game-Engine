using System.Text.Json;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Running;

/// <summary>
/// v0.31 "Test your game": saved game states, the resumable rule runner behind the debugger, undo, the trap
/// detector and Simulate.
/// </summary>
public class RunningTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // Cell 0: deck (6 cards), 1: Seat 1's pile, 2: Seat 2's pile. Nobody moves cards by hand (deny by default).
    // Button "Draw" (both seats, while the deck has cards): move 1 card to cell 1 and add 1 to Draws.
    // When the deck is empty: End Game. Draws starts at 0.
    private const string DrawGame = """
        {
          "width": 3, "height": 1, "startingPosition": 0,
          "modules": ["variables", "permissions"],
          "permissions": {"denyByDefault": true, "entries": []},
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1},
                           {"value": 4, "suit": 1}, {"value": 5, "suit": 1}, {"value": 6, "suit": 1}],
          "variables": [{"id": 1, "name": "Draws", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Draw", "visibleTo": [-1, -2], "availableWhen": "cards(0) > 0"}],
          "rules": [
            {"description": "Draw a card", "triggers": [{"id": -1, "parameters": []}], "actions": [
              {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}, {"id": 0, "value": "1"}]},
              {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
            {"description": "Deck empty", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards(0) = 0"}]}],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "All drawn"}]}], "rules": []}
          ]
        }
        """;

    private static TestGame Started(string json = DrawGame)
    {
        var game = new TestGame(json);
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    private static void Press(TestGame game, string userId = "user-1") =>
        game.Room.RuleService.FireTriggerIfFound(-1, userId);

    // ---- Game states ----

    [Fact]
    public void A_saved_state_puts_back_cards_variables_and_the_end()
    {
        var game = Started();
        var saved = GameState.Capture(game.Room);
        for (var i = 0; i < 6; i++) Press(game);
        Assert.True(game.Room.Ended);
        Assert.Equal("6", game.Shown("Draws"));

        saved.Restore(game.Room);
        Assert.False(game.Room.Ended);
        Assert.Equal("0", game.Shown("Draws"));
        Assert.Equal(6, game.Room.Grid[0].Cards.Count);
        Assert.Empty(game.Room.Grid[1].Cards);
    }

    [Fact]
    public void Many_cells_in_a_sentence_are_counted_by_label()
    {
        var game = new TestGame(DrawGame);
        game.Room.Grid[1].Label = "Hand";
        game.Room.Grid[2].Label = "Hand";

        Assert.Equal("Hand (2 cells), cell 0", Sentences.CellsName(game.Room, new[] { "1", "2", "0" }));
        Assert.Equal("cell 0, cell 1, cell 2, 3, 4, 5 and 2 more",
            Sentences.CellsName(new TestGame(DrawGame).Room, new[] { "0", "1", "2", "3", "4", "5", "6", "7" }));
    }

    // ---- Debugger ----

    [Fact]
    public void The_debugger_view_shows_a_broken_condition_without_reporting_it_to_the_host()
    {
        // Not started: nothing has evaluated the rule yet, so a report couldn't hide behind "told once".
        var game = new TestGame(DrawGame.Replace("""{"description": "Draw a card",""",
            """{"description": "Broken", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Missing > 1"}]}],""" +
            """ "actions": [], "rules": []}, {"description": "Draw a card","""));

        var view = DebugView.Build(game.Room);

        var broken = view.Rules.Single(r => r.Description == "Broken").Triggers.Single();
        Assert.False(broken.Holds);
        Assert.StartsWith("doesn't work now", broken.Values);
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void The_debugger_says_a_condition_reading_moved_waits_for_its_rule()
    {
        // v0.51: outside its rule, moved has no value: that is not a broken condition
        var game = new TestGame(DrawGame.Replace("""{"description": "Draw a card",""",
            """{"description": "Reads moved", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "count(moved) > 1"}]}],""" +
            """ "actions": [], "rules": []}, {"description": "Draw a card","""));

        var trigger = DebugView.Build(game.Room).Rules.Single(r => r.Description == "Reads moved").Triggers.Single();
        Assert.False(trigger.Holds);
        Assert.Equal("worked out only while its rule runs (it reads moved)", trigger.Values);
    }

    [Fact]
    public void Step_mode_stops_before_the_first_action_then_one_action_at_a_time()
    {
        var game = Started();
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Press(game);
        Assert.True(game.Room.IsPaused);
        Assert.Equal(2, game.Room.RuleService.Current!.Queue.Count);
        Assert.Empty(game.Room.Grid[1].Cards);

        game.Room.RuleService.Step();
        Assert.Single(game.Room.Grid[1].Cards);
        Assert.Equal("0", game.Shown("Draws"));
        Assert.True(game.Room.IsPaused);

        game.Room.RuleService.Step();
        Assert.Equal("1", game.Shown("Draws"));
        Assert.False(game.Room.IsPaused);
    }

    [Fact]
    public void Step_back_returns_to_before_the_last_action_with_the_queue()
    {
        var game = Started();
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Press(game);
        game.Room.RuleService.Step();
        Assert.Single(game.Room.Grid[1].Cards);

        game.Room.Debugger.TakeLast()!.Restore(game.Room);
        Assert.Empty(game.Room.Grid[1].Cards);
        Assert.True(game.Room.IsPaused);
        Assert.Equal(2, game.Room.RuleService.Current!.Queue.Count);
    }

    [Fact]
    public void A_rule_breakpoint_stops_only_at_that_rule()
    {
        var game = Started();
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Breakpoints, RuleBreakpoints = { "2" } };
        for (var i = 0; i < 5; i++) Press(game);
        Assert.False(game.Room.IsPaused);

        Press(game); // the last card: "Deck empty" (rule 2) is about to end the game
        Assert.True(game.Room.IsPaused);
        Assert.False(game.Room.Ended);
        game.Room.RuleService.Continue();
        Assert.True(game.Room.Ended);
    }

    [Fact]
    public void A_watched_variable_stops_right_after_it_changes()
    {
        var game = Started();
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Breakpoints, WatchedVariables = { 1 } };
        Press(game);
        // Draws changed by the button's last action: nothing else waits, so the event simply finished.
        Assert.False(game.Room.IsPaused);
        Assert.Equal("1", game.Shown("Draws"));
    }

    [Fact]
    public void Nobody_can_act_while_the_rules_are_paused()
    {
        var game = Started();
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Press(game);
        Assert.Throws<InvalidOperationException>(() => Press(game));
    }

    // ---- Undo ----

    [Fact]
    public void Undo_takes_back_a_button_press_with_everything_it_set_off()
    {
        var game = new TestGame(DrawGame.Replace("\"width\": 3", "\"allowUndo\": true, \"width\": 3"));
        game.Room.RuleService.FireTriggerIfFound(0);
        for (var i = 0; i < 6; i++) Press(game);
        Assert.True(game.Room.Ended);

        Assert.Null(game.Room.Undo("user-1"));
        Assert.False(game.Room.Ended);
        Assert.Equal("5", game.Shown("Draws"));
        Assert.Single(game.Room.Grid[0].Cards);
    }

    [Fact]
    public void Only_the_player_who_moved_or_the_host_can_undo()
    {
        var game = new TestGame(DrawGame.Replace("\"width\": 3", "\"allowUndo\": true, \"width\": 3"));
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game, "user-1");
        Assert.NotNull(game.Room.Undo("user-2"));
        Assert.Equal("1", game.Shown("Draws"));
    }

    [Fact]
    public void Undo_is_refused_when_the_game_does_not_allow_it()
    {
        var game = Started();
        Press(game);
        Assert.NotNull(game.Room.Undo("user-1"));
        Assert.Equal("1", game.Shown("Draws"));
    }

    // ---- Trap detector ----

    // Sonnet's Crown, 2026-12-02: Phase starts as Setup, Game Start sets it to Setup again, and the deal waits for
    // game.Phase = Setup to become true.
    private const string StartTrap = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables", "permissions"],
          "permissions": {"denyByDefault": true, "entries": []},
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Phase", "type": 2, "scope": 0, "initialValue": "1",
                         "options": [{"id": 1, "name": "Setup"}, {"id": 2, "name": "Play"}]}],
          "rules": [
            {"triggers": [{"id": 0, "parameters": []}], "actions": [
              {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "Setup"}]}], "rules": []},
            {"description": "Deal", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Phase = Setup"}]}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}
          ]
        }
        """;

    [Fact]
    public void A_condition_already_true_at_the_start_is_reported()
    {
        var game = Started(StartTrap);
        Assert.Empty(game.Room.Grid[1].Cards);
        Assert.Contains(game.Room.PendingProblems, p => p.Contains("Deal") && p.Contains("already true"));
    }

    // Sonnet's Crown: the play rule adds 1 to Played, then an inner rule checks Played = 1 (it sees the old 0).
    private const string SiblingTrap = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Played", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1]}],
          "rules": [
            {"description": "Play", "triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": [
              {"description": "Count it", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "true"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
              {"description": "First card", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Played = 1"}]}],
               "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}
            ]}
          ]
        }
        """;

    [Fact]
    public void An_inner_rule_sees_what_the_items_above_it_did()
    {
        // v0.52: an inner rule is decided when the list reaches it: First card sees Played = 1 (it used to see 0)
        var game = Started(SiblingTrap);
        game.Room.RuleService.FireTriggerIfFound(-1, "user-1");
        Assert.Single(game.Room.Grid[1].Cards);
        Assert.DoesNotContain(game.Room.PendingProblems, p => p.Contains("would run"));
    }

    // Either/or: "deck has a card: move it to 1, count it" and "deck is empty: count it". After the first moves the
    // card the second would match, but only because a card moved (its variable reads didn't change the answer).
    private const string EitherOr = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Played", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1]}],
          "rules": [
            {"description": "Play", "triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": [
              {"description": "Has a card", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards(0) > 0"}]}],
               "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]},
                           {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
              {"description": "Empty", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards(0) = 0 and game.Played >= 0"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "10"}]}], "rules": []}
            ]}
          ]
        }
        """;

    [Theory]
    [InlineData(false, "11")] // v0.52: Empty sees the card moved by Has a card, so both run
    [InlineData(true, "1")] // Otherwise: Empty runs only when Has a card did not
    public void Either_or_branches_take_otherwise_to_run_one(bool otherwise, string played)
    {
        var game = Started(otherwise ? EitherOr.Replace("{\"description\": \"Empty\",", "{\"description\": \"Empty\", \"otherwise\": true,") : EitherOr);
        game.Room.RuleService.FireTriggerIfFound(-1, "user-1");
        Assert.Single(game.Room.Grid[1].Cards);
        Assert.Equal(played, game.Shown("Played"));
    }

    // Blackjack's dealer (2026-12-12): "under 17: draw" and "17 or more: stand" under one rule. The draw takes the
    // total past 17, so "stand" would run now, but "draw" no longer would: the two swapped, nothing was missed.
    private const string SwappedBranches = """
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Total", "type": 0, "scope": 0, "initialValue": "16"},
                        {"id": 2, "name": "Stood", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Dealer", "visibleTo": [-1]}],
          "rules": [
            {"description": "Dealer", "triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": [
              {"description": "Draw", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Total < 17"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "9"}]}], "rules": []},
              {"description": "Stand", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Total >= 17"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}], "rules": []}
            ]}
          ]
        }
        """;

    [Theory]
    [InlineData(false, "1")] // v0.52: Stand sees the 25 that Draw made, so it runs too
    [InlineData(true, "0")] // Otherwise: the dealer draws or stands, never both
    public void A_dealer_draws_or_stands_with_otherwise(bool otherwise, string stood)
    {
        var game = Started(otherwise ? SwappedBranches.Replace("{\"description\": \"Stand\",", "{\"description\": \"Stand\", \"otherwise\": true,") : SwappedBranches);
        game.Room.RuleService.FireTriggerIfFound(-1, "user-1");
        Assert.Equal("25", game.Shown("Total"));
        Assert.Equal(stood, game.Shown("Stood"));
    }

    // ---- Log ----

    [Fact]
    public void The_log_names_events_and_actions_with_their_rule()
    {
        var game = Started();
        Press(game);
        var lines = game.Room.Log.Entries.Select(e => e.Text(game.Room)).ToList();
        Assert.Contains("The game starts", lines);
        Assert.Contains(game.Room.Log.Entries, e => e.Kind == LogKindEnum.Action && game.Room.RulePath(e.Rule!) == "1");
        Assert.Contains(lines, l => l.StartsWith("Add 1 to Draws"));
    }

    // ---- Simulate ----

    private static SimulationReport Simulate(string json, params GameTest[] tests)
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
        game.Tests = tests.ToList();
        return Simulator.Run(game, new SimulationOptions(Games: 20, MaxMoves: 100));
    }

    [Fact]
    public void Simulate_plays_every_game_to_the_end_and_counts_rules_and_buttons()
    {
        var report = Simulate(DrawGame);
        Assert.Equal(20, report.Games);
        Assert.Equal(20, report.Finished);
        Assert.All(report.Moves, m => Assert.Equal(6, m));
        Assert.Equal("Game over: All drawn", Assert.Single(report.Endings).Text);
        Assert.Equal(120, report.Rules.Single(r => r.Path == "1").Fired);
        Assert.Equal(20, report.Rules.Single(r => r.Path == "2").Games);
        Assert.Equal(120, Assert.Single(report.Buttons).Count);
        Assert.Equal(0, report.CardProblems);
        var draws = Assert.Single(report.Variables);
        Assert.Equal(6, draws.Highest);
    }

    [Fact]
    public void Simulate_runs_the_games_tests()
    {
        var report = Simulate(DrawGame,
            new GameTest { Kind = GameTestKindEnum.Always, Formula = "cards(0) + cards(1) = 6" },
            new GameTest { Kind = GameTestKindEnum.Never, Formula = "game.Draws > 6" },
            new GameTest { Kind = GameTestKindEnum.Sometimes, Formula = "game.Draws = 3" },
            new GameTest { Kind = GameTestKindEnum.AtEnd, Formula = "cards(1) = 6" },
            new GameTest { Kind = GameTestKindEnum.Measure, Name = "Draws", Formula = "game.Draws" },
            new GameTest { Kind = GameTestKindEnum.Never, Name = "fails", Formula = "game.Draws = 2" });

        Assert.True(report.Tests[0].Passed);
        Assert.True(report.Tests[1].Passed);
        Assert.True(report.Tests[2].Passed);
        Assert.True(report.Tests[3].Passed);
        Assert.Equal("6", Assert.Single(report.Tests[4].Values).Text);
        Assert.False(report.Tests[5].Passed);
        Assert.Equal(20, report.Tests[5].Games);
        Assert.Equal(2, report.Tests[5].Example!.Move);
    }

    [Fact]
    public void Simulate_reports_stuck_games_with_their_trap()
    {
        var report = Simulate(StartTrap);
        Assert.Equal(20, report.Stuck);
        Assert.Contains(report.Traps, t => t.Text.Contains("already true") && t.Games == 20);
        Assert.Contains(report.Examples[0].Variables, v => v == "Phase = Setup");
        // v0.46: and where the cards are (a game that never ends shows why)
        Assert.NotNull(report.Examples[0].Cells);
        Assert.All(report.Examples[0].Cells!, c => Assert.Matches(@": \d+$", c));
    }
}

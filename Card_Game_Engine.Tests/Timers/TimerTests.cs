using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: timers: started, paused, lengthened and stopped by rules, their end, and formulas that read them.</summary>
public class TimerTests
{
    /// <summary>A clock moved by hand; the tests never wait.</summary>
    internal sealed class Wall
    {
        public DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        public void Pass(double seconds) => Now = Now.AddSeconds(seconds);
    }

    // Turn: whose turn it is. Turn_Clock's end passes the turn on and starts it again; Clock is each player's (a chess clock).
    // Told: what the ends said, one digit after the other (1 + the player's place).
    internal const string Game = """
        {
          "name": "Clocks", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"], "allowUndo": true,
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}, {"id": -3, "role": "West"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "North"},
                        {"id": 2, "name": "Told", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 3, "name": "Bid", "type": 0, "scope": 1, "initialValue": "1", "min": 0, "max": 9},
                        {"id": 4, "name": "Rounds", "type": 0, "scope": 0, "initialValue": "4"},
                        {"id": 5, "name": "Trump", "type": 0, "scope": 0, "initialValue": "0", "min": 0, "max": 9}],
          "timers": [{"id": 1, "name": "Turn_Clock", "time": 30}, {"id": 2, "name": "Clock", "time": "game.Rounds * 15", "each": true},
                     {"id": 3, "name": "Break", "time": "5"}, {"id": 4, "name": "Think", "time": 10, "each": true}],
          "manualTriggers": [{"id": -1, "name": "Go"}, {"id": -2, "name": "Pause"}, {"id": -3, "name": "On"}, {"id": -4, "name": "More"},
                             {"id": -5, "name": "Stop"}, {"id": -6, "name": "All clocks"}, {"id": -7, "name": "Mine off"}, {"id": -8, "name": "Mine on"},
                             {"id": -9, "name": "Ask one"}, {"id": -10, "name": "Bids"}, {"id": -11, "name": "Break"}, {"id": -12, "name": "Bids each"}],
          "rules": [
            {"description": "Go", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 16, "value": "game.Turn"}]}]},
            {"description": "Pause", "triggers": [{"id": -2, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "pause"}]}]},
            {"description": "On", "triggers": [{"id": -3, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "continue"}]}]},
            {"description": "More", "triggers": [{"id": -4, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "add"}, {"id": 20, "value": "2 * 5"}]}]},
            {"description": "Stop", "triggers": [{"id": -5, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "Turn_Clock"}, {"id": 71, "value": "stop"}]}]},
            {"description": "All clocks", "triggers": [{"id": -6, "parameters": []}], "rules": [],
             "actions": [{"id": 30, "parameters": [{"id": 70, "value": "2"}]}]},
            {"description": "Mine off", "triggers": [{"id": -7, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "2"}, {"id": 71, "value": "pause"}, {"id": 16, "value": "me"}]}]},
            {"description": "Mine on", "triggers": [{"id": -8, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "2"}, {"id": 71, "value": "continue"}, {"id": 16, "value": "me"}]}]},
            {"description": "Ask one", "triggers": [{"id": -9, "parameters": []}], "rules": [],
             "actions": [{"id": 15, "parameters": [{"id": 12, "value": "5"}, {"id": 27, "value": "Which?"}, {"id": 28, "value": "7"}, {"id": 16, "value": "me"}, {"id": 72, "value": "1"}]},
                         {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}]},
            {"description": "Bids", "triggers": [{"id": -10, "parameters": []}], "rules": [],
             "actions": [{"id": 15, "parameters": [{"id": 12, "value": "3"}, {"id": 27, "value": "How many?"}, {"id": 28, "value": "2"}, {"id": 29, "value": "every"}, {"id": 72, "value": "3"}]},
                         {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}]},
            {"description": "Break", "triggers": [{"id": -11, "parameters": []}], "rules": [],
             "actions": [{"id": 30, "parameters": [{"id": 70, "value": "3"}, {"id": 20, "value": "8"}]}]},
            {"description": "Bids each", "triggers": [{"id": -12, "parameters": []}], "rules": [],
             "actions": [{"id": 15, "parameters": [{"id": 12, "value": "3"}, {"id": 27, "value": "How many?"}, {"id": 28, "value": "2"}, {"id": 29, "value": "every"}, {"id": 72, "value": "Think"}]}]},
            {"description": "Next", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "me.next"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Told * 10 + if(me = \"North\", 1, 2)"}]},
                         {"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 16, "value": "game.Turn"}]}]},
            {"description": "Fell", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "2"}]}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Told * 10 + if(me = \"North\", 5, if(me = \"South\", 6, 7))"}]}]}
          ]
        }
        """;

    internal static (TestGame Game, Wall Wall) Started(string json = Game)
    {
        var wall = new Wall();
        var game = new TestGame(json, () => wall.Now);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Room.Timers.Time.Go(wall.Now);
        return (game, wall);
    }

    internal static void Press(TestGame game, int button, int player = -1) => game.Room.RuleService.FireTriggerIfFound(button, SeatUser.IdFor(player));

    /// <summary>So much time passes, and the timers that are over end.</summary>
    internal static void Pass(TestGame game, Wall wall, double seconds)
    {
        wall.Pass(seconds);
        game.Room.RuleService.EndTimers();
        game.Room.RuleService.TellTimerEnds();
    }

    private static string Left(TestGame game, string timer = "game.Turn_Clock", int? me = null) => game.Eval($"{timer}.left", me).ToString();

    [Fact]
    public void A_timer_that_ends_runs_its_rules_for_the_player_it_ran_for()
    {
        var (game, wall) = Started();
        Assert.Equal(("0", "false"), (Left(game), game.Eval("game.Turn_Clock.running").ToString()));
        Press(game, -1);
        Assert.Equal(("30", "true"), (Left(game), game.Eval("game.Turn_Clock.running").ToString()));
        Assert.True(game.Eval("game.Turn_Clock.player = \"North\"").AsBool());
        Pass(game, wall, 29.5);
        Assert.Equal(("1", "North"), (Left(game), game.Shown("Turn"))); // (what is left is rounded up: 0 only when it is over)
        Pass(game, wall, 0.5);
        Assert.Equal(("South", "1", "30"), (game.Shown("Turn"), game.Shown("Told"), Left(game)));
        Assert.Empty(game.Room.Notes);
        Pass(game, wall, 30);
        Assert.Equal(("West", "12"), (game.Shown("Turn"), game.Shown("Told")));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("Turn Clock ended (North)"));
    }

    [Fact]
    public void It_is_started_again_paused_continued_lengthened_and_stopped()
    {
        var (game, wall) = Started();
        Press(game, -1);
        Pass(game, wall, 20);
        Press(game, -1);
        Assert.Equal("30", Left(game));
        Pass(game, wall, 10);
        Press(game, -2);
        Pass(game, wall, 500);
        Assert.Equal(("20", "false"), (Left(game), game.Eval("game.Turn_Clock.running").ToString()));
        Press(game, -4);
        Assert.Equal(("30", "false"), (Left(game), game.Eval("game.Turn_Clock.running").ToString())); // (more time, still paused)
        Press(game, -3);
        Press(game, -4);
        Assert.Equal("40", Left(game));
        Pass(game, wall, 15);
        Press(game, -5);
        Pass(game, wall, 500);
        Assert.Equal(("0", "North", "0"), (Left(game), game.Shown("Turn"), game.Shown("Told")));
        // One that doesn't run can't be paused, continued or given time
        foreach (var button in new[] { -2, -3, -4, -5 }) Press(game, button);
        Assert.Equal("0", Left(game));
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void A_timer_each_player_has_is_a_chess_clock()
    {
        var (game, wall) = Started();
        Press(game, -6); // all three: 60 seconds each
        Assert.Equal(("60", "60"), (Left(game, "me.Clock", -1), Left(game, "South.Clock")));
        Press(game, -7, -2);
        Press(game, -7, -3);
        Pass(game, wall, 40);
        Assert.Equal(("20", "60", "20"), (Left(game, "me.Clock", -1), Left(game, "me.Clock", -2), game.Eval("game.Turn.Clock.left").ToString()));
        Press(game, -7);
        Press(game, -8, -2);
        Pass(game, wall, 60);
        Assert.Equal("6", game.Shown("Told"));
        Press(game, -8);
        Pass(game, wall, 100);
        Assert.Equal("65", game.Shown("Told"));
        Assert.Contains("every player has that timer", Assert.Throws<ExpressionException>(() => game.Eval("game.Clock.left")).Message);
        Assert.Contains("is a timer: say what of it", Assert.Throws<ExpressionException>(() => game.Eval("game.Turn_Clock > 3").AsBool()).Message);
        Assert.Contains("the game's (one for everybody)", Assert.Throws<ExpressionException>(() => game.Eval("me.Turn_Clock.left", -1)).Message);
    }

    [Fact]
    public void Two_that_end_at_once_are_told_one_after_the_other_the_first_first()
    {
        var (game, wall) = Started();
        Press(game, -11); // 8 seconds this once, not 5; no rule: it only shows the time
        Press(game, -1);
        Press(game, -6);
        Pass(game, wall, 70); // the turn clock (30), then the three clocks (60)
        Assert.Equal("1567", game.Shown("Told"));
        Assert.Equal(("0", "South"), (Left(game, "game.Break"), game.Shown("Turn")));
        Assert.Equal("30", Left(game)); // started again by the rule when its end was told
    }

    [Fact]
    public void Undo_brings_back_what_was_left_and_the_time_goes_on_from_there()
    {
        var (game, wall) = Started();
        Press(game, -1);
        Pass(game, wall, 12);
        var before = GameState.Capture(game.Room);
        Pass(game, wall, 5);
        Press(game, -5);
        Pass(game, wall, 100);
        before.Restore(game.Room);
        Assert.Equal("18", Left(game));
        Pass(game, wall, 18);
        Assert.Equal("South", game.Shown("Turn"));
        // The same picture twice: it isn't used up
        before.Restore(game.Room);
        Assert.Equal(("18", "North"), (Left(game), game.Shown("Turn")));
    }

    [Fact]
    public void A_question_with_a_time_limit_takes_the_default_for_whoever_did_not_answer()
    {
        var (game, wall) = Started();
        Press(game, -10);
        Assert.Equal("5", Left(game, "game.Break"));
        Pass(game, wall, 3);
        Assert.Null(game.Room.RuleService.Answer(-2, "6"));
        Assert.Equal(("2", "0"), (Left(game, "game.Break"), game.Shown("Told")));
        Pass(game, wall, 2);
        Assert.False(game.Room.IsAsking);
        Assert.Equal(("2", "6", "2", "1"), (Value(game, -1), Value(game, -2), Value(game, -3), game.Shown("Told")));
        Assert.Empty(game.Room.Timers.All);

        // Everyone answered: the timer the question started goes away, and nothing is told
        Press(game, -10);
        foreach (var player in new[] { -1, -2, -3 }) Assert.Null(game.Room.RuleService.Answer(player, "4"));
        Assert.Empty(game.Room.Timers.All);
        Assert.Equal("2", game.Shown("Told"));
        Pass(game, wall, 50);
        Assert.Equal(("4", "2"), (Value(game, -1), game.Shown("Told")));
    }

    [Fact]
    public void A_question_on_a_running_clock_has_what_is_left_of_it_and_leaves_it_running()
    {
        var (game, wall) = Started();
        Press(game, -1);
        Pass(game, wall, 25);
        Press(game, -9);
        Assert.Equal("5", Left(game));
        Assert.Null(game.Room.RuleService.Answer(-1, "3"));
        Assert.Equal(("5", "3", "1"), (Left(game), game.Shown("Trump"), game.Shown("Told")));

        // Nobody answers in time: the default, the rest of the rule, and then the clock's own end
        Press(game, -9);
        Pass(game, wall, 5);
        Assert.Equal(("7", "21", "South"), (game.Shown("Trump"), game.Shown("Told"), game.Shown("Turn")));
        Assert.Equal("30", Left(game));
    }

    [Fact]
    public void A_question_can_give_each_player_a_time_of_their_own()
    {
        var (game, wall) = Started();
        Press(game, -12);
        Pass(game, wall, 6);
        Assert.Null(game.Room.RuleService.Answer(-1, "9"));
        Assert.Equal(new[] { -2, -3 }, game.Room.Timers.All.Select(t => t.Owner!.Value).OrderDescending());
        Pass(game, wall, 4);
        Assert.Equal(("9", "2", "2"), (Value(game, -1), Value(game, -2), Value(game, -3)));
        Assert.Empty(game.Room.Timers.All);
    }

    [Fact]
    public void A_late_answer_never_answers_the_next_question()
    {
        var (game, _) = Started();
        Press(game, -10);
        var first = game.Room.RuleService.Asking!.Number;
        foreach (var player in new[] { -2, -3 }) game.Room.RuleService.Answer(player, "4");
        Assert.Null(game.Room.RuleService.Answer(-1, "5", first));
        Press(game, -10);
        Assert.NotEqual(first, game.Room.RuleService.Asking!.Number);
        Assert.Null(game.Room.RuleService.Answer(-1, "8", first)); // (quietly left out: nothing they did wrong)
        Assert.Contains(-1, game.Room.RuleService.Asking!.Waiting);
        Assert.Equal("5", Value(game, -1));
    }

    [Fact]
    public void A_clock_that_ends_while_other_rules_wait_is_told_when_they_are_done()
    {
        var (game, wall) = Started();
        Press(game, -1);
        Press(game, -6);
        Pass(game, wall, 28);
        Press(game, -10); // limited by Break (5 s), while Turn_Clock has 2 left
        Pass(game, wall, 3);
        Assert.True(game.Room.IsAsking);
        Assert.Equal(("North", "0", "0"), (game.Shown("Turn"), game.Shown("Told"), Left(game)));
        foreach (var player in new[] { -1, -2, -3 }) game.Room.RuleService.Answer(player, "4");
        game.Room.RuleService.TellTimerEnds();
        Assert.Equal(("South", "11"), (game.Shown("Turn"), game.Shown("Told")));

        // Lengthened meanwhile, it has not ended after all
        Pass(game, wall, 29);
        game.Room.Timers.MarkOver(-1000);
        Press(game, -4);
        Pass(game, wall, 0);
        Assert.Equal(("10", "South"), (Left(game), game.Shown("Turn")));
    }

    /// <summary>The turn clock ends while a question without a limit is open; the next one has that clock as its limit: no time is left.</summary>
    [Fact]
    public void A_question_whose_time_was_over_before_it_is_asked_takes_the_default_at_once()
    {
        var (game, wall) = Started();
        Press(game, -1);
        List<Parameter> Ask(params (int Id, string Value)[] more) =>
            new (int Id, string Value)[] { (12, "5"), (27, "Which?"), (28, "7"), (16, "South") }.Concat(more).Select(p => new Parameter { Id = p.Id, Value = p.Value }).ToList();
        game.Room.RuleService.ProcessActions(new() { new() { Id = 15, Parameters = Ask() }, new() { Id = 15, Parameters = Ask((72, "1")) } });
        Pass(game, wall, 31);
        Assert.True(game.Room.IsAsking);
        game.Room.RuleService.Answer(-2, "4");
        Assert.Equal((false, "7"), (game.Room.IsAsking, game.Shown("Trump")));
        game.Room.RuleService.TellTimerEnds();
        Assert.Equal("South", game.Shown("Turn"));
    }

    /// <summary>A step that starts a timer is a change a condition sees, as with a variable.</summary>
    [Fact]
    public void A_condition_about_a_timer_becomes_true_by_a_step()
    {
        var (game, _) = Started(Game.Replace("{\"description\": \"Go\"", "{\"description\": \"Seen\", \"triggers\": [{\"id\": 8, \"parameters\": [{\"id\": 13, \"value\": \"game.Turn_Clock.player = South\"}]}], \"rules\": [], \"actions\": [{\"id\": 7, \"parameters\": [{\"id\": 12, \"value\": \"2\"}, {\"id\": 9, \"value\": \"1\"}]}]}, {\"description\": \"Go\""));
        Assert.Contains(game.Room.Rules, r => r.Description == "Seen");
        Press(game, -1); // for North
        Assert.Equal("0", game.Shown("Told"));
        game.Room.RuleService.ProcessActions(new() { new() { Id = 30, Parameters = new() { new() { Id = 70, Value = "1" }, new() { Id = 16, Value = "South" } } } });
        Assert.Equal("1", game.Shown("Told"));
    }

    /// <summary>The question's timer has no time that can be worked out: the step fails as a whole, nobody waits for ever.</summary>
    [Fact]
    public void A_question_whose_time_cannot_be_worked_out_is_not_asked()
    {
        var (game, _) = Started(Game.Replace("\"name\": \"Break\", \"time\": \"5\"", "\"name\": \"Break\", \"time\": \"5 / (game.Rounds - 4)\""));
        Press(game, -10);
        Assert.False(game.Room.IsAsking);
        Assert.Equal("1", game.Shown("Told")); // the steps after it go on
    }

    [Fact]
    public void The_host_changes_a_time_before_the_start_and_it_stays_for_the_next_game()
    {
        var wall = new Wall();
        var game = new TestGame(Game, () => wall.Now);
        var room = game.Room;
        Assert.Null(room.SetTimerTime(1, 45));
        Assert.NotNull(room.SetTimerTime(2, 45)); // a formula says how long that one runs
        Assert.Null(room.SetTimerTime(3, 0));     // no limit
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.NotNull(room.SetTimerTime(1, 50)); // too late now
        room.Timers.Time.Go(wall.Now);
        Press(game, -1);
        Assert.Equal("45", Left(game));
        Press(game, -10);
        Pass(game, wall, 40);
        Assert.True(room.IsAsking); // no limit: the question waits
        Assert.Equal(new double?[] { 45, null, 0, 10 }, TimerView.Of(room).Select(t => t.Seconds));
        room.Restart();
        Assert.Empty(room.Timers.All);
        room.Timers.Time.Go(wall.Now);
        Press(game, -1);
        Assert.Equal("45", Left(game));
    }

    [Fact]
    public void A_clock_without_a_limit_runs_once_the_host_chooses_a_time()
    {
        var game = Game.Replace("\"name\": \"Turn_Clock\", \"time\": 30", "\"name\": \"Turn_Clock\", \"time\": 0");
        var (off, _) = Started(game);
        Press(off, -1);
        Assert.Empty(off.Room.Timers.All);

        var wall = new Wall();
        var on = new TestGame(game, () => wall.Now);
        Assert.True(TimerView.Of(on.Room).First().HostSets);
        Assert.Null(on.Room.SetTimerTime(1, 20));
        on.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        on.Room.Timers.Time.Go(wall.Now);
        Press(on, -1);
        Assert.Equal("20", Left(on));
    }

    /// <summary>Every step that starts Break says how long: the time it has itself, or one the host would choose, would change nothing.</summary>
    [Fact]
    public void A_host_is_not_asked_for_a_time_that_counts_nowhere()
    {
        var bySteps = Game.Replace(", {\"id\": 72, \"value\": \"3\"}", ""); // (it limits no question)
        var none = bySteps.Replace("\"name\": \"Break\", \"time\": \"5\"", "\"name\": \"Break\", \"time\": \"0\"");
        TimerView Break(TestGame game) => TimerView.Of(game.Room).Single(t => t.Name == "Break");

        var game = new TestGame(none);
        Assert.False(Break(game).HostSets);
        Assert.NotNull(game.Room.SetTimerTime(3, 20));

        // With a time of its own it can still be switched off, and nothing else
        var wall = new Wall();
        game = new TestGame(bySteps, () => wall.Now);
        Assert.Equal((true, true), (Break(game).HostSets, Break(game).OnlyOff));
        Assert.Contains("says how long it runs each time", game.Room.SetTimerTime(3, 20));
        Assert.Null(game.Room.SetTimerTime(3, 0));
        Assert.Equal(0, Break(game).Seconds);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Press(game, -11);
        Assert.Empty(game.Room.Timers.All);

        // As the limit of a question, or started by one step that says nothing, its own time counts
        Assert.Equal((true, false), (Break(new TestGame(Game)).HostSets, Break(new TestGame(Game)).OnlyOff));
        game = new TestGame(none.Replace("{\"id\": 70, \"value\": \"1\"}, {\"id\": 16, \"value\": \"game.Turn\"}]}]},", "{\"id\": 70, \"value\": \"Break\"}]}]},"));
        Assert.Equal((true, false), (Break(game).HostSets, Break(game).OnlyOff));
        Assert.Null(game.Room.SetTimerTime(3, 20));
    }

    [Fact]
    public void Problems_with_a_step_are_told_the_host_and_the_game_goes_on()
    {
        var (game, _) = Started(Game.Replace("""{"id": 70, "value": "Turn_Clock"}""", """{"id": 70, "value": "Clocky"}""").Replace("game.Rounds * 15", "game.Round * 15"));
        Press(game, -5);
        Press(game, -6);
        Assert.Contains(game.Room.Notes, n => n.Text.Contains("no timer \"Clocky\""));
        Assert.Contains(game.Room.Notes, n => n.Text.Contains("There is no variable named \"Round\""));
        Assert.Empty(game.Room.Timers.All);
        Press(game, -1);
        Assert.Equal("30", Left(game));
    }

    private static string Value(TestGame game, int player) => game.Room.VariableValues.Get(3, player)!;
}

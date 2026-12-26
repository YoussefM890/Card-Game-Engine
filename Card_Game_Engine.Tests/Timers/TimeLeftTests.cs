using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: rules that start when a timer has so much time left ("10 seconds left", "half of its time left").</summary>
public class TimeLeftTests
{
    /// <summary>A rule for a moment of a timer that writes a digit into Told (it changes the game).</summary>
    private static string Writes(string timer, string left, string digit, bool percent = false) => Rule(timer, left, percent,
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Told * 10 + {{digit}}"}]}""");

    /// <summary>One that only shows a message and plays a sound.</summary>
    private static string Warns(string timer, string left, bool percent = false) => Rule(timer, left, percent,
        """{"id": 20, "parameters": [{"id": 42, "value": "tick"}]}, {"id": 10, "parameters": [{"id": 9, "value": "Hurry, {me}!"}]}""");

    private static string Rule(string timer, string left, bool percent, string actions) => $$"""
        {"description": "At {{left}}", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "{{timer}}"}, {"id": 87, "value": "{{left}}"}{{(percent ? ", {\"id\": 88, \"value\": \"percent\"}" : "")}}]}],
         "actions": [{{actions}}]}
        """;

    internal static string With(string game, params string[] rules)
    {
        var json = JsonNode.Parse(game)!.AsObject();
        foreach (var rule in rules) json["rules"]!.AsArray().Add(JsonNode.Parse(rule));
        return json.ToJsonString();
    }

    private static (TestGame Game, TimerTests.Wall Wall) Started(params string[] rules) => TimerTests.Started(With(TimerTests.Game, rules));

    private static void Press(TestGame game, int button, int player = -1) => TimerTests.Press(game, button, player);
    private static void Pass(TestGame game, TimerTests.Wall wall, double seconds) => TimerTests.Pass(game, wall, seconds);
    private static string Told(TestGame game) => game.Shown("Told");
    private static string Left(TestGame game, string timer = "game.Turn_Clock") => game.Eval($"{timer}.left").ToString();

    private static void Add(TestGame game, string seconds, int timer = 1)
    {
        game.Room.RuleService.ProcessActions(new() { new() { Id = 31, Parameters = new() { new() { Id = 70, Value = $"{timer}" }, new() { Id = 71, Value = "add" }, new() { Id = 20, Value = seconds } } } });
        game.Room.RuleService.TellTimerEnds();
    }

    private static void Start(TestGame game, string seconds)
    {
        game.Room.RuleService.ProcessActions(new() { new() { Id = 30, Parameters = new() { new() { Id = 70, Value = "1" }, new() { Id = 20, Value = seconds } } } });
        game.Room.RuleService.TellTimerEnds();
    }

    [Fact]
    public void It_runs_its_rules_once_as_the_timer_comes_down_to_it()
    {
        var (game, wall) = Started(Writes("1", "10", "if(me = North, 1, 2)"), Warns("Turn_Clock", "10"));
        Press(game, -1); // 30 seconds, for North
        Pass(game, wall, 19.5);
        Assert.Equal(("0", 0), (Told(game), game.Room.PendingMessages.Count));
        Pass(game, wall, 0.5);
        Assert.Equal(("1", "10"), (Told(game), Left(game)));
        Assert.Equal("Hurry, North!", game.Room.PendingMessages.Single().Text);
        Assert.Equal("tick", game.Room.PendingSounds.Single().Sound);
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("Turn Clock has 10 seconds left (North)"));
        Pass(game, wall, 9);
        Assert.Equal(("1", 1), (Told(game), game.Room.PendingMessages.Count));
        // Its end starts it again, for South: that is another 30 seconds
        Pass(game, wall, 1);
        Pass(game, wall, 20);
        Assert.Equal(("112", 2), (Told(game), game.Room.PendingMessages.Count));
        Assert.Empty(game.Room.Notes);
    }

    /// <summary>As the builder and the game's log read it: the timer by its name.</summary>
    [Fact]
    public void It_reads_as_a_sentence()
    {
        var (game, _) = Started(Writes("1", "10", "5"), Writes("Clock", "game.Rounds * 10", "5", percent: true));
        Assert.Equal(new[] { "Turn_Clock has 10 seconds left", "Clock has game.Rounds * 10 percent left" },
            game.Room.Rules.TakeLast(2).Select(r => Sentences.Describe(r.Triggers[0], game.Room)));
        Assert.Equal("Start Turn_Clock for game.Turn", Sentences.Describe(game.Room.Rules[0].Actions[0], game.Room));
    }

    [Fact]
    public void Paused_and_continued_it_comes_at_its_time_and_not_twice()
    {
        var (game, wall) = Started(Writes("1", "10", "5"));
        Press(game, -1);
        Pass(game, wall, 15);
        Press(game, -2);
        Pass(game, wall, 100);
        Assert.Equal("0", Told(game));
        Press(game, -3);
        Pass(game, wall, 4.5);
        Assert.Equal("0", Told(game));
        Pass(game, wall, 0.5);
        Assert.Equal("5", Told(game));
        Press(game, -2); // right at 10
        Press(game, -3);
        Pass(game, wall, 5);
        Assert.Equal("5", Told(game));
    }

    [Fact]
    public void More_time_brings_the_moment_back_only_when_the_timer_is_above_it_again()
    {
        var (game, wall) = Started(Writes("1", "10", "5"));
        Press(game, -1);
        Pass(game, wall, 22);
        Assert.Equal(("5", "8"), (Told(game), Left(game)));
        Add(game, "2"); // 10: it is there, and was already
        Pass(game, wall, 3);
        Assert.Equal(("5", "7"), (Told(game), Left(game)));
        Add(game, "6"); // 13
        Pass(game, wall, 2.9);
        Assert.Equal("5", Told(game));
        Pass(game, wall, 0.1);
        Assert.Equal("55", Told(game));
    }

    [Fact]
    public void Time_taken_away_passes_every_moment_on_the_way_in_order()
    {
        var (game, wall) = Started(Writes("1", "5", "2"), Writes("1", "50", "1", percent: true));
        Press(game, -1);
        Pass(game, wall, 10);
        Add(game, "-16"); // 20 to 4
        Assert.Equal("12", Told(game));
        // While it is paused too: a step took the time
        Press(game, -1);
        Press(game, -2);
        Add(game, "-20");
        Assert.Equal(("121", "10"), (Told(game), Left(game)));
    }

    /// <summary>However late the server looks, and also when a step takes all the time away: first the moments, then the end.</summary>
    [Fact]
    public void A_moment_close_to_the_end_comes_before_it()
    {
        var (game, wall) = Started(Writes("1", "0.5", "9"), Writes("1", "5", "8"));
        Press(game, -1);
        Pass(game, wall, 30);
        Assert.Equal(("891", "South"), (Told(game), game.Shown("Turn")));
        Add(game, "-40");
        Pass(game, wall, 0);
        Assert.Equal(("891892", "West"), (Told(game), game.Shown("Turn")));
        // More time from its rule: it hasn't ended after all
        var (more, time) = Started(Rule("1", "5", false, """{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "add"}, {"id": 20, "value": "20"}]}"""));
        Press(more, -1);
        Pass(more, time, 31);
        Assert.Equal(("0", "North", "20"), (Told(more), more.Shown("Turn"), Left(more)));
        Pass(more, time, 14);
        Assert.Equal("6", Left(more));
    }

    [Theory]
    [InlineData("8", "0")]    // it never had more than 10
    [InlineData("10", "0")]   // it starts there: Start Timer is what happens then
    [InlineData("10.5", "5")]
    public void A_timer_started_with_no_more_time_than_that_does_not_come_to_it(string seconds, string told)
    {
        var (game, wall) = Started(Writes("1", "10", "5"));
        Start(game, seconds);
        Pass(game, wall, 6);
        Assert.Equal(told, Told(game));
    }

    [Fact]
    public void Percent_are_those_of_the_whole_time_its_ring_shows()
    {
        var wall = new TimerTests.Wall();
        var game = new TestGame(With(TimerTests.Game, Writes("1", "50", "5", percent: true)), () => wall.Now);
        Assert.Null(game.Room.SetTimerTime(1, 60)); // the host lets it run a minute
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Room.Timers.Time.Go(wall.Now);
        Press(game, -1);
        Pass(game, wall, 29);
        Assert.Equal("0", Told(game));
        Pass(game, wall, 1);
        Assert.Equal("5", Told(game));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("Turn Clock has 50% of its time left (North)"));
        Add(game, "20"); // 50 of 60 seconds: half of 60 again
        Pass(game, wall, 20);
        Assert.Equal("55", Told(game));
        Add(game, "50"); // 80, more than it ever had: that is its whole time now, and half of it is 40
        Pass(game, wall, 39);
        Assert.Equal("55", Told(game));
        Pass(game, wall, 1);
        Assert.Equal("555", Told(game));
    }

    [Fact]
    public void A_timer_each_player_has_comes_to_it_for_each_of_them()
    {
        var (game, wall) = Started(Writes("2", "50", "if(me = North, 1, if(me = South, 2, 3))", percent: true), Warns("2", "10"));
        Press(game, -6);    // 60 seconds each
        Press(game, -7, -2); // South's stands still
        Pass(game, wall, 30);
        Assert.Equal("13", Told(game));
        Press(game, -8, -2);
        Pass(game, wall, 20);
        Assert.Equal(new[] { "Hurry, North!", "Hurry, West!" }, game.Room.PendingMessages.Select(m => m.Text));
        Pass(game, wall, 9.9);
        Assert.Equal("13", Told(game));
        Pass(game, wall, 0.1);
        Assert.Equal("13257", Told(game)); // South's half and the ends of the two others, all at once
    }

    [Fact]
    public void How_much_may_be_a_formula()
    {
        var (game, wall) = Started(Writes("1", "game.Rounds * 3", "if(me = South, 2, 1)"));
        Press(game, -1);
        Pass(game, wall, 17);
        Assert.Equal("0", Told(game));
        Pass(game, wall, 1);
        Assert.Equal("1", Told(game));
        // Worked out as the game is then
        Press(game, -1);
        game.Room.VariableValues.Set(4, 0, "8");
        Pass(game, wall, 6);
        Assert.Equal("11", Told(game));
    }

    [Fact]
    public void A_formula_that_cannot_be_worked_out_is_told_the_host_and_the_timer_goes_on()
    {
        var (game, wall) = Started(Writes("1", "5 / (game.Rounds - 4)", "7"), Writes("1", "10", "8"));
        Press(game, -1);
        Pass(game, wall, 21);
        Assert.Equal("8", Told(game));
        Assert.Contains("how much time Turn Clock has left", Assert.Single(game.Room.Notes).Text);
        Pass(game, wall, 9);
        Assert.Equal("81", Told(game));
    }

    /// <summary>That is when a warning is needed most. What changes the game waits for the answer, as a timer's end does.</summary>
    [Fact]
    public void While_a_question_is_open_a_warning_comes_at_once_and_the_rest_after_the_answer()
    {
        var (game, wall) = Started(Writes("1", "10", "5"), Warns("1", "10"));
        Press(game, -1);
        Pass(game, wall, 15);
        Press(game, -9); // which trump? on the turn clock
        var question = game.Room.RuleService.Asking!;
        Pass(game, wall, 6);
        Assert.Equal(("Hurry, North!", "0"), (game.Room.PendingMessages.Single().Text, Told(game)));
        Assert.Same(question, game.Room.RuleService.Asking);
        Assert.Equal(new[] { -1 }, question.Waiting);
        Assert.Null(game.Room.RuleService.Answer(-1, "3"));
        Assert.Equal(("3", "1"), (game.Shown("Trump"), Told(game))); // the rest of its rule first
        Pass(game, wall, 0);
        Assert.Equal(("15", 1), (Told(game), game.Room.PendingMessages.Count));
        Pass(game, wall, 5);
        Assert.Equal(("15", 1), (Told(game), game.Room.PendingMessages.Count));
    }

    /// <summary>The question started the timer and takes it away with the answer: what it came to by then still counts.</summary>
    [Fact]
    public void A_moment_of_a_questions_own_timer_is_not_lost_with_the_answer()
    {
        var (game, wall) = Started(Writes("4", "4", "if(me = North, 7, if(me = South, 8, 9))"), Warns("4", "4"));
        Press(game, -12); // everybody bids, 10 seconds each
        Pass(game, wall, 5);
        Assert.Null(game.Room.RuleService.Answer(-2, "4")); // in time
        Pass(game, wall, 2);
        Assert.Equal(("0", 2), (Told(game), game.Room.PendingMessages.Count));
        Assert.Null(game.Room.RuleService.Answer(-1, "4"));
        Assert.Null(game.Room.RuleService.Answer(-3, "4"));
        Assert.Empty(ClockViews(game));
        game.Room.RuleService.TellTimerEnds();
        Assert.Equal("79", Told(game));
        Assert.Empty(game.Room.Timers.All);
        // Nobody answers: the same, after the default answers (its end does nothing here)
        Press(game, -12);
        Pass(game, wall, 11);
        Assert.Equal(("79789", 5), (Told(game), game.Room.PendingMessages.Count));
        Assert.Empty(game.Room.Timers.All);
    }

    private static List<Card_Game_Engine.Engine.Timers.ClockView> ClockViews(TestGame game) => Card_Game_Engine.Engine.Timers.ClockView.Of(game.Room, -1);

    /// <summary>A rule that shows something, run beside a question, sets no other rule off: nothing changed.</summary>
    [Fact]
    public void A_warning_beside_a_question_sets_nothing_off()
    {
        var (game, wall) = Started(Warns("1", "10"),
            """{"description": "Always", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Told < 3 and game.Turn_Clock.left < 11"}, {"id": 11, "value": "1"}]}], "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}]}""");
        Press(game, -1);
        Press(game, -9);
        Pass(game, wall, 21);
        Assert.Equal((1, "0"), (game.Room.PendingMessages.Count, Told(game)));
    }

    [Fact]
    public void Undo_brings_the_moment_back()
    {
        var (game, wall) = Started(Writes("1", "10", "5"));
        Press(game, -1);
        Pass(game, wall, 15);
        var before = GameState.Capture(game.Room);
        Pass(game, wall, 6);
        var after = GameState.Capture(game.Room);
        Assert.Equal("5", Told(game));
        before.Restore(game.Room);
        Assert.Equal("0", Told(game));
        Pass(game, wall, 5);
        Assert.Equal("5", Told(game));
        after.Restore(game.Room); // 9 left, told
        Pass(game, wall, 3);
        Assert.Equal("5", Told(game));
    }

    [Fact]
    public void Rules_that_always_turn_the_timer_back_are_stopped()
    {
        var (game, wall) = Started(Rule("1", "10", false, """
            {"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 20, "value": "12"}]}, {"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "add"}, {"id": 20, "value": "-5"}]}
            """));
        Press(game, -1);
        Pass(game, wall, 21);
        Assert.Equal("7", Left(game));
        Assert.Contains("keeps turning the timer back", Assert.Single(game.Room.Notes).Text);
        // One second more each time is a clock that never ends, not a loop
        var (slow, time) = Started(Rule("1", "10", false, """{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "add"}, {"id": 20, "value": "1"}]}"""));
        Press(slow, -1);
        Pass(slow, time, 20);
        for (var i = 0; i < 200; i++) Pass(slow, time, 1);
        Assert.Equal("11", Left(slow));
        Assert.Empty(slow.Room.Notes);
    }

    [Fact]
    public void What_came_while_the_rules_waited_is_told_as_it_came()
    {
        var (game, wall) = Started(Writes("2", "50", "if(me = North, 7, 8)", percent: true));
        Press(game, -6);     // three clocks of 60
        Press(game, -7, -2);
        Press(game, -7, -3); // only North's runs
        Pass(game, wall, 5);
        Press(game, -1);     // the turn clock (30) ends after 35, North's half is at 30
        Press(game, -10);    // everybody bids; no limit left on it
        game.Room.Timers.Stop(3, null);
        Pass(game, wall, 45);
        Assert.Equal("0", Told(game));
        foreach (var player in new[] { -1, -2, -3 }) game.Room.RuleService.Answer(player, "4");
        game.Room.RuleService.TellTimerEnds();
        Assert.Equal("171", Told(game)); // the bids' own step, North's half, the turn clock's end
    }

    // ---- the room's clock

    private sealed class Table
    {
        public Table(string json)
        {
            var rooms = new RoomsService(new ConfigurationBuilder().Build());
            var id = rooms.CreateRoom("host", "Hanna");
            Room = rooms.GetRoomById(id)!;
            Room.UseClock(() => Wall.Now);
            Room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
            Room.AssignPlayerToUser("host", -1);
            Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            Clocks = new RoomClocks(rooms, room => { Published++; RoomClocks.Pace(Room, Acting); return Task.CompletedTask; });
        }

        public int[] Acting { get; set; } = { -1 };
        public TimerTests.Wall Wall { get; } = new();
        public Room Room { get; }
        public RoomClocks Clocks { get; }
        public int Published { get; private set; }
        public double? Wait => RoomClocks.WaitTime(Room)?.TotalMilliseconds;
        public string Told => Room.VariableValues.Get(2, 0)!;

        public void Press(int button)
        {
            Room.RuleService.FireTriggerIfFound(button, SeatUser.IdFor(-1));
            RoomClocks.Pace(Room, Acting);
        }

        public async Task Pass(double seconds)
        {
            Wall.Pass(seconds);
            await Clocks.Due(Room);
        }
    }

    [Fact]
    public async Task The_room_wakes_for_it_when_the_clock_shows_that_time()
    {
        var table = new Table(With(TimerTests.Game, Writes("1", "10", "5"), Warns("1", "25")));
        table.Press(-1);
        Assert.Equal(5005, table.Wait);
        table.Room.AnimationBusyUntil = table.Wall.Now.AddSeconds(2); // cards still move
        RoomClocks.Pace(table.Room, table.Acting);
        Assert.Equal(7005, table.Wait);
        await table.Pass(6.9);
        Assert.Equal(0, table.Published);
        await table.Pass(0.105);
        Assert.Equal((1, 1), (table.Published, table.Room.PendingMessages.Count));
        await table.Pass(15);
        Assert.Equal((2, "5"), (table.Published, table.Told));
        Assert.Equal(10000 - 5 + RoomClocks.Grace + 5, table.Wait!.Value, 3); // its end is next
        table.Press(-2);
        Assert.Null(table.Wait);
    }

    /// <summary>A rule that must wait for an answer doesn't wake the room again and again.</summary>
    [Fact]
    public async Task What_waits_for_an_answer_is_not_waited_for()
    {
        var table = new Table(With(TimerTests.Game, Writes("1", "10", "5")));
        table.Press(-1);
        table.Press(-9);
        Assert.Equal(20005, table.Wait);
        await table.Pass(20.005);
        Assert.Equal((0, "0"), (table.Published, table.Told));
        Assert.True(table.Wait > 10000);
    }

    [Fact]
    public async Task It_comes_also_when_nobody_can_do_anything_or_is_there()
    {
        var table = new Table(With(TimerTests.Game, Writes("1", "10", "5"), Warns("1", "10"))) { Acting = Array.Empty<int>() };
        table.Press(-1);
        table.Room.Users.Clear();
        await table.Pass(20.005);
        Assert.Equal((1, "5"), (table.Published, table.Told));
    }

    [Fact]
    public void The_debugger_stops_in_its_rules_but_not_in_a_warning_beside_a_question()
    {
        var (game, wall) = Started(Writes("1", "10", "5"), Warns("1", "20"));
        Press(game, -1);
        Press(game, -9);
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Pass(game, wall, 11);
        Assert.Equal((1, true), (game.Room.PendingMessages.Count, game.Room.IsAsking));
        game.Room.Debugger = null;
        game.Room.RuleService.Answer(-1, "3");
        game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Pass(game, wall, 10);
        Assert.Equal((true, "1"), (game.Room.IsDebugPaused, Told(game)));
        game.Room.RuleService.Continue();
        Assert.Equal("15", Told(game));
    }

    // ---- where no time passes by itself

    // 10 seconds for a turn; with 4 left the player loses a point. Play gives one.
    private static JsonObject Quick()
    {
        var json = JsonNode.Parse(TimersWithoutTimeTests.Game)!.AsObject();
        json["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 5, "name": "Late", "type": 0, "scope": 0, "initialValue": "0"}"""));
        json["rules"]!.AsArray().Add(JsonNode.Parse("""
            {"description": "Late", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "1"}, {"id": 87, "value": "4"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}]}
            """));
        json["tests"]!.AsArray().Add(JsonNode.Parse("""{"name": "Late first", "kind": 0, "formula": "game.Late >= game.Slow"}"""));
        return json;
    }

    private static CreateGame Read(JsonNode json) => json.Deserialize<CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    [Fact]
    public void Simulate_plays_acting_after_the_moment_and_not_acting_at_all()
    {
        var report = Simulator.Run(Read(Quick()), new SimulationOptions(60, 200, 60, Seed: 3));
        Assert.Equal(60, report.Finished);
        Assert.True(report.Tests.Single(t => t.Name == "Late first").Passed);
        int Fired(string rule) => report.Rules.Single(r => r.Description == rule).Fired;
        Assert.True(Fired("Too slow") > 5, $"too slow {Fired("Too slow")}");
        Assert.True(Fired("Late") > Fired("Too slow") + 5, $"late {Fired("Late")}, too slow {Fired("Too slow")}");
        var quick = Simulator.Run(Read(Quick()), new SimulationOptions(60, 200, 60, Seed: 3, TimeRunsOut: false));
        Assert.Equal(0, quick.Rules.Single(r => r.Description == "Late").Fired);
    }

    [Fact]
    public void Nobody_can_do_anything_until_the_moment()
    {
        // Play opens only with 4 seconds left
        var json = Quick();
        json["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 6, "name": "Open", "type": 0, "scope": 0, "initialValue": "0"}"""));
        json["manualTriggers"]![0]!["availableWhen"] = "game.Turn = me and game.Open = 1";
        JsonNode Open(int value) => JsonNode.Parse($$"""{"id": 6, "parameters": [{"id": 12, "value": "6"}, {"id": 9, "value": "{{value}}"}]}""")!;
        json["rules"]![4]!["actions"]!.AsArray().Add(Open(1));
        json["rules"]![1]!["actions"]!.AsArray().Add(Open(0));
        var report = Simulator.Run(Read(json), new SimulationOptions(20, 200, 60, Seed: 3, TimeRunsOut: false));
        Assert.Equal(20, report.Finished);
        Assert.Equal(0, report.Rules.Single(r => r.Description == "Too slow").Fired);

        // ...and a bot that looks ahead goes past it too, while the real game stays where it is
        var wall = new TimerTests.Wall();
        var game = new TestGame(json.ToJsonString(), () => wall.Now);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Room.Timers.Time.Go(wall.Now);
        wall.Pass(3);
        var pretend = new PretendGame(game.Room, new Random(1));
        GameState.Capture(game.Room).Restore(pretend.Room);
        pretend.Play(-2, 200, CancellationToken.None);
        Assert.True(pretend.Room.Ended);
        Assert.Equal((7000, 10000), (game.Room.Timers.Of(1, null)!.LeftAt(game.Room.Timers.Time.Now), game.Room.Timers.Of(1, null)!.Told));
    }

    /// <summary>A clock that is always given more time never ends: a test game stops at its limit instead of hanging.</summary>
    [Fact]
    public void A_clock_that_never_ends_does_not_hang_a_test_game()
    {
        var json = Quick();
        json["rules"]![4]!["actions"]!.AsArray().Add(JsonNode.Parse("""{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "add"}, {"id": 20, "value": "3"}]}"""));
        json["manualTriggers"]![0]!["availableWhen"] = "false";
        var report = Simulator.Run(Read(json), new SimulationOptions(2, 100, 20, Seed: 3));
        Assert.Equal((0, 2), (report.Finished, report.HitMoveCap));
    }
}

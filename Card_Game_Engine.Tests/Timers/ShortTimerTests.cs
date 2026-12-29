using System.Diagnostics;
using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.61: timers of less than a second, the beat of a game that goes on by itself (Snake moves every 0.3 seconds).</summary>
public class ShortTimerTests
{
    // Step ends every TIME seconds, counts and starts itself again; after 40 steps the game is over. Steer counts too.
    // Ask: a question Step limits. Clock is a timer like those before. (Nobody moves the card: all a bot can do is steer.)
    private const string Game = """
        {
          "name": "Beat", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
          "permissions": {"denyByDefault": true, "entries": []},
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Steps", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 2, "name": "Steered", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 3, "name": "Pick", "type": 0, "scope": 0, "initialValue": "1", "min": 1, "max": 3}],
          "timers": [{"id": 1, "name": "Step", "time": "TIME", "place": "middle", "lastSound": "bell"}, {"id": 2, "name": "Clock", "time": 30}],
          "manualTriggers": [{"id": -1, "name": "Steer", "visibleTo": [-1, -2]}, {"id": -2, "name": "Ask", "visibleTo": [-1], "availableWhen": "game.Steps < 0"}],
          "rules": [
            {"description": "Start", "triggers": [{"id": 0, "parameters": []}], "rules": [], "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}]}]},
            {"description": "Next step", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "game.Steps + 1"}]}, {"id": 30, "parameters": [{"id": 70, "value": "1"}]}]},
            {"description": "Steer", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Steered + 1"}]}]},
            {"description": "Ask", "triggers": [{"id": -2, "parameters": []}], "rules": [],
             "actions": [{"id": 31, "parameters": [{"id": 70, "value": "1"}, {"id": 71, "value": "stop"}]},
                         {"id": 15, "parameters": [{"id": 12, "value": "3"}, {"id": 27, "value": "Which?"}, {"id": 16, "value": "me"}, {"id": 72, "value": "1"}]}]},
            {"description": "Over", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Steps >= 40"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 45, "value": "North"}]}]}
          ]
        }
        """;

    private static string Every(string seconds) => Game.Replace("TIME", seconds);

    private static CreateGame Read(string json) => JsonSerializer.Deserialize<CreateGame>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    /// <summary>A room with its clocks, on a wall clock moved by hand.</summary>
    private sealed class Table
    {
        public Table(string seconds)
        {
            var rooms = new RoomsService(new ConfigurationBuilder().Build());
            Room = rooms.GetRoomById(rooms.CreateRoom("host", "Hanna"))!;
            Room.UseClock(() => Wall.Now);
            Room.LoadGame(Read(Every(seconds)));
            Room.AssignPlayerToUser("host", -1);
            Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            Clocks = new RoomClocks(rooms, room => Sent(room, false), room => Sent(room, true));
            RoomClocks.Pace(Room, new[] { -1 });
        }

        public TimerTests.Wall Wall { get; } = new();
        public Room Room { get; }
        public RoomClocks Clocks { get; }

        /// <summary>How long the cards of each step move.</summary>
        public double Moves { get; set; }

        /// <summary>What was told: b a beat, t anything else.</summary>
        public string Told { get; private set; } = "";
        public int Steps => int.Parse(Room.VariableValues.Get(1, 0)!);
        public double Wait => Math.Round(RoomClocks.WaitTime(Room)!.Value.TotalMilliseconds, 3) - 5;

        private Task Sent(Room room, bool beat)
        {
            Told += beat ? "b" : "t";
            room.AnimationBusyUntil = Wall.Now.AddSeconds(Moves);
            RoomClocks.Pace(room, new[] { -1 });
            return Task.CompletedTask;
        }

        /// <summary>The room wakes when it should, so many seconds late.</summary>
        public async Task Wake(double late = 0)
        {
            Wall.Pass(Wait / 1000 + late);
            await Clocks.Due(Room);
        }
    }

    [Fact]
    public async Task It_keeps_an_even_pace_however_late_each_end_is_told()
    {
        var table = new Table("0.3");
        var start = table.Wall.Now;
        for (var i = 0; i < 20; i++) await table.Wake(late: i % 3 * 0.02);
        Assert.Equal((20, new string('b', 20)), (table.Steps, table.Told));
        Assert.Equal(6000 + 20, (table.Wall.Now - start).TotalMilliseconds, 1.0); // (the last one came 0.02 late)
    }

    /// <summary>The server was busy for a second: the steps that were missed are left out, and none comes at once after the other.</summary>
    [Fact]
    public async Task After_a_hold_up_it_does_not_rush()
    {
        var table = new Table("0.3");
        await table.Wake(late: 1);
        Assert.Equal((1, 150), (table.Steps, table.Wait));
        await table.Wake();
        Assert.Equal((2, 300), (table.Steps, table.Wait));
    }

    [Fact]
    public async Task The_time_stands_while_the_cards_of_a_step_move()
    {
        var table = new Table("0.3") { Moves = 1 };
        await table.Wake();
        Assert.Equal(1300, table.Wait);
        await table.Wake();
        Assert.Equal((2, 1300), (table.Steps, table.Wait));
    }

    /// <summary>Only what a short timer's own end starts is short of a few milliseconds: whatever else starts one starts it now.</summary>
    [Fact]
    public async Task Started_by_anything_else_it_begins_now()
    {
        var table = new Table("0.3");
        table.Wall.Pass(0.2);
        table.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Equal(300, table.Wait);
        table.Room.Timers.Stop(1, null);
        table.Room.Timers.Start(table.Room.Timer(2)!, null, null, 1);
        Assert.Equal(1750, table.Wait); // (a timer of a second or more is what it was, with its grace)
        await table.Wake();
        Assert.Equal("t", table.Told);
    }

    [Theory]
    [InlineData("0.05", 200)]
    [InlineData("0.2", 200)]
    [InlineData("0,25", 250)]
    [InlineData("0.99", 990)]
    [InlineData("1", 1750)]
    [InlineData("0.05 * 5", 250)]
    [InlineData("if(game.Steps > 3, 0.1, 0.5)", 500)]
    public void It_runs_as_long_as_the_game_says_but_no_shorter_than_the_least(string time, double told) => Assert.Equal(told, new Table(time).Wait);

    /// <summary>
    /// Nobody can read tenths of a second: no player gets a short timer, whatever place and sound it has. On a question it limits
    /// it is a clock like any other, with its grace.
    /// </summary>
    [Fact]
    public void It_is_shown_nowhere_but_on_a_question_it_limits()
    {
        var table = new Table("0.3");
        Assert.Empty(ClockView.Of(table.Room, -1));
        Assert.Equal((300, null), (RoomClocks.NextEnd(table.Room), RoomClocks.NextEnd(table.Room, -1)));
        table.Room.RuleService.FireTriggerIfFound(-2, SeatUser.IdFor(-1));
        Assert.True(table.Room.IsAsking);
        Assert.True(ClockView.Of(table.Room, -1).Single().ForMe);
        Assert.Empty(ClockView.Of(table.Room, -2));
        Assert.Equal((1050, 300), (table.Wait, RoomClocks.NextEnd(table.Room, -1)));
        table.Room.Timers.Start(table.Room.Timer(2)!, null, null, 1);
        Assert.Equal(2, ClockView.Of(table.Room, -1).Count);
    }

    [Fact]
    public void The_host_is_not_asked_for_it()
    {
        TimerDefinition Of(string time) => new() { Id = 1, Name = "Step", Time = time };
        Assert.Equal(new[] { false, false, true, true, true }, new[] { "0.3", "0.99", "1", "30", "0" }.Select(t => Of(t).HostMaySet));
        var room = new Table("0.3").Room;
        room.End("Over", "");
        Assert.Equal("The time of that timer can't be changed.", room.SetTimerTime(1, 5));
        Assert.Equal((null, "Clock: choose a second or more, or no limit."), (room.SetTimerTime(2, 5), room.SetTimerTime(2, 0.3)));
    }

    // ---- one room doesn't keep the server from the others

    [Fact]
    public void After_its_clocks_told_it_something_a_room_rests()
    {
        Assert.Equal(new double[] { 50, 50, 200, 1000 }, new[] { 0, 20, 100, 9000 }.Select(work => RoomClocks.RestAfter(TimeSpan.FromMilliseconds(work)).TotalMilliseconds));
    }

    [Fact]
    public async Task A_heavy_room_gets_slower_itself()
    {
        var rooms = new RoomsService(new ConfigurationBuilder().Build());
        var room = rooms.GetRoomById(rooms.CreateRoom("host", "Hanna"))!;
        room.LoadGame(Read(Every("0.2")));
        room.AssignPlayerToUser("host", -1);
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        RoomClocks? clocks = null;
        var rests = new List<double>();
        var done = new TaskCompletionSource();
        var since = new Stopwatch();
        clocks = new RoomClocks(rooms, room =>
        {
            if (since.IsRunning) rests.Add(since.Elapsed.TotalMilliseconds);
            if (rests.Count >= 4) done.TrySetResult();
            Thread.Sleep(150); // the work
            RoomClocks.Pace(room, new[] { -1 });
            clocks!.Plan(room);
            since.Restart();
            return Task.CompletedTask;
        });
        RoomClocks.Pace(room, new[] { -1 });
        clocks.Plan(room);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(30));
        rooms.RemoveUserIfInRoom("host");
        Assert.All(rests, rest => Assert.True(rest > 280, $"worked again after {rest} ms"));
    }

    // ---- bots

    /// <summary>Each step makes the bots look at the table again. They still get to act: a step is nothing they start over for.</summary>
    [Theory]
    [InlineData("easy")]
    [InlineData("medium")]
    public async Task Bots_act_while_it_goes_on(string level)
    {
        using var table = new MomentWhileSendingTests.Room_(Every("0.2"), realTime: true);
        var bot = new BotSeat(-2) { DelaySeconds = 0.6, Level = level };
        table.Room.Bots.Add(bot);
        await table.Do(() => { });
        for (var i = 0; i < 700 && Number(2) < 2; i++) await Task.Delay(10);
        var (steps, steered) = (Number(1), Number(2));
        Assert.True(steered >= 2, $"the bot acted {steered} times in {steps} steps");
        Assert.True(steps >= 4, $"the bot acted {steered} times in {steps} steps"); // (after its own delay, not hurried by each step)

        int Number(int variable) => int.Parse(table.Room.VariableValues.Get(variable, 0)!);
    }

    /// <summary>A timer of a second that is shown nowhere ends sooner than a bot with its usual delay acts: it is a beat like the short ones.</summary>
    [Theory]
    [InlineData("easy")]
    [InlineData("hard")]
    public async Task Bots_act_beside_a_hidden_timer_that_is_quicker_than_they_are(string level)
    {
        using var table = new MomentWhileSendingTests.Room_(Every("1").Replace("\"place\": \"middle\", \"lastSound\": \"bell\"", "\"place\": \"hidden\""), realTime: true);
        table.Room.Bots.Add(new BotSeat(-2) { DelaySeconds = 1.5, Level = level });
        await table.Do(() => { });
        for (var i = 0; i < 2300 && Number(2) < 2; i++) await Task.Delay(10); // (Hard practises the game before its first move)
        var (steps, steered) = (Number(1), Number(2));
        Assert.True(steered >= 2 && steps >= 2, $"the bot acted {steered} times in {steps} steps");

        int Number(int variable) => int.Parse(table.Room.VariableValues.Get(variable, 0)!);
    }

    [Fact]
    public void A_bot_is_not_hurried_by_it()
    {
        var table = new Table("0.3");
        Assert.Equal(1500, Math.Round(BotService.WaitOf(table.Room, new BotSeat(-2)).TotalMilliseconds));
    }

    // ---- where no time passes by itself

    /// <summary>A bot takes a second and a half for a move, so the game takes five steps of 0.3 seconds meanwhile, on average.</summary>
    [Fact]
    public void Simulate_lets_it_go_on_between_two_moves()
    {
        // (every event but the 40 steps of a game is something a bot did)
        double StepsBetween(string seconds)
        {
            var report = Simulator.Run(Read(Every(seconds)), new SimulationOptions(60, 400, 60, Seed: 3));
            Assert.Equal(60, report.Finished);
            return 60 * 40.0 / (report.Moves.Sum() - 60 * 40);
        }

        Assert.InRange(StepsBetween("0.3"), 4.2, 5.8);
        Assert.InRange(StepsBetween("0.9"), 1.4, 2);
    }

    [Fact]
    public void So_do_the_games_a_bot_plays_in_its_head()
    {
        var table = new Table("0.3");
        var pretend = new PretendGame(table.Room, new Random(1));
        GameState.Capture(table.Room).Restore(pretend.Room);
        pretend.Play(-2, 500, CancellationToken.None);
        Assert.True(pretend.Room.Ended);
        Assert.InRange(int.Parse(pretend.Room.VariableValues.Get(2, 0)!), 3, 20);
        Assert.Equal(0, table.Steps);
    }
}

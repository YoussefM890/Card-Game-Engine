using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: when the time of a room passes and when it stands still, and what is told when a timer's time is over.</summary>
public class RoomClockTests
{
    private sealed class Table
    {
        public Table(string? json = null)
        {
            Rooms = new RoomsService(new ConfigurationBuilder().Build());
            var id = Rooms.CreateRoom("host", "Hanna");
            Rooms.JoinRoom(id, "ann", "Ann");
            Room = Rooms.GetRoomById(id)!;
            Room.UseClock(() => Wall.Now);
            Room.LoadGame(System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(json ?? TimerTests.Game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
            Room.AssignPlayerToUser("host", -1);
            Room.AssignPlayerToUser("ann", -2);
            Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            Clocks = new RoomClocks(Rooms, room => { Published++; Pace(-1); return Task.CompletedTask; });
        }

        public TimerTests.Wall Wall { get; } = new();
        public RoomsService Rooms { get; }
        public Room Room { get; }
        public RoomClocks Clocks { get; }
        public int Published { get; private set; }

        public void Pace(params int[] acting) => RoomClocks.Pace(Room, acting);
        public double Left => Room.Timers.All.Single().LeftAt(Room.Timers.Time.Now) / 1000;
        public void Go() => Room.RuleService.FireTriggerIfFound(-1, SeatUser.IdFor(-1));
        public string Turn => Room.GetPlayer(int.Parse(Room.VariableValues.Get(1, 0)!))!.Role;
    }

    [Fact]
    public void Time_does_not_pass_while_cards_move()
    {
        var table = new Table();
        table.Go();
        table.Room.AnimationBusyUntil = table.Wall.Now.AddSeconds(4);
        table.Pace(-1);
        Assert.Equal(34000, RoomClocks.NextEnd(table.Room));
        Assert.Equal(4000, ClockView.Of(table.Room, -1).Single().StartsIn);
        table.Wall.Pass(3);
        Assert.Equal((30, 1000), (table.Left, table.Room.Timers.Time.StartsIn));
        // Another change while they still move: what is left stays the same
        table.Pace(-1);
        table.Wall.Pass(11);
        Assert.Equal((20, 20000), (table.Left, RoomClocks.NextEnd(table.Room)));
        table.Room.AnimationBusyUntil = table.Wall.Now.AddSeconds(2);
        table.Pace(-1);
        table.Wall.Pass(5);
        Assert.Equal(17, table.Left);
    }

    [Fact]
    public async Task The_rules_hear_of_an_end_a_little_later_so_what_was_done_in_time_still_counts()
    {
        var table = new Table();
        table.Go();
        table.Pace(-1);
        table.Wall.Pass(30.5);
        Assert.Equal(0, table.Left);
        await table.Clocks.Due(table.Room);
        Assert.Equal((0, "North"), (table.Published, table.Turn));
        // The last move is still on its way and starts the clock again: nothing ended
        table.Go();
        table.Wall.Pass(1);
        await table.Clocks.Due(table.Room);
        Assert.Equal((0, "North"), (table.Published, table.Turn));
        table.Wall.Pass(29.8);
        await table.Clocks.Due(table.Room);
        Assert.Equal((1, "South", 30), (table.Published, table.Turn, table.Left));
    }

    [Fact]
    public void Time_stands_still_while_the_game_waits_for_somebody_who_is_not_here()
    {
        var table = new Table();
        table.Go();
        table.Pace(-1);
        table.Wall.Pass(10);
        table.Rooms.RemoveUserIfInRoom("ann");
        table.Pace(-2); // only South, who left, could do something
        table.Wall.Pass(600);
        Assert.Equal((20, null), (table.Left, RoomClocks.NextEnd(table.Room)));
        Assert.Null(ClockView.Of(table.Room, -1).Single().StartsIn);
        table.Pace(-1, -2); // North can go on
        table.Wall.Pass(5);
        table.Room.Bots.Add(new BotSeat(-2)); // a bot plays on for South
        table.Pace(-2);
        table.Wall.Pass(5);
        Assert.Equal(10, table.Left);
        table.Pace(); // nobody can do anything: only the time can move the game on
        table.Wall.Pass(5);
        Assert.Equal(5, table.Left);
    }

    [Fact]
    public void Time_stands_still_before_the_start_after_the_end_and_when_the_bots_are_stopped()
    {
        var table = new Table();
        table.Go();
        table.Pace(-1);
        table.Wall.Pass(10);
        table.Room.BotMoveLimit = 5;
        table.Room.AutoBotMovesInARow = 5;
        table.Pace(-1);
        table.Wall.Pass(100);
        Assert.Equal(20, table.Left);
        table.Room.AutoBotMovesInARow = 0;
        table.Pace(-1);
        table.Wall.Pass(1);
        table.Room.End("Over", "");
        table.Pace(-1);
        table.Wall.Pass(100);
        Assert.Equal((19, null), (table.Left, RoomClocks.NextEnd(table.Room)));
        table.Room.LoadGame(table.Room.SavedGame!);
        Assert.Empty(table.Room.Timers.All);
        table.Pace();
        Assert.True(table.Room.Timers.Time.Stands);
    }

    [Fact]
    public void Time_stands_still_in_the_debugger()
    {
        var table = new Table();
        table.Go();
        table.Pace(-1);
        table.Wall.Pass(10);
        table.Room.Debugger = new Card_Game_Engine.Engine.Running.DebugSession { Mode = Card_Game_Engine.Engine.Running.DebugModeEnum.Step };
        table.Room.RuleService.FireTriggerIfFound(-11, SeatUser.IdFor(-1));
        Assert.True(table.Room.IsDebugPaused);
        table.Pace(-1);
        table.Wall.Pass(100);
        Assert.Equal(20, table.Room.Timers.Of(1, null)!.LeftAt(table.Room.Timers.Time.Now) / 1000);
    }

    [Fact]
    public async Task Everybody_reads_the_result_when_the_time_of_a_question_ends()
    {
        var table = new Table();
        table.Room.RuleService.FireTriggerIfFound(-10, SeatUser.IdFor(-1)); // three bids, 5 seconds
        table.Pace(-1, -2);
        Assert.True(ClockView.Of(table.Room, -1).Single().ForMe);
        Assert.False(ClockView.Of(table.Room, null).Single().ForMe);
        Assert.Null(table.Room.RuleService.Answer(-1, "8"));
        Assert.False(ClockView.Of(table.Room, -1).Single().ForMe);
        table.Wall.Pass(5.8);
        await table.Clocks.Due(table.Room);
        Assert.Equal((1, false), (table.Published, table.Room.IsAsking));
        Assert.Equal(("8", "2"), (table.Room.VariableValues.Get(3, -1), table.Room.VariableValues.Get(3, -2)));
    }

    /// <summary>Bots (or quick people) who go on acting don't put an end off: only what is left of the grace is waited for.</summary>
    [Fact]
    public void Acting_on_does_not_put_an_end_off()
    {
        var table = new Table();
        table.Go();
        table.Pace(-1);
        var usual = new BotSeat(-3) { DelaySeconds = 1 };
        Assert.Equal((30755, 1000), (RoomClocks.WaitTime(table.Room)!.Value.TotalMilliseconds, Math.Round(BotService.WaitOf(table.Room, usual).TotalMilliseconds)));
        table.Wall.Pass(29);
        Assert.Equal(500, Math.Round(BotService.WaitOf(table.Room, usual).TotalMilliseconds)); // before the time is over
        table.Wall.Pass(1.5);
        Assert.Equal((255, 1000), (RoomClocks.WaitTime(table.Room)!.Value.TotalMilliseconds, Math.Round(BotService.WaitOf(table.Room, usual).TotalMilliseconds)));
    }

    /// <summary>
    /// A timer that is shown nowhere is told to nobody (no browser can let it tick), or, when the game gives its last seconds a
    /// sound, to the player it runs for, who hears it. Only a bot on that seat plays by it.
    /// </summary>
    [Fact]
    public void A_timer_shown_nowhere_stays_secret()
    {
        var table = new Table(TimerTests.Game.ReplaceLineEndings("\n").Replace("\"name\": \"Turn_Clock\"", "\"place\": \"hidden\", \"name\": \"Turn_Clock\""));
        Assert.Equal(TimerPlaces.Hidden, TimerPlaces.Of(table.Room.TimerDefinitions[0]));
        table.Go(); // for North
        table.Pace(-1);
        table.Wall.Pass(29);
        Assert.Empty(ClockView.Of(table.Room, -1));
        table.Room.TimerDefinitions[0].LastSound = "bell";
        Assert.Single(ClockView.Of(table.Room, -1));
        Assert.Empty(ClockView.Of(table.Room, -2));
        Assert.Empty(ClockView.Of(table.Room, null));
        Assert.Equal((1000, null, 1000), (RoomClocks.NextEnd(table.Room), RoomClocks.NextEnd(table.Room, -3), RoomClocks.NextEnd(table.Room, -1)));
        Assert.Equal((500, 1500), (Math.Round(BotService.WaitOf(table.Room, new BotSeat(-1) { DelaySeconds = 1.5 }).TotalMilliseconds),
            Math.Round(BotService.WaitOf(table.Room, new BotSeat(-3) { DelaySeconds = 1.5 }).TotalMilliseconds)));
    }

    /// <summary>
    /// v0.61: nobody can hurry to be in time for a timer they don't know of, so one that is shown nowhere ends exactly on time. One
    /// that is seen, or heard in its last seconds, waits a moment for what is still on its way.
    /// </summary>
    [Theory]
    [InlineData("\"place\": \"hidden\", ", 30000)]
    [InlineData("\"place\": \"hidden\", \"lastSound\": \"none\", ", 30000)]
    [InlineData("\"place\": \"hidden\", \"lastSound\": \"bell\", ", 30750)]
    [InlineData("\"place\": \"middle\", ", 30750)]
    [InlineData("", 30750)]
    public async Task A_timer_nobody_knows_of_ends_exactly_on_time(string settings, double told)
    {
        var table = new Table(TimerTests.Game.ReplaceLineEndings("\n").Replace("\"name\": \"Turn_Clock\"", settings + "\"name\": \"Turn_Clock\""));
        table.Go(); // for North
        table.Pace(-1);
        Assert.Equal(told + 5, Math.Round(RoomClocks.WaitTime(table.Room)!.Value.TotalMilliseconds, 3));
        table.Wall.Pass(told / 1000 - 0.01);
        await table.Clocks.Due(table.Room);
        Assert.Equal((0, "North"), (table.Published, table.Turn));
        table.Wall.Pass(0.015); // (it wakes 5 ms later)
        await table.Clocks.Due(table.Room);
        Assert.Equal(1, table.Published);
        Assert.NotEqual("North", table.Turn);
    }

    /// <summary>One that is shown nowhere is a clock like any other on the question it limits, for who is asked, until they answered.</summary>
    [Fact]
    public void A_hidden_timer_is_seen_on_the_question_it_limits()
    {
        var (game, _) = TimerTests.Started(VoteTests.Game.Replace("\"time\": 20", "\"time\": 20, \"place\": \"hidden\"").Replace("SETTINGS", "{\"id\": 12, \"value\": \"1\"}, {\"id\": 72, \"value\": \"1\"}"));
        TimerTests.Press(game, -1);
        bool Told(int player) => ClockView.Of(game.Room, player) is [{ ForMe: true }];
        Assert.Equal((false, true, true), (Told(-1), Told(-2), Told(-3)));
        game.Room.RuleService.Answer(-2, "false");
        Assert.Equal((false, false, true), (Told(-1), Told(-2), Told(-3)));
    }

    /// <summary>What browsers still play when the game starts again (or a step is taken back) is waited for: time begins after it.</summary>
    [Fact]
    public void A_new_game_begins_when_the_last_ones_show_is_over()
    {
        var table = new Table();
        var busy = DateTime.UtcNow.AddSeconds(6);
        table.Room.AnimationBusyUntil = busy;
        var state = Card_Game_Engine.Engine.Running.GameState.Capture(table.Room);
        table.Room.SetUpAgain();
        Assert.Equal(busy, table.Room.AnimationBusyUntil);
        state.Restore(table.Room);
        Assert.Equal(busy, table.Room.AnimationBusyUntil);
    }

    /// <summary>A player's own speed counts for how long they watch; who only watches keeps nobody waiting.</summary>
    [Fact]
    public void Each_player_watches_at_their_own_speed()
    {
        var table = new Table();
        table.Rooms.JoinRoom(table.Room.Id, "wes", "Wes");
        foreach (var user in table.Room.Users) user.MoveSpeed = "slow";
        Assert.Equal(("slow", "slow", null), (table.Room.MoveSpeedOf("host"), table.Room.MoveSpeedOf("ann"), table.Room.MoveSpeedOf("wes")));
        table.Room.GetUser("ann")!.MoveSpeed = null;
        Assert.Null(table.Room.MoveSpeedOf("ann"));
    }

    /// <summary>While cards move the time stands: a quick bot leaves it a moment to pass after they lie still.</summary>
    [Fact]
    public void A_quick_bot_does_not_hold_the_time_up_by_moving_cards()
    {
        var table = new Table();
        var quick = new BotSeat(-3) { DelaySeconds = 0.2 };
        table.Room.AnimationBusyUntil = table.Wall.Now.AddSeconds(5);
        var before = BotService.WaitOf(table.Room, quick).TotalMilliseconds; // no timer runs: as ever, the moment the cards lie still
        table.Go();
        table.Pace(-1);
        Assert.Equal((5000, 5200), (before, BotService.WaitOf(table.Room, quick).TotalMilliseconds));
    }

    [Fact]
    public async Task The_wait_itself_works_with_the_real_time()
    {
        var table = new Table();
        table.Room.UseClock(() => DateTime.UtcNow);
        var told = new TaskCompletionSource();
        var clocks = new RoomClocks(table.Rooms, _ => { told.TrySetResult(); return Task.CompletedTask; });
        table.Room.Timers.Start(table.Room.Timer(3)!, null, null, 1);
        table.Pace(-1);
        clocks.Plan(table.Room);
        clocks.Plan(table.Room); // the first plan is given up, one end is told
        await told.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Empty(table.Room.Timers.All);
    }
}

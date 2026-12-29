using System.Text.Json;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>
/// v0.61: a moment of a timer ("10 seconds left") that passes just while a table is being sent. Before, it was told only
/// when something else woke the room, at the latest the timer's end: Snake stood still for 2.8 seconds.
/// </summary>
public class MomentWhileSendingTests
{
    /// <summary>A room whose tables take time to go out: so many seconds pass on the wall with each.</summary>
    internal sealed class Room_ : IDisposable
    {
        private readonly RoomsService _rooms = new(new ConfigurationBuilder().Build());

        /// <param name="realTime">Its time is the real one, instead of a wall clock moved by hand.</param>
        public Room_(string json, bool realTime = false)
        {
            Room = _rooms.GetRoomById(_rooms.CreateRoom("host", "Hanna"))!;
            Room.UseClock(() => realTime ? DateTime.UtcNow : Wall.Now);
            Room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
            Room.AssignPlayerToUser("host", -1);
            Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            Hub = new Hub(() => Wall.Pass(Interlocked.Exchange(ref _sending, 0)));
            Bots = new BotService(_rooms, new GameBroadcaster(Hub));
        }

        private double _sending;

        public TimerTests.Wall Wall { get; } = new();
        public Room Room { get; }
        public Hub Hub { get; }
        public BotService Bots { get; }
        public string Told => Room.VariableValues.Get(2, 0)!;
        public double Wait => RoomClocks.WaitTime(Room)!.Value.TotalMilliseconds;

        /// <summary>What a person does: it happens, and everybody is sent the table, which takes so many seconds.</summary>
        public async Task Do(System.Action what, double sending = 0)
        {
            await Room.Gate.WaitAsync();
            try
            {
                what();
                _sending = sending;
                await Bots.Publish(Room);
            }
            finally
            {
                Room.Gate.Release();
            }
        }

        public Task Press(int button, double sending = 0) => Do(() => Room.RuleService.FireTriggerIfFound(button, SeatUser.IdFor(-1)), sending);

        /// <summary>Waits (real time) until the room has told this many digits, and a little longer for one too many.</summary>
        public async Task<string> Hears(int digits)
        {
            for (var i = 0; i < 400 && Told.Length < digits; i++) await Task.Delay(10);
            await Task.Delay(120);
            await Room.Gate.WaitAsync();
            try
            {
                return Told;
            }
            finally
            {
                Room.Gate.Release();
            }
        }

        public void Dispose() => _rooms.RemoveUserIfInRoom("host");
    }

    private static string Writes(string left, string digit) => $$"""
        {"description": "At {{left}}", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "1"}, {"id": 87, "value": "{{left}}"}]}],
         "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Told * 10 + {{digit}}"}]}]}
        """;

    [Fact]
    public async Task It_is_told_soon_after_and_once()
    {
        using var table = new Room_(TimeLeftTests.With(TimerTests.Game, Writes("10", "5")));
        await table.Press(-1); // 30 seconds
        table.Wall.Pass(19.99);
        await table.Press(-12, sending: 0.02); // everybody bids; meanwhile it comes down to 9.99
        Assert.Equal("0", table.Told); // (a question is open: this rule waits for the answers)
        Assert.True(table.Wait > 5000, $"woken after {table.Wait} ms for a rule that has to wait");
        foreach (var player in new[] { -1, -2, -3 }) await table.Do(() => table.Room.RuleService.Answer(player, "4"));
        Assert.Equal("5", await table.Hears(1));

        await table.Press(-1);
        table.Wall.Pass(19.99);
        await table.Press(-3, sending: 0.02); // (Continue: it does nothing to a running one)
        Assert.Equal("55", await table.Hears(2));
        table.Wall.Pass(5);
        await table.Press(-3);
        Assert.Equal("55", await table.Hears(2));
    }

    [Fact]
    public async Task Several_that_passed_at_once_are_told_as_they_came()
    {
        using var table = new Room_(TimeLeftTests.With(TimerTests.Game, Writes("9.995", "2"), Writes("10", "1"), Writes("9", "3")));
        await table.Press(-1);
        table.Wall.Pass(19.99);
        await table.Press(-3, sending: 0.02);
        Assert.Equal("12", await table.Hears(2));
        table.Wall.Pass(0.98);
        await table.Press(-3, sending: 0.02);
        Assert.Equal("123", await table.Hears(3));
    }

    /// <summary>The wait itself, without anything sent: what has passed isn't waited for again, and what can't be told now wakes nobody.</summary>
    [Fact]
    public async Task What_has_passed_wakes_the_room_at_once()
    {
        using var table = new Room_(TimeLeftTests.With(TimerTests.Game, Writes("10", "5")));
        await table.Press(-1);
        table.Wall.Pass(19);
        Assert.Equal(1005, table.Wait);
        table.Wall.Pass(1.5);
        Assert.Equal(5, table.Wait);
        table.Room.RuleService.TellTimerEnds();
        Assert.Equal(9500 + RoomClocks.Grace + 5, table.Wait);
    }

    /// <summary>Hears what is sent to anybody, and can take its time.</summary>
    internal sealed class Hub : IHubContext<GameEngineController>, IHubClients, IClientProxy
    {
        private readonly System.Action _sending;
        private int _tables;

        public Hub(System.Action sending) => _sending = sending;

        public int Tables => Volatile.Read(ref _tables);

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (method != "ReceiveGameObject") return Task.CompletedTask;
            Interlocked.Increment(ref _tables);
            _sending();
            return Task.CompletedTask;
        }

        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();
        public IClientProxy All => this;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Client(string connectionId) => this;
        IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => this;
        public IClientProxy Group(string groupName) => this;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => this;
        public IClientProxy User(string userId) => this;
        public IClientProxy Users(IReadOnlyList<string> userIds) => this;
    }
}

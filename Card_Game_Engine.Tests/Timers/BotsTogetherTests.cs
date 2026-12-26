using Card_Game_Engine.Controllers;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: bots that think (v0.58) and are asked at the same time, with a time limit.</summary>
public class BotsTogetherTests
{
    /// <summary>
    /// Each of them thinks about its answer, and what one says starts the others' thinking afresh: one after another they would
    /// be too late. So those whose wait is over answer together, and the table is sent once.
    /// </summary>
    [Fact]
    public async Task Several_bots_that_think_answer_a_short_vote_together_and_in_time()
    {
        var hub = new Hub();
        var rooms = new RoomsService(new ConfigurationBuilder().Build());
        var room = rooms.GetRoomById(rooms.CreateRoom("host", "Hanna"))!;
        var game = VoteTests.Game.Replace("\"time\": 20", "\"time\": 12").Replace("SETTINGS", """{"id": 12, "value": "1"}, {"id": 72, "value": "1"}, {"id": 73, "value": "all"}""");
        room.LoadGame(System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        room.AssignPlayerToUser("host", -1);
        foreach (var seat in new[] { -2, -3, -4 }) room.Bots.Add(new BotSeat(seat) { Level = BotLevels.Hard.Key, DelaySeconds = 1.2 });
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        var bots = new BotService(rooms, new GameBroadcaster(hub));
        await room.Gate.WaitAsync();
        try
        {
            room.RuleService.FireTriggerIfFound(-1, SeatUser.IdFor(-1));
            Assert.Equal(new[] { -2, -3, -4 }, room.RuleService.Asking!.Waiting);
            Assert.All(room.Bots, b => Assert.InRange(BotService.WaitOf(room, b).TotalSeconds, 1, 2)); // (long before the 12 seconds are over)
            await bots.Publish(room);
        }
        finally
        {
            room.Gate.Release();
        }

        // (The room's own time stands still here, and how long they think is not measured: that depends on what else the computer
        // does. A minute is only so that the test ends when they never answer.)
        var started = DateTime.UtcNow;
        while (hub.Tables < 2 && DateTime.UtcNow - started < TimeSpan.FromMinutes(1)) await Task.Delay(50);
        await room.Gate.WaitAsync(); // (the answers are all in: they are given in one go)
        try
        {
            Assert.False(room.IsAsking);
            Assert.Equal(2, hub.Tables);
            Assert.DoesNotContain(room.Log.Entries, e => e.Text(room).Contains("didn't vote"));
        }
        finally
        {
            room.Gate.Release();
            rooms.RemoveUserIfInRoom("host");
        }
    }

    /// <summary>Bots leave a vote to the people first: three quick ones would decide it before anybody has read the question.</summary>
    [Theory]
    [InlineData("easy")]
    [InlineData("hard")]
    public async Task Bots_let_people_vote_first(string level)
    {
        var rooms = new RoomsService(new ConfigurationBuilder().Build());
        var room = rooms.GetRoomById(rooms.CreateRoom("host", "Hanna"))!;
        var game = VoteTests.Game.Replace("SETTINGS", """{"id": 12, "value": "1"}, {"id": 74, "value": "no"}""");
        room.LoadGame(System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        room.AssignPlayerToUser("host", -1);
        foreach (var seat in new[] { -2, -3, -4 }) room.Bots.Add(new BotSeat(seat) { Level = level, DelaySeconds = 1 });
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        var bots = new BotService(rooms, new GameBroadcaster(new Hub()));
        await room.Gate.WaitAsync();
        try
        {
            room.RuleService.FireTriggerIfFound(-1, SeatUser.IdFor(-1));
            await bots.Publish(room);
            Assert.Equal(new[] { -1, -2, -3, -4 }, room.RuleService.Asking!.Waiting);
            Assert.All(room.Bots, b => Assert.True(b.Thinking || b.Intention?.Kind == BotIntentionKindEnum.Answer)); // they vote if nobody does
            Assert.All(room.Bots, b => Assert.True(BotService.WaitOf(room, b) >= TimeSpan.FromSeconds(9)));

            Assert.Null(room.RuleService.Answer(-1, "false"));
            if (level == "easy") Assert.Equal((false, "Passed"), (room.IsAsking, Vote(room))); // (3 yes, 1 no)
            else Assert.All(room.Bots, b => Assert.True(BotService.WaitOf(room, b) < TimeSpan.FromSeconds(2)));
        }
        finally
        {
            room.Gate.Release();
            rooms.RemoveUserIfInRoom("host");
        }
    }

    private static string? Vote(Room room) => room.Variables.First(v => v.Name == "Vote") is var vote
        ? vote.Options.FirstOrDefault(o => o.Id.ToString() == room.VariableValues.Get(vote.Id, Card_Game_Engine.Engine.Variables.VariableStore.GameOwner))?.Name
        : null;

    /// <summary>Counts how often the table was sent.</summary>
    private sealed class Hub : IHubContext<GameEngineController>, IHubClients, IClientProxy
    {
        private int _tables;

        public int Tables => Volatile.Read(ref _tables);

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (method == "ReceiveGameObject") Interlocked.Increment(ref _tables);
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

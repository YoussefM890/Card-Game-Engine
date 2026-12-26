using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: what the host's Bots panel tells about the bots' next moves, which may give their cards away.</summary>
public class HostPanelTests
{
    private const string Game = """
        {
          "name": "Pass", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}, {"id": -3, "role": "East"}],
          "grid": {"0": {"id": 0, "visibility": 3}},
          "startingDeck": [{"value": 13, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Pass", "visibleTo": [-2, -3]}]
        }
        """;

    /// <summary>The host watches, then takes a seat, then the seat a bot plays.</summary>
    [Theory]
    [InlineData(null, true, true, false)]
    [InlineData(-1, false, false, true)]
    [InlineData(-2, true, false, true)]
    public async Task A_host_who_plays_does_not_read_what_the_other_seats_bots_will_do(int? seat, bool south, bool east, bool said)
    {
        var hub = new Hub();
        var rooms = new RoomsService(new ConfigurationBuilder().Build());
        var room = rooms.GetRoomById(rooms.CreateRoom("host", "Hanna"))!;
        room.LoadGame(System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(Game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        foreach (var bot in new[] { -2, -3 }) room.Bots.Add(new BotSeat(bot) { Mode = BotModeEnum.Manual });
        if (seat is { } mine) room.AssignPlayerToUser("host", mine);
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);

        await new BotService(rooms, new GameBroadcaster(hub)).Publish(room);
        rooms.RemoveUserIfInRoom("host");

        var panel = Assert.IsType<BotPanelDto>(hub.Panel);
        Assert.All(panel.Bots, b => Assert.True(b.Ready)); // so the host can still approve
        Assert.Equal((south, east, said), (panel.Bots[0].Intention != null, panel.Bots[1].Intention != null, panel.NextHidden));
    }

    /// <summary>Keeps the last Bots panel that was sent.</summary>
    private sealed class Hub : IHubContext<GameEngineController>, IHubClients, IClientProxy
    {
        public object? Panel { get; private set; }

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (method == "ReceiveBotPanel") Panel = args[0];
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

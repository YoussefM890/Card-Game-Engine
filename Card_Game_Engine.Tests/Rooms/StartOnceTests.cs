using System.Security.Claims;
using System.Text.Json;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Tests.Simulation;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Rooms;

/// <summary>
/// v0.61: a second press on "Start game" does nothing (a double click, or the button of a page that has not heard of the
/// start yet). Before, the game's start ran again on the table it had just set up: Chess laid its spare pieces on the board.
/// </summary>
public class StartOnceTests
{
    /// <summary>Two hands of three cards and the starting card; four of the eleven cards stay in the deck.</summary>
    private const string Deals = """
        {
          "name": "Deals", "width": 4, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "variables": [{"id": 1, "name": "Starts", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 2, "name": "Bid", "type": 0, "scope": 1, "initialValue": "0", "min": 0, "max": 3}],
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1},
                           {"value": 5, "suit": 1}, {"value": 6, "suit": 1}, {"value": 7, "suit": 1}, {"value": 8, "suit": 1},
                           {"value": 9, "suit": 1}, {"value": 10, "suit": 1}, {"value": 11, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Finish", "visibleTo": [-1, -2]}],
          "rules": [
            {"triggers": [{"id": 0, "parameters": []}], "actions": [
              {"id": 2, "parameters": [{"id": 0, "value": "3"}, {"id": 1, "value": "0"}, {"id": 2, "value": "1"}]},
              {"id": 2, "parameters": [{"id": 0, "value": "3"}, {"id": 1, "value": "0"}, {"id": 2, "value": "2"}]},
              {"id": 2, "parameters": [{"id": 0, "value": "1"}, {"id": 1, "value": "0"}, {"id": 2, "value": "3"}]},
              {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}ASKS
            ]},
            {"triggers": [{"id": -1, "parameters": []}], "actions": [{"id": 12, "parameters": []}]}
          ]
        }
        """;

    private const string Asks = """, {"id": 15, "parameters": [{"id": 12, "value": "2"}, {"id": 29, "value": "every"}]}""";

    public static TheoryData<string> Games() => new()
    {
        Deals.Replace("ASKS", ""),
        Deals.Replace("ASKS", Asks), // its start waits for an answer when the second press comes
        File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "chess.json")),
    };

    [Theory]
    [MemberData(nameof(Games))]
    public async Task Two_presses_give_the_same_table_as_one(string game)
    {
        using var once = new Table(game);
        await once.Start();
        using var twice = new Table(game);
        await twice.Start();
        await twice.Start();

        Assert.True(twice.Room.Started);
        Assert.Contains(twice.Room.Grid, cell => cell.Cards.Count > 0);
        Assert.Equal(once.Cards, twice.Cards);
        Assert.Equal(once.Room.IsAsking, twice.Room.IsAsking);
        Assert.Empty(twice.Alerts); // (a slip of the finger needs no word)
    }

    [Fact]
    public async Task Two_presses_at_the_same_moment_start_it_once()
    {
        using var table = new Table(Deals.Replace("ASKS", ""));
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => table.Start(i % 2 == 0 ? "host" : "guest"))));
        Assert.Equal((4, "1"), table.DeckAndStarts);
    }

    /// <summary>The cards are dealt anew each time, from the game as it was saved.</summary>
    [Fact]
    public async Task Restart_play_again_and_the_lobby_start_it_as_ever()
    {
        using var table = new Table(Deals.Replace("ASKS", ""));
        await table.Start();
        await table.As("host").RestartGame(); // in the middle of a game
        Assert.Equal((4, "1"), table.DeckAndStarts);
        await table.As("host").RestartGame(); // (a second press only deals once more)
        Assert.Equal((4, "1"), table.DeckAndStarts);

        await table.As("host").InvokeExplicitTrigger(-1);
        Assert.True(table.Room.Ended);
        await table.Start(); // the game is over, not in the lobby
        Assert.True(table.Room.Ended);
        await table.As("host").RestartGame(); // Play again
        Assert.Equal((4, "1"), table.DeckAndStarts);
        Assert.False(table.Room.Ended);

        await table.As("host").InvokeExplicitTrigger(-1);
        await table.As("host").BackToLobby(); // Change options
        Assert.False(table.Room.Started);
        Assert.Equal((11, "0"), table.DeckAndStarts);
        await table.Start();
        Assert.Equal((4, "1"), table.DeckAndStarts);
        Assert.Empty(table.Alerts);
    }

    /// <summary>A game sent to the room again (Save &amp; play) waits in the lobby and starts.</summary>
    [Fact]
    public async Task Another_game_in_the_same_room_starts()
    {
        using var table = new Table(Deals.Replace("ASKS", ""));
        await table.Start();
        table.Load(Deals.Replace("ASKS", "").Replace("\"value\": \"3\"}, {\"id\": 1", "\"value\": \"2\"}, {\"id\": 1"));
        await table.Start();
        Assert.Equal((6, "1"), table.DeckAndStarts);
    }

    /// <summary>A room with a host and a guest, whose buttons are pressed as their pages press them.</summary>
    private sealed class Table : IDisposable
    {
        private readonly RoomsService _rooms = new(new ConfigurationBuilder().Build());
        private readonly Sent _sent = new();
        private readonly GameBroadcaster _broadcast;
        private readonly BotService _bots;

        public Table(string game)
        {
            var id = _rooms.CreateRoom("host", "Hanna");
            _rooms.JoinRoom(id, "guest", "Gustav");
            Room = _rooms.GetRoomById(id)!;
            _broadcast = new GameBroadcaster(_sent);
            _bots = new BotService(_rooms, _broadcast);
            Load(game);
        }

        public Room Room { get; }
        public IReadOnlyCollection<string> Alerts => _sent.Alerts;
        public IEnumerable<string> Cards => Room.Grid.Select(cell => $"{cell.Id}: {string.Join(",", cell.Cards.Select(c => c.Id))}").ToList();
        public (int, string?) DeckAndStarts => (Room.Grid[0].Cards.Count, Room.VariableValues.Get(1, 0));

        public void Load(string game)
        {
            Assert.Empty(Room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(game, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!));
            Room.AssignPlayerToUser("host", Room.Players[0].Id);
            Room.AssignPlayerToUser("guest", Room.Players[1].Id);
        }

        public Task Start(string who = "host") => As(who).InvokeExplicitTrigger((int)TriggerEnum.GameStart);

        public GameEngineController As(string who) => new(_rooms, _broadcast, _bots) { Context = new Caller(who), Clients = _sent };

        public void Dispose()
        {
            _rooms.RemoveUserIfInRoom("host");
            _rooms.RemoveUserIfInRoom("guest");
        }
    }

    private sealed class Caller(string who) : HubCallerContext
    {
        public override string ConnectionId => who;
        public override string? UserIdentifier => who;
        public override ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }

    /// <summary>Keeps the alerts of everything that is sent.</summary>
    private sealed class Sent : IHubContext<GameEngineController>, IHubClients, IHubCallerClients, IClientProxy
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _alerts = new();

        public IReadOnlyCollection<string> Alerts => _alerts;

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (method == "ReceiveAlert") _alerts.Enqueue(((Alert)args[0]!).Message);
            return Task.CompletedTask;
        }

        IHubClients IHubContext<GameEngineController>.Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();
        public IClientProxy Caller => this;
        public IClientProxy Others => this;
        public IClientProxy OthersInGroup(string groupName) => this;
        public IClientProxy All => this;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Client(string connectionId) => this;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;
        public IClientProxy Group(string groupName) => this;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => this;
        public IClientProxy User(string userId) => this;
        public IClientProxy Users(IReadOnlyList<string> userIds) => this;
    }
}

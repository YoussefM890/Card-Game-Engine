using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>A clock a test moves.</summary>
public sealed class Clock : TimeProvider
{
    public DateTimeOffset At { get; set; } = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
    public long Unix => At.ToUnixTimeSeconds();
    public override DateTimeOffset GetUtcNow() => At;
    public void Goes(TimeSpan by) => At += by;
}

/// <summary>Rooms whose games are counted into a file of the test's own, with people whose buttons are pressed as their pages press them.</summary>
public sealed class StatsBench : IDisposable
{
    /// <summary>Ends when the first player presses the button.</summary>
    public const string Quick = """
        {
          "name": "Quick One", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "grid": {"0": {"id": 0, "visibility": 3}},
          "startingDeck": [{"value": 13, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Finish", "visibleTo": [-1]}],
          "rules": [{"triggers": [{"id": -1, "parameters": []}], "actions": [{"id": 12, "parameters": []}]}]
        }
        """;

    public string Folder { get; } = Directory.CreateTempSubdirectory("cge-stats-").FullName;
    public string File => Path.Combine(Folder, "stats.db");
    public Clock Clock { get; } = new();
    public RoomsService Rooms { get; } = new(new ConfigurationBuilder().Build());
    public Sent Hub { get; } = new();
    public StatsStore Stats { get; private set; }
    public AppCounts Counts { get; private set; }
    public AppSwitches Switches { get; }
    public AppProblems Problems { get; }
    public MadeGames Made { get; }
    public SavedChats Chats { get; }
    private readonly GameBroadcaster _broadcast;
    private readonly BotService _bots;
    private readonly List<Room> _tables = new();

    public StatsBench()
    {
        Stats = new StatsStore(Folder, NullLogger<StatsStore>.Instance, Clock);
        Problems = new AppProblems(Stats, Rooms, Clock);
        Made = new MadeGames(Stats, NullLogger<MadeGames>.Instance, Clock);
        Counts = new AppCounts(Rooms, Stats, null, Clock, Problems);
        Switches = new AppSwitches(Stats, Hub);
        Chats = new SavedChats(Stats, Switches, Clock);
        _broadcast = new GameBroadcaster(Hub);
        _bots = new BotService(Rooms, _broadcast, Counts);
    }

    public GameEngineController As(string who) => new(Rooms, _broadcast, _bots, Counts, Switches, Made) { Context = new Caller(who), Clients = Hub };

    public static global::CreateGame Game(string text = Quick) =>
        JsonSerializer.Deserialize<global::CreateGame>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public void Arrives(string who, string page = "home", double? hours = null, bool phone = false, string address = "10.1.2.3", bool again = false) =>
        Counts.Here(who, address, new Arrival(page, phone, hours, again));

    /// <summary>Two people in a room with a game, the first at the table.</summary>
    public async Task<Room> Table(string host = "host", string guest = "guest", GameOrigin? origin = null, string game = Quick)
    {
        var id = Rooms.CreateRoom(host, "Hanna Secretname");
        Rooms.JoinRoom(id, guest, "Gustav Secretname");
        var room = Rooms.GetRoomById(id)!;
        _tables.Add(room);
        if (origin != null) As(host).GameFrom(origin);
        await As(host).CreateGame(Game(game));
        room.AssignPlayerToUser(host, -1);
        room.AssignPlayerToUser(guest, -2);
        return room;
    }

    public async Task<Room> Playing(GameOrigin? origin = null, string game = Quick)
    {
        var room = await Table(origin: origin, game: game);
        await As("host").InvokeExplicitTrigger((int)TriggerEnum.GameStart);
        Assert.True(room.Started);
        return room;
    }

    public PlayedGame Played() => Assert.Single(All());
    public List<PlayedGame> All() => Stats.Read(d => d.Played(0, long.MaxValue, 100))!;
    /// <summary>The games people made, once what waits is written.</summary>
    public List<MadeGame> Games()
    {
        Made.KeepAll();
        return Stats.Read(d => d.MadeGames(100, null))!;
    }

    /// <summary>The text of a game that was kept.</summary>
    public string? TextOf(string hash) => Stats.Read(d => d.GameText(hash)) is { } packed ? SqliteFile.Unpack(packed) : null;

    public List<ProblemRow> Wrong() => Stats.Read(d => d.Problems())!;

    /// <summary>Everything that is written in the file and beside it, as text: for what must not stand there.</summary>
    public string Written()
    {
        Made.KeepAll();
        Stats.Read(d => d.Bytes());
        var all = new System.Text.StringBuilder();
        foreach (var file in Directory.GetFiles(Folder))
        {
            using var open = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var copy = new MemoryStream();
            open.CopyTo(copy);
            all.Append(System.Text.Encoding.UTF8.GetString(copy.ToArray()));
        }

        foreach (var game in Games()) all.Append(TextOf(game.Hash));
        return all.ToString();
    }

    public PeopleCount People() => Stats.Read(d => d.People(0, long.MaxValue))!;

    public void Dispose()
    {
        foreach (var user in _tables.SelectMany(room => room.Users).ToList()) Rooms.RemoveUserIfInRoom(user.Id);
        Stats.Dispose();
        try
        {
            Directory.Delete(Folder, true);
        }
        catch (IOException)
        {
            // (something else looks at the folder: it lies in the temp folder)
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

    /// <summary>Keeps everything that is sent.</summary>
    public sealed class Sent : IHubContext<GameEngineController>, IHubClients, IHubCallerClients, IClientProxy
    {
        public ConcurrentQueue<(string Method, object? What)> All { get; } = new();

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            All.Enqueue((method, args.FirstOrDefault()));
            return Task.CompletedTask;
        }

        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.All => this;
        public IClientProxy Caller => this;
        public IClientProxy Others => this;
        public IClientProxy OthersInGroup(string groupName) => this;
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

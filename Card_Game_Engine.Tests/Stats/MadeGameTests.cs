using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services.Library;
using Card_Game_Engine.Services.Stats;
using Card_Game_Engine.Tests.Simulation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: the games people make, as the owner sees them.</summary>
public class MadeGameTests : IDisposable
{
    private readonly StatsBench _bench = new();
    public void Dispose() => _bench.Dispose();

    private static string Named(string name) => StatsBench.Quick.Replace("Quick One", name);

    [Fact]
    public async Task A_game_somebody_made_is_kept_once_with_what_is_known_of_it()
    {
        await _bench.Table(origin: new("ai", null, "a"));
        _bench.Clock.Goes(TimeSpan.FromMinutes(5));
        await _bench.Table("other", "friend", new("import", null, "b"));

        var game = Assert.Single(_bench.Games());
        Assert.Equal(("Quick One", 2, "import"), (game.Title, game.Rooms, game.Source));
        Assert.Equal((2, 1, 1, true), (game.Players, game.Cards, game.Rules, game.Kept));
        Assert.Equal(_bench.Clock.Unix, game.At);
        Assert.Equal(game.Errors + game.Warnings, game.Findings.Count);
        Assert.NotNull(game.Errors);
    }

    /// <summary>What the owner looks at would otherwise come back as a game somebody made.</summary>
    [Theory]
    [InlineData("library")]
    [InlineData("look")]
    [InlineData("tutorial")]
    public async Task A_library_game_and_a_look_of_the_owner_are_not_kept(string source)
    {
        await _bench.Playing(new(source, null));
        Assert.Empty(_bench.Games());
        Assert.Equal(source == "library" ? 1 : 0, _bench.All().Count);
    }

    [Fact]
    public async Task A_changed_game_takes_the_place_of_what_it_was_in_that_room()
    {
        var room = await _bench.Table(origin: new("built", null, "a"));
        foreach (var name in new[] { "Quick Two", "Quick Three" })
        {
            _bench.As("host").GameFrom(new("built", null, "a"));
            await _bench.As("host").CreateGame(StatsBench.Game(Named(name)));
        }

        Assert.Equal("Quick Three", Assert.Single(_bench.Games()).Title);
        Assert.Equal(1, _bench.Stats.Read(d => d.MadeGames(100, "built"))!.Count);

        _bench.As("host").GameFrom(new("built", null, "another"));
        await _bench.As("host").CreateGame(StatsBench.Game(Named("Something else")));
        Assert.Equal(2, _bench.Games().Count);
        Assert.NotNull(room.SavedGame);
    }

    [Fact]
    public async Task It_says_how_often_it_was_played_and_a_deleted_one_stays_counted()
    {
        var room = await _bench.Playing(new("ai", null, "a"));
        await _bench.As("host").InvokeExplicitTrigger(-1);
        Assert.True(room.Ended);

        var game = Assert.Single(_bench.Games());
        Assert.Equal((1, 1), (game.Played, game.Finished));

        Assert.True(_bench.Stats.Change(d => d.DeleteGame(game.Hash)));
        Assert.Empty(_bench.Games());
        Assert.Null(_bench.TextOf(game.Hash));
        Assert.Equal(1, _bench.Played().Finished);
    }

    /// <summary>The own pictures and sounds of a game can be private, and what people are called always is.</summary>
    [Fact]
    public async Task Nothing_of_a_person_and_no_picture_is_written()
    {
        var picture = "data:image/png;base64," + Convert.ToBase64String(Enumerable.Repeat((byte)77, 90).ToArray());
        var (photo, song) = (new string('a', 64), new string('b', 64));
        var game = JsonNode.Parse(StatsBench.Quick)!.AsObject();
        game["pictures"] = JsonNode.Parse($$$"""{"items": {"dragon": "{{{picture}}}", "king": "assets/cards/classic/king.svg"}}""");
        game["files"] = JsonNode.Parse($$$"""
            {"holiday": {"name": "Hanna at the beach.jpg", "kind": "picture", "type": "image/png", "size": 1234, "hash": "{{{photo}}}"},
             "tune": {"name": "Hanna sings", "kind": "music", "size": 99, "hash": "{{{song}}}"},
             "bell": {"name": "Bell", "kind": "sound", "src": "assets/game-files/bell.mp3"}}
            """);
        game["variants"] = JsonNode.Parse("""[{"id": "red", "name": "Red", "changes": {"pictures": {"items": {"fox": "THE_PICTURE"}}}}]""".Replace("THE_PICTURE", picture + "x"));

        await _bench.Table("person-77", "person-88", new("built", null, "my-games-entry-77"), game.ToJsonString());
        await _bench.As("person-77").InvokeExplicitTrigger((int)TriggerEnum.GameStart);
        Assert.Single(_bench.All());

        var kept = Assert.Single(_bench.Games());
        Assert.Equal((3, 1, 1), (kept.Pictures, kept.Sounds, kept.Ways));
        var written = _bench.Written();
        Assert.Contains("assets/cards/classic/king.svg", written); // (the app's own stay)
        Assert.Contains("assets/game-files/bell.mp3", written);
        foreach (var secret in new[] { "Secretname", "Hanna", "person-77", "person-88", "beach", photo, song, "data:image", "my-games-entry", "10.1.2.3" })
            Assert.DoesNotContain(secret, written, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A game made from a Library game keeps what everyone gets from there, so it looks as it did.</summary>
    [Fact]
    public void What_comes_from_the_library_stays()
    {
        var game = JsonNode.Parse("""
            {"pictures": {"items": {"king": "data:image/png;base64,AAAA", "me": "data:image/png;base64,BBBB"}},
             "files": {"castle": {"name": "Castle", "kind": "picture", "hash": "c1"}, "beach": {"name": "Beach", "kind": "picture", "hash": "c2"}}}
            """)!;
        Assert.Equal((2, 0), MadeGames.LeaveOutFiles(game, what => what is "data:image/png;base64,AAAA" or "c1"));
        Assert.Equal("""{"pictures":{"items":{"king":"data:image/png;base64,AAAA"}},"files":{"castle":{"name":"Castle","kind":"picture","hash":"c1"},"beach":{"kind":"picture","name":"A picture"}}}""", game.ToJsonString());
    }

    [Theory]
    [InlineData("chess", true)]
    [InlineData(null, false)]
    public void A_copy_of_chess_keeps_its_pieces(string? madeFrom, bool keeps)
    {
        using var library = new LibraryStore(null, new ShippedLibrary(Path.GetDirectoryName(LibraryGamesTests.Folder())!), NullLogger<LibraryStore>.Instance);
        var game = JsonSerializer.Deserialize<global::CreateGame>(library.Text("chess", library.Now.Games["chess"].Current.Number)!, new JsonSerializerOptions(JsonSerializerDefaults.Web) { MaxDepth = 64 })!;
        var made = new MadeGames(_bench.Stats, NullLogger<MadeGames>.Instance, _bench.Clock, library);
        made.Arrived(new MadeFrom(1, "copy", madeFrom), MadeGames.TextOf(game), "here");
        made.KeepAll();

        var kept = Assert.Single(_bench.Games());
        Assert.Equal(keeps, kept.Pictures == 0);
        Assert.Equal(keeps, _bench.TextOf(kept.Hash)!.Contains("data:image"));
    }

    [Fact]
    public async Task A_kept_game_can_be_played_again()
    {
        await _bench.Table(origin: new("ai", null, "a"));
        var text = _bench.TextOf(Assert.Single(_bench.Games()).Hash)!;

        var again = await _bench.Table("me", "bot", new("look", null), text);
        await _bench.As("me").InvokeExplicitTrigger((int)TriggerEnum.GameStart);
        await _bench.As("me").InvokeExplicitTrigger(-1);
        Assert.True(again.Ended);
    }

    [Fact]
    public async Task Of_a_game_that_is_too_big_only_the_facts_are_kept()
    {
        var game = JsonNode.Parse(StatsBench.Quick)!.AsObject();
        game["howToPlay"] = new string('x', MadeGames.LongestText);
        await _bench.Table(origin: new("built", null), game: game.ToJsonString());

        var kept = Assert.Single(_bench.Games());
        Assert.False(kept.Kept);
        Assert.Equal(2, kept.Players);
    }

    [Fact]
    public async Task On_a_full_disk_games_are_not_kept_but_still_counted()
    {
        _bench.Stats.FreeSpace = () => 1000;
        await _bench.Playing(new("ai", null, "a"));
        Assert.Empty(_bench.Games());
        Assert.Equal("ai", Assert.Single(_bench.All()).Library ? "library" : "ai");
        Assert.Contains("disk", _bench.Stats.Problem);

        _bench.Stats.FreeSpace = () => long.MaxValue;
        await _bench.Table("other", "friend", new("ai", null, "b"));
        Assert.Single(_bench.Games());
        Assert.Null(_bench.Stats.Problem);
    }

    [Fact]
    public async Task The_oldest_go_when_the_file_gets_too_big()
    {
        var words = new Random(1);
        for (var i = 0; i < 4; i++)
        {
            var game = JsonNode.Parse(Named($"Game {i}"))!.AsObject();
            game["description"] = Convert.ToBase64String(Enumerable.Range(0, 60_000).Select(_ => (byte)words.Next(256)).ToArray());
            await _bench.Table($"host{i}", $"guest{i}", new("built", null), game.ToJsonString());
            _bench.Clock.Goes(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(4, _bench.Games().Count);
        var full = _bench.Stats.Read(d => d.Bytes());
        Assert.True(_bench.Stats.Change(d => d.MakeRoom(full - 70_000)));
        Assert.Equal(new[] { "Game 3", "Game 2" }, _bench.Games().Select(g => g.Title));
    }

    /// <summary>Who sends the same address full can't fill the disk.</summary>
    [Fact]
    public async Task One_address_can_only_send_so_many()
    {
        await _bench.Table(origin: new("built", null, "0"));
        for (var i = 1; i < 230; i++) _bench.Made.Arrived(new MadeFrom(1000 + i, "built", null), MadeGames.TextOf(StatsBench.Game(Named($"Game {i}"))), "10.9.9.9");
        Assert.True(_bench.Games().Count <= 31); // (thirty may wait at once)
    }
}

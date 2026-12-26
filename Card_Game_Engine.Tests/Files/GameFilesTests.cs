using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Files;

/// <summary>
/// v0.57: a game's own files. The game says what they are; the room keeps their bytes only when they are really what
/// the game names, and lets go of them with the game.
/// </summary>
public class GameFilesTests
{
    private static readonly byte[] Png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.Concat(new byte[40]).ToArray();
    private static readonly byte[] Wav = "RIFF"u8.ToArray().Concat(new byte[4]).Concat("WAVEfmt "u8.ToArray()).Concat(new byte[60]).ToArray();
    private static readonly byte[] Mp3 = new byte[] { 0xFF, 0xFB, 0x90, 0x00 }.Concat(new byte[90]).ToArray();

    private static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static GameFile Of(string kind, byte[] bytes, string? name = null) => new() { Kind = kind, Name = name, Hash = HashOf(bytes), Size = bytes.Length };

    private static global::CreateGame Game(Dictionary<string, GameFile>? files) => new()
    {
        Width = 2, Height = 1, Players = new() { new Player(-1, "Seat 1", "", Card_Game_Engine.Models.Global.Enums.PerspectiveEnum.Bottom) }, Files = files,
    };

    [Theory]
    [InlineData("89504E470D0A1A0A0000000D", "image/png")]
    [InlineData("FFD8FFE000104A4649460001", "image/jpeg")]
    [InlineData("524946460000000057454250", "image/webp")]
    [InlineData("524946460000000057415645", "audio/wav")]
    [InlineData("494433040000000000000000", "audio/mpeg")]
    [InlineData("FFFB90000000000000000000", "audio/mpeg")]
    [InlineData("00000020667479704D344120", "audio/mp4")]
    [InlineData("FFF15080000000000000000", null)]
    [InlineData("FFF150800000000000000000", "audio/aac")]
    [InlineData("4F6767530002000000000000", null)] // OGG: iPhones can't play it
    [InlineData("3C73766720786D6C6E733D22", null)] // an SVG could run a script at its own address
    [InlineData("3C21444F43545950452068746D6C", null)]
    [InlineData("FFFB", null)]
    public void A_file_is_what_its_first_bytes_say(string hex, string? type) =>
        Assert.Equal(type, GameFileType.Find(Convert.FromHexString(hex.Length % 2 == 0 ? hex : hex + "0")[..Math.Min(12, hex.Length / 2)]));

    [Fact]
    public void A_room_keeps_what_the_game_names_and_says_what_it_left_out()
    {
        var room = new Room("test");
        var game = Game(new()
        {
            ["thunder"] = Of("sound", Wav, "Thunder"),
            ["waiting"] = new() { Kind = "music", Name = "March" },
            ["forest"] = new() { Kind = "picture", Src = "assets/game-files/frontline/forest.webp" },
            ["Bad Id"] = Of("sound", Wav),
            ["video"] = Of("video", Wav),
            ["elsewhere"] = new() { Kind = "picture", Src = "https://example.com/a.webp" },
            ["up"] = new() { Kind = "picture", Src = "assets/game-files/../../secret.webp" },
            ["huge"] = new() { Kind = "sound", Hash = new string('a', 64), Size = 2_000_000 },
            ["long"] = new() { Kind = "sound", Hash = new string('b', 64), Size = 2_000, Seconds = 40 },
        });
        var problems = room.LoadGame(game);
        Assert.Equal(new[] { "forest", "thunder", "waiting" }, room.Files!.Keys.OrderBy(k => k));
        Assert.Equal(6, problems.Count(p => p.Contains("was left out")));
        Assert.Contains(problems, p => p.Contains("1 MB at most"));
        Assert.Contains(problems, p => p.Contains("15 seconds at most"));
        Assert.Same(room.Files, room.SavedGame!.Files); // what a restart and the host's reload use
        Assert.Null(new TestGame("""{"width": 1, "height": 1, "files": {}}""").Room.Files);
    }

    [Fact]
    public void All_files_together_have_a_limit()
    {
        var problems = new List<string>();
        var many = Enumerable.Range(0, 4).ToDictionary(i => $"tune-{i}", i => new GameFile { Kind = "music", Hash = new string((char)('a' + i), 64), Size = 4_000_000 });
        Assert.Equal(3, GameFiles.Clean(many, problems)!.Count);
        Assert.Contains("12 MB together", Assert.Single(problems));
        // the same file under two names counts once
        problems.Clear();
        var twice = many.Take(3).ToDictionary(p => p.Key, p => p.Value);
        twice["again"] = new() { Kind = "music", Hash = new string('a', 64), Size = 4_000_000 };
        Assert.Equal(4, GameFiles.Clean(twice, problems)!.Count);
        problems.Clear();
        Assert.Equal(GameFiles.MaxFiles, GameFiles.Clean(Enumerable.Range(0, 60).ToDictionary(i => $"s{i}", _ => new GameFile { Kind = "sound" }), problems)!.Count);
    }

    [Fact]
    public void Only_a_file_the_game_names_gets_in_and_only_when_it_is_that_file()
    {
        var files = new Dictionary<string, GameFile> { ["thunder"] = Of("sound", Wav), ["wood"] = Of("picture", Png), ["fake"] = Of("picture", Mp3) };
        var room = new RoomFiles();
        Assert.Equal(FileArrivalEnum.NotAsked, room.Keep(files, HashOf(new byte[] { 1 }), new byte[] { 1 }));
        Assert.Equal(FileArrivalEnum.NotAsked, room.Keep(null, HashOf(Wav), Wav));
        Assert.Equal(FileArrivalEnum.Wrong, room.Keep(files, HashOf(Wav), Png)); // other bytes than the hash says
        Assert.Equal(FileArrivalEnum.Wrong, room.Keep(files, HashOf(Mp3), Mp3)); // a sound where the game says a picture
        Assert.Equal(FileArrivalEnum.Wrong, room.Keep(files, HashOf(Wav), Wav.Concat(new byte[1]).ToArray())); // more than the game says
        Assert.Empty(room.Ready(files));
        Assert.Equal(FileArrivalEnum.Kept, room.Keep(files, HashOf(Wav), Wav));
        Assert.Equal(FileArrivalEnum.Known, room.Keep(files, HashOf(Wav), Wav));
        Assert.Equal(FileArrivalEnum.Kept, room.Keep(files, HashOf(Png), Png));
        Assert.Equal("audio/wav", room.Get(HashOf(Wav))!.Type);
        Assert.Equal(new[] { HashOf(Wav), HashOf(Png) }, room.Ready(files));
        Assert.Equal(Wav.Length + Png.Length, room.Bytes);
        room.KeepOnly(new HashSet<string> { HashOf(Png) });
        Assert.False(room.Has(HashOf(Wav)));
        Assert.True(room.Has(HashOf(Png)));
    }

    [Fact]
    public async Task What_is_on_its_way_counts_and_comes_one_at_a_time()
    {
        var room = new RoomFiles();
        var first = await room.Arriving(5_000_000, default);
        Assert.Equal(5_000_000, room.Bytes);
        var second = room.Arriving(700, default);
        Assert.False(second.IsCompleted);
        first.Dispose();
        first.Dispose(); // (twice lets nobody else in)
        using var there = await second.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(700, room.Bytes);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => room.Arriving(1, new CancellationToken(true)));
    }

    [Fact]
    public void A_room_lets_go_of_other_ways_to_plays_files_before_it_holds_too_much()
    {
        // eight ways to play, each with a tune of its own
        byte[] Tune(int i) => Mp3.Concat(new byte[4_000_000]).Append((byte)i).ToArray();
        var room = new RoomFiles();
        for (var i = 0; i < 8; i++)
        {
            var tune = Tune(i);
            Assert.Equal(FileArrivalEnum.Kept, room.Keep(new Dictionary<string, GameFile> { ["tune"] = Of("music", tune) }, HashOf(tune), tune));
            Assert.InRange(room.Bytes, 1, RoomFiles.MaxBytes);
            Assert.True(room.Has(HashOf(tune)));
        }
    }

    [Theory]
    [InlineData("coin", null)] // the app's sound
    [InlineData("Coin", "coin-2")] // the file called so
    [InlineData("none", null)]
    [InlineData("bell", "bell")] // a file whose very id is an app sound's name is meant by it
    public void The_apps_names_mean_the_apps(string written, string? id)
    {
        var files = new Dictionary<string, GameFile>
        {
            ["coin-2"] = new() { Kind = "sound", Name = "Coin" }, ["quiet"] = new() { Kind = "sound", Name = "None" }, ["bell"] = new() { Kind = "sound" }, ["empty"] = null!,
        };
        Assert.Equal(id, Card_Game_Engine.Engine.Appearance.SoundCatalog.Own(written, files)?.Id);
        Assert.True(Card_Game_Engine.Engine.Appearance.SoundCatalog.Plays(written, files));
    }

    [Fact]
    public void A_restart_keeps_the_files_and_other_ways_to_play_name_theirs()
    {
        var room = new Room("test");
        var game = Game(new() { ["thunder"] = Of("sound", Wav) });
        game.Variants = new()
        {
            new() { Id = "night", Name = "Night", Changes = new JsonObject { ["files"] = new JsonObject { ["wood"] = new JsonObject { ["kind"] = "picture", ["hash"] = HashOf(Png), ["size"] = Png.Length } } } },
        };
        Assert.Equal(new[] { HashOf(Wav), HashOf(Png) }.OrderBy(h => h), GameFiles.HashesOf(game).OrderBy(h => h));
        room.LoadGame(game);
        room.FileBytes.Keep(room.Files, HashOf(Wav), Wav);
        Assert.Equal(new[] { "thunder" }, room.Files!.Keys);
        Assert.Null(room.SetVariant("night", out _));
        Assert.Equal(new[] { "thunder", "wood" }, room.Files!.Keys.OrderBy(k => k));
        Assert.Equal(FileArrivalEnum.Kept, room.FileBytes.Keep(room.Files, HashOf(Png), Png));
        room.Restart();
        Assert.True(room.FileBytes.Has(HashOf(Wav)));
    }

    [Theory]
    [InlineData("victory-march", "victory-march")]
    [InlineData("Victory march", "victory-march")]
    [InlineData("  VICTORY  march! ", "victory-march")]
    [InlineData("Big Drum", "drum-2")]
    [InlineData("nothing", null)]
    [InlineData("", null)]
    public void A_file_is_found_by_its_id_or_its_name(string written, string? id)
    {
        var files = new Dictionary<string, GameFile> { ["victory-march"] = new() { Kind = "music", Name = "Song 4" }, ["drum-2"] = new() { Kind = "sound", Name = "Big drum" } };
        Assert.Equal(id, GameFiles.Find(files, written)?.Id);
    }
}

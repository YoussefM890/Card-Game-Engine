using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;
using Xunit;

namespace Card_Game_Engine.Tests.Variants;

/// <summary>
/// A room with a game that has variants (v0.43): it keeps the file, plays the variant the host picked, and the
/// checker reads every variant as the game it gives.
/// </summary>
public class VariantRoomTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static global::CreateGame InSync([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var folder = Path.GetDirectoryName(source)!;
        while (!Directory.Exists(Path.Combine(folder, "Card_Game_Engine", "ClientApp"))) folder = Path.GetDirectoryName(folder)!;
        var json = File.ReadAllText(Path.Combine(folder, "Card_Game_Engine", "ClientApp", "src", "assets", "library", "in-sync.json"));
        return JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
    }

    [Fact]
    public void The_room_plays_the_variant_the_host_picked_and_keeps_the_file()
    {
        var room = new Room("test");
        room.LoadGame(InSync());
        Assert.Equal(2, room.SavedGame!.Players.Count);
        Assert.Equal(new[] { "", "3-players", "4-players" }, VariantGames.Choices(room.GameFile!).Select(c => c.Id));
        Assert.Equal("2 players", VariantGames.Choices(room.GameFile!)[0].Name);

        Assert.Null(room.SetVariant("4-players", out _));
        Assert.Equal("4-players", room.VariantId);
        Assert.Equal(4, room.SavedGame!.Players.Count);
        Assert.Equal(5, room.SavedGame.Height);
        Assert.Equal(2, room.GameFile!.Players.Count); // the file itself is untouched
        Assert.Equal(2, room.GameFile.Variants!.Count);

        Assert.Null(room.SetVariant("3-players", out _));
        Assert.Equal(3, room.SavedGame!.Players.Count);

        Assert.NotNull(room.SetVariant("no-such-variant", out _));
        Assert.Equal("3-players", room.VariantId);

        // The game sent again (Save & play): the room starts at the game itself, whatever was played before
        room.LoadGame(InSync());
        Assert.Null(room.VariantId);
        Assert.Equal(2, room.SavedGame!.Players.Count);
        Assert.Null(room.SetVariant("3-players", out _));

        Assert.Null(room.SetVariant("", out _));
        Assert.Null(room.VariantId);
        // Loading fills in each player's team: never in the file, or every variant would see a changed game
        Assert.All(room.GameFile.Players, p => Assert.Null(p.TeamId));
        Assert.DoesNotContain(GameChecker.Check(room.GameFile), c => c.Severity != CheckSeverityEnum.Tip);
        Assert.Equal(2, room.SavedGame!.Players.Count);
        Assert.Equal(3, room.SavedGame.Height);
    }

    [Fact]
    public void A_game_without_variants_leaves_the_room_as_before()
    {
        var game = InSync();
        game.Variants = null;
        var room = new Room("test");
        room.LoadGame(game);
        Assert.Null(room.GameFile);
        Assert.NotNull(room.SetVariant("3-players", out _));
        Assert.Equal(2, room.SavedGame!.Players.Count);
    }

    [Fact]
    public void The_checker_reads_every_variant_and_says_which_one_a_line_is_about()
    {
        var file = InSync();
        var checks = GameChecker.Check(file);
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error);
        // What the game itself says is not said again for each variant
        Assert.DoesNotContain(checks, c => c.Message.StartsWith("Variant") && c.Message.Contains("changes option \"Lives\""));

        // A variant that takes a button out while a rule still waits for it: the line names the variant
        var broken = InSync();
        broken.Variants![0].Changes!["manualTriggers"] = JsonSerializer.SerializeToNode(new[] { new { id = -4, remove = true } });
        var lines = GameChecker.Check(broken).Where(c => c.Message.StartsWith("Variant \"3 players\"")).ToList();
        Assert.NotEmpty(lines);
        Assert.DoesNotContain(GameChecker.Check(broken), c => c.Message.StartsWith("Variant \"4 players\"") && c.Severity == CheckSeverityEnum.Error);

        // Two variants with one id
        var twice = InSync();
        twice.Variants![1].Id = twice.Variants[0].Id;
        Assert.Contains(GameChecker.Check(twice), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("share the id"));
    }
}

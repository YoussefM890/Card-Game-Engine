using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>
/// v0.60: a step that moves cards names the sound they make (Move Cards, Swap Cards). It goes to the players with the move,
/// changes no rule, and is the same in the file, in code and in a way to play. When it is heard: ClientApp/tests/move-sounds.
/// </summary>
public class MoveSoundTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Stock 0 (eight cards), Middle 1, Hand 2; Go runs these steps.</summary>
    private static string Code(string steps) => $$"""
        game("Loud")

        Red = Player("Red", sits=bottom)
        Blue = Player("Blue", sits=top)

        board(rows=1, columns=3)
        Stock = Cell(row=1, column=1, label="Stock", sees=nobody)
        Middle = Cell(row=1, column=2, label="Middle", sees=everyone)
        Hand = Cell(row=1, column=3, label="Hand", sees=[Red], layout="fan")

        deck = standard_52(starts_at=Stock)

        game.Weather = Choice("glass_2", "thunder", start="thunder")
        game.Number = Number(start=7, seen_by=nobody)

        Go = PlayerAction("Go", shown_to=[Red, Blue])

        @when(Go)
        def go():
            "Moves"
            {{steps.Replace("\n", "\n    ")}}
        """;

    private static JsonObject Game(string steps)
    {
        var read = CodeReader.Read(Code(steps));
        Assert.Empty(read.Problems.Select(p => p.ToString()));
        return read.Game;
    }

    private static Room Play(JsonObject game, string? variant = null)
    {
        var room = new Room("loud") { Random = new Random(3) };
        room.AddUser(new User("red", true, "Red"));
        room.AddUser(new User("blue", false, "Blue"));
        room.LoadGame(game.Deserialize<global::CreateGame>(Json)!);
        if (variant != null) Assert.Null(room.SetVariant(variant, out _));
        room.AssignPlayerToUser("red", -1);
        room.AssignPlayerToUser("blue", -2);
        room.Started = true;
        return room;
    }

    /// <summary>What each move of Go is heard as, the same for everybody (null: the usual sound).</summary>
    private static List<string?> Heard(Room room)
    {
        room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(t => t.Name == "Go").Id, "red");
        List<string?> Of(string user) => room.GetTransferMotions(user).Where(m => m.Kind == CardMotionKindEnum.Move).Select(m => m.Sound).ToList();
        Assert.Equal(Of("red"), Of("blue"));
        return Of("red");
    }

    private static string? SoundOf(JsonObject game, int step) =>
        (string?)game["rules"]![0]!["actions"]![step]!["parameters"]!.AsArray().SingleOrDefault(p => (int)p!["id"]! == 42)?["value"];

    [Fact]
    public void A_move_and_a_swap_bring_their_sound_along()
    {
        var game = Game("""
            move_cards(Stock, Middle)
            move_cards(Stock, Middle, count=2, lands=slams_down, sound=slam_2)
            move_cards(Stock, Hand, sound=none)
            swap_cards(Middle, Hand, sound=swap_1)
            swap_cards(Middle, Hand)
            """);
        Assert.Equal(new[] { null, "slam_2", "none", "swap_1", null }, Enumerable.Range(0, 5).Select(i => SoundOf(game, i)));
        var room = Play(game);
        Assert.Equal(new[] { null, "slam_2", "none", "swap_1", "swap_1", null, null }, Heard(room));
        Assert.Empty(room.Notes);
    }

    [Fact]
    public void Cards_a_rule_picked_from_several_places_have_it_too()
    {
        // (they are moved place by place, all of it one step)
        var room = Play(Game("move_cards([Stock, Hand], Middle, sound=coin)"));
        room.Grid[2].Cards.Add(room.Grid[0].Cards[0]);
        room.Grid[0].Cards.RemoveAt(0);
        Assert.Equal(new[] { "coin", "coin" }, Heard(room));
    }

    [Theory]
    [InlineData("coin if game.Number > 5 else bell", "if(game.Number > 5, coin, bell)", "coin")]
    [InlineData("game.Weather", "game.Weather", "thunder")]
    [InlineData("\"card.place\" if game.Number > 5 else none", "if(game.Number > 5, \"card.place\", none)", "card.place")]
    public void It_may_be_a_formula(string python, string kept, string heard)
    {
        var game = Game($"move_cards(Stock, Middle, sound={python})");
        Assert.Equal(kept, SoundOf(game, 0));
        game["files"] = new JsonObject { ["thunder"] = new JsonObject { ["name"] = "Thunder", ["kind"] = "sound", ["type"] = "audio/wav", ["size"] = 900, ["hash"] = new string('a', 64) } };
        Assert.Equal(new[] { heard }, Heard(Play(game)));
    }

    [Fact]
    public void A_name_nothing_has_never_stops_the_cards()
    {
        var room = Play(Game("move_cards(Stock, Middle, sound=(\"secretsound\" if game.Number > 5 else coin))"));
        Assert.Equal(new string?[] { null }, Heard(room));
        Assert.Single(room.Grid[1].Cards);
        Assert.Contains("Move Cards: the sound", Assert.Single(room.Notes).Text);
        Assert.DoesNotContain("secret", room.Notes[0].Text);
    }

    /// <summary>What it hangs on may be hidden: the cards set off on the tap all the same, and nothing is told by it.</summary>
    [Fact]
    public void It_does_not_keep_cards_from_leaving_on_the_tap()
    {
        var room = Play(Game("move_cards(Stock, Middle, sound=(coin if game.Number > 5 else bell))"));
        var early = room.Rehearsal.For(Rehearsal.Of(room, "red")!, -1, null, () => false, int.MaxValue);
        Assert.Single(Assert.Single(early, e => e.Cards.Count > 0).Cards);
        Assert.DoesNotContain("coin", JsonSerializer.Serialize(early));
    }

    [Fact]
    public void Code_says_it_and_reads_it_back()
    {
        var game = Game("move_cards(Stock, Middle, leaves=burns, sound=fire_2)\nswap_cards(Middle, Hand, sound=\"card.slide\")");
        var code = CodeWriter.Write(game);
        Assert.Contains("move_cards(Stock, Middle, leaves=burns, sound=\"fire_2\")", code);
        Assert.Contains("swap_cards(Middle, Hand, sound=\"card.slide\")", code);
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal(code, CodeWriter.Write(back.Game!));
        Assert.Equal("fire_2", SoundOf(back.Game!, 0));
    }

    [Fact]
    public void A_way_to_play_can_change_it()
    {
        var game = Game("move_cards(Stock, Middle, sound=slam_1)\nswap_cards(Middle, Hand)");
        var other = Game("move_cards(Stock, Middle, sound=slam_3)\nswap_cards(Middle, Hand, sound=swap_2)");
        var worked = VariantMerge.Diff(game, other);
        var changes = worked.Changes!;
        game = worked.Game; // (its rules have ids now)
        Assert.Contains("slam_3", changes.ToJsonString());
        game["variants"] = new JsonArray(new JsonObject { ["id"] = "v", ["name"] = "Softer", ["changes"] = changes.DeepClone() });
        var made = VariantMerge.Resolve(game, "v");
        Assert.Empty(made.Problems);
        Assert.Equal(new[] { "slam_3", "swap_2" }, new[] { SoundOf(made.Game!, 0), SoundOf(made.Game!, 1) });

        Assert.Equal(new[] { "slam_1" }, Heard(Play(game)));
        Assert.Equal(new[] { "slam_3" }, Heard(Play(game, "v")));
        // The checker reads the way to play too
        game["variants"]![0]!["changes"] = JsonNode.Parse(changes.ToJsonString().Replace("slam_3", "slamm_3"));
        Assert.Single(Check(game), c => c.StartsWith("Variant") && c.Contains("the sound \"slamm_3\" has no file yet"));
    }

    private static List<string> Check(JsonObject game) => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).ToList();

    [Fact]
    public void The_checker_says_when_a_sound_has_no_file()
    {
        Assert.DoesNotContain(Check(Game("move_cards(Stock, Middle, sound=glass_1)\nswap_cards(Middle, Hand, sound=(swap_1 if game.Number > 5 else none))")), c => c.Contains("sound"));

        var missing = Check(Game("move_cards(Stock, Middle, sound=thunderr)\nswap_cards(Middle, Hand, sound=\"slam 2\")\nmove_cards(Stock, Middle, sound=game.Number)"));
        Assert.Single(missing, c => c.Contains("the sound \"thunderr\" has no file yet, so the usual sound is heard. Add it on the page Look & sound."));
        Assert.Single(missing, c => c.Contains("the sound \"slam 2\" has no file yet") && c.Contains("Did you mean slam_2"));
        Assert.Single(missing, c => c.Contains("\"Sound\" takes a sound, and game.Number gives a number"));
    }
}

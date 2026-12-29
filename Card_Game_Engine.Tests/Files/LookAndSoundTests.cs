using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Files;

/// <summary>v0.57: a game's own table, sounds and music, messages with a look of their own, and Play Sound.</summary>
public class LookAndSoundTests
{
    private const string Thunder = """{"name": "Thunder", "kind": "sound", "type": "audio/wav", "size": 900, "hash": "HASH", "seconds": 1.2, "volume": 80}""";

    /// <summary>A game whose Game Start runs these steps, with this look and these files.</summary>
    private static string Game(string steps, string look = "{}", string files = "null") => """
        {"name": "Storm", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
         "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
         "variables": [{"id": 1, "name": "Tint", "type": 2, "scope": 0, "options": [{"id": 1, "name": "#112233"}, {"id": 2, "name": "#445566"}], "initialValue": "1"}, {"id": 2, "name": "Count", "type": 0, "scope": 0, "initialValue": "0"}],
         "startingDeck": [{"value": 2, "suit": 1}],
         "rules": [{"description": "Start", "triggers": [{"id": 0}], "actions": [STEPS]}],
         "appearance": LOOK, "files": FILES}
        """.Replace("STEPS", steps).Replace("LOOK", look).Replace("FILES", files).Replace("HASH", new string('a', 64));

    private static string Step(int action, params (int Id, string Value)[] settings) =>
        $$"""{"id": {{action}}, "parameters": [{{string.Join(", ", settings.Select(s => $$"""{"id": {{s.Id}}, "value": {{JsonSerializer.Serialize(s.Value)}} }"""))}}]}""";

    private static Room Started(string json)
    {
        var game = new TestGame(json);
        game.Room.Restart();
        return game.Room;
    }

    private static List<GameCheck> Check(string json) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!);

    [Fact]
    public void Play_sound_is_heard_by_whom_it_is_for()
    {
        var room = Started(Game(Step(20, (42, "thunder")) + "," + Step(20, (42, "card.shuffle"), (10, "-2")) + "," + Step(20, (42, "none"))));
        Assert.Equal(new[] { "thunder", "card.shuffle" }, room.PendingSounds.Select(s => s.Sound));
        Assert.Null(room.PendingSounds[0].PlayerIds);
        Assert.Equal(new[] { -2 }, room.PendingSounds[1].PlayerIds!);
        Assert.Empty(room.Notes);
    }

    [Fact]
    public void A_message_has_its_own_color_icon_and_sound()
    {
        var room = Started(Game(Step(10, (9, "Boom"), (40, "#c0392b"), (41, "skull"), (42, "thunder")) + "," +
                                Step(10, (9, "Tinted"), (40, "{game.Tint}")) + "," + Step(10, (9, "Plain"))));
        Assert.Equal(("#c0392b", "skull", "thunder"), (room.PendingMessages[0].Look!.Color, room.PendingMessages[0].Look!.Icon, room.PendingMessages[0].Look!.Sound));
        Assert.Equal("#112233", room.PendingMessages[1].Look!.Color);
        Assert.Null(room.PendingMessages[2].Look);
    }

    [Fact]
    public void Where_a_sounds_moment_is_reaches_the_players_and_outlives_code()
    {
        var files = "{\"thunder\": " + Thunder.Replace("}", ", \"moment\": 0.48}") + "}";
        Assert.Equal(0.48, Started(Game("", files: files)).Files!["thunder"].Moment);
        var changed = CodeChanges.Apply((JsonObject)JsonNode.Parse(Game("", files: files))!, "@when(game_start)\ndef Boom():\n    play_sound(thunder)\n");
        Assert.Equal("0.48", changed.File!["files"]!["thunder"]!["moment"]!.ToJsonString());
    }

    [Fact]
    public void A_look_that_is_not_there_never_loses_the_message()
    {
        var room = Started(Game(Step(10, (9, "Boom"), (40, "red"), (41, "unicorn"))));
        Assert.Equal("Boom", Assert.Single(room.PendingMessages).Text);
        Assert.Null(room.PendingMessages[0].Look);
        Assert.Equal(2, room.Notes.Count);
    }

    [Fact]
    public void What_a_formula_gave_is_not_told_to_the_host()
    {
        // (it may be the name of a card the host doesn't see)
        var room = Started(Game(Step(20, (42, "if(1 = 1, \"secretsound\", coin)")) + "," +
                                Step(10, (9, "Boom"), (40, "if(1 = 1, \"secretcolor\", none)"), (41, "if(1 = 1, \"secreticon\", none)"))));
        Assert.Empty(room.PendingSounds);
        Assert.Equal(3, room.Notes.Count);
        Assert.DoesNotContain(room.Notes, n => n.Text.Contains("secret"));
    }

    [Fact]
    public void The_checker_counts_the_files_together_and_knows_a_tune_is_no_sound()
    {
        string Tune(char hash) => $"{{\"kind\": \"music\", \"type\": \"audio/mpeg\", \"size\": 4900000, \"hash\": \"{new string(hash, 64)}\"}}";
        var found = Check(Game(Step(20, (42, "march")), files: $"{{\"march\": {Tune('a')}, \"waltz\": {Tune('b')}, \"polka\": {Tune('c')}}}"));
        Assert.Single(found, c => c.Message.Contains("The game's own files are 14.7 MB together, and 12 MB is the most"));
        Assert.Single(found, c => c.Message.Contains("\"march\", which is the game's music"));
    }

    [Theory]
    [InlineData("Rock and roll", true)]
    [InlineData("Not so loud", true)]
    [InlineData("#c0392b", true)]
    [InlineData("card.place", true)]
    [InlineData("card.placed", false)]
    [InlineData("if(1 = 1, coin, bell)", false)]
    [InlineData("game.Tint", false)]
    public void A_name_is_told_from_a_formula(string text, bool name) => Assert.Equal(name, Card_Game_Engine.Engine.Appearance.PickedValue.IsName(text));

    [Fact]
    public void The_checker_knows_the_files_and_the_names()
    {
        var fine = Check(Game(Step(20, (42, "thunder")) + "," + Step(10, (9, "Boom"), (40, "#c0392b"), (41, "skull"), (42, "none")),
            """{"table": "#2b5d3a", "sounds": {"card.place": "thunder", "turn": "none"}}""", "{\"thunder\": " + Thunder + "}"));
        Assert.DoesNotContain(fine, c => c.Message.Contains("sound") || c.Message.Contains("color") || c.Message.Contains("table"));

        var wrong = Check(Game(Step(20, (42, "wood")) + "," + Step(20, (42, "thundr")) + "," + Step(10, (9, "Boom"), (40, "red"), (41, "skul"), (42, "{game.Nothing}")),
            """{"table": "pink", "tableShade": 200, "music": "march", "sounds": {"card.flies": "thunder", "turn": "rooster"}}""",
            "{\"thunder\": " + Thunder + ", \"wood\": {\"kind\": \"picture\"}}"));
        string Severity(string part) => Assert.Single(wrong, c => c.Message.Contains(part)).Severity.ToString();
        Assert.Equal("Warning", Severity("\"wood\", which is a picture"));
        Assert.Equal("Tip", Severity("\"thundr\" has no file yet, so nothing is heard there. Add it on the page Look & sound. Did you mean thunder?"));
        Assert.Equal("Warning", Severity("the color \"red\" is not one like #c0392b"));
        Assert.Equal("Warning", Severity("there is no icon \"skul\", so none is shown. Did you mean skull?"));
        Assert.Contains(wrong, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("game.Nothing"));
        Assert.Equal("Warning", Severity("The table \"pink\" is no color"));
        Assert.Equal("Warning", Severity("The table's shade is 200"));
        Assert.Equal("Tip", Severity("The game's music \"march\" has no file yet"));
        Assert.Equal("Warning", Severity("The look has a sound for \"card.flies\""));
        Assert.Equal("Tip", Severity("The sound for \"Your turn\" \"rooster\" has no file yet, so the app's own is heard."));
    }

    [Fact]
    public void A_picture_of_the_games_own_can_be_the_table() =>
        Assert.DoesNotContain(Check(Game("", """{"table": "wood", "tableShade": 40}""", """{"wood": {"kind": "picture", "src": "assets/game-files/x/wood.webp"}}""")),
            c => c.Message.Contains("table"));

    [Fact]
    public void A_game_can_switch_the_big_card_off_in_code_and_so_can_a_variant()
    {
        var game = (JsonObject)JsonNode.Parse(Game("", """{"cardZoom": false}"""))!;
        var code = CodeWriter.Write(game);
        Assert.Contains("look(card_zoom=False)", code);
        Assert.False((bool)CodeReader.Read(code).Game!["appearance"]!["cardZoom"]!);
        Assert.DoesNotContain("card_zoom", CodeWriter.Write((JsonObject)JsonNode.Parse(Game(""))!)); // (nobody said a word about it)
        Assert.False(Started(game.ToJsonString()).Appearance!.CardZoom);
        Assert.Null(Started(Game("")).Appearance!.CardZoom);

        game["variants"] = JsonNode.Parse("""[{"id": "big", "name": "Big", "changes": {"appearance": {"cardZoom": null}}}, {"id": "own", "name": "Own", "changes": {"appearance": {"theme": "paper"}}}]""");
        Assert.Null(Card_Game_Engine.Engine.Variants.VariantMerge.Resolve(game, "big").Game!["appearance"]?["cardZoom"]);
        Assert.False((bool)Card_Game_Engine.Engine.Variants.VariantMerge.Resolve(game, "own").Game!["appearance"]!["cardZoom"]!);
    }

    [Fact]
    public void The_code_form_says_all_of_it_and_reads_it_back()
    {
        var json = Game(Step(20, (42, "thunder"), (10, "-1")) + "," + Step(10, (9, "Boom"), (40, "#c0392b"), (41, "skull"), (42, "{game.Tint}")),
            """{"table": "#2b5d3a", "music": "march", "sounds": {"card.place": "thunder"}}""",
            "{\"thunder\": " + Thunder + ", \"march\": {\"kind\": \"music\", \"name\": \"March\"}}");
        var code = CodeWriter.Write(json);
        Assert.Contains("look(table=\"#2b5d3a\", sounds={\"card.place\": \"thunder\"}, music=\"march\")", code);
        Assert.Contains("play_sound(\"thunder\", players=Seat_1)", code);
        Assert.Contains("color=\"#c0392b\", icon=\"skull\", sound=", code);
        Assert.Contains("files({", code);
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal(code, CodeWriter.Write(back.Game!));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json)!["files"]!["thunder"]!["hash"], back.Game!["files"]!["thunder"]!["hash"]));

        var shown = CodeWriter.Write(json, new CodeWriteOptions { Pictures = false });
        Assert.DoesNotContain("files(", shown);
        Assert.Contains("# thunder: sound\n", shown);
        Assert.Contains("# march: music, not added yet\n", shown);
    }

    [Fact]
    public void An_ai_may_write_the_names_bare_and_a_change_keeps_the_files()
    {
        var json = (JsonObject)JsonNode.Parse(Game("", "{}", "{\"thunder\": " + Thunder + "}"))!;
        var changed = CodeChanges.Apply(json, "@when(game_start)\ndef Boom():\n    play_sound(thunder)\n    show_message(\"Boom\", icon=skull, sound=none)\n");
        Assert.Empty(changed.Problems);
        Assert.Equal(new string('a', 64), (string?)changed.File!["files"]!["thunder"]!["hash"]);
        var game = changed.File.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var rule = game.Rules.Single(r => r.Actions.Count == 2);
        Assert.Equal("thunder", rule.Actions[0].Parameters.Single().Value);
        Assert.Equal(new[] { "Boom", "skull", "none" }, rule.Actions[1].Parameters.Select(p => p.Value));
    }

    /// <summary>v0.57: one of a list or a formula giving one, as a choice variable's value.</summary>
    [Theory]
    [InlineData("if(game.Tint = \"#112233\", coin, bell)", "coin")]
    [InlineData("if(game.Tint = \"#445566\", coin, \"card.place\")", "card.place")]
    [InlineData("{if(1 = 2, coin, thunder)}", "thunder")]
    [InlineData("sea-song", "sea-song")]
    public void A_sound_may_be_a_formula(string written, string heard)
    {
        var room = Started(Game(Step(20, (42, written)) + "," + Step(10, (9, "Hi"), (42, written)), files:
            "{\"thunder\": " + Thunder + ", \"sea_song\": " + Thunder + "}"));
        Assert.Equal(heard, Assert.Single(room.PendingSounds).Sound);
        Assert.Equal(heard, room.PendingMessages.Single().Look!.Sound);
        Assert.Empty(room.Notes);
    }

    [Fact]
    public void A_color_and_an_icon_may_be_formulas_and_none_is_the_usual_one()
    {
        var room = Started(Game(Step(10, (9, "One"), (40, "if(1 = 1, #c0392b, none)"), (41, "if(1 = 1, skull, none)")) + "," +
                                Step(10, (9, "Two"), (40, "if(1 = 2, \"#c0392b\", none)"), (41, "if(1 = 2, skull, none)")) + "," +
                                Step(10, (9, "Three"), (40, "game.Tint"))));
        Assert.Equal(("#c0392b", "skull"), (room.PendingMessages[0].Look!.Color, room.PendingMessages[0].Look!.Icon));
        Assert.Null(room.PendingMessages[1].Look);
        Assert.Equal("#112233", room.PendingMessages[2].Look!.Color);
        Assert.Empty(room.Notes);
    }

    [Fact]
    public void The_checker_reads_every_name_a_formula_may_give()
    {
        string Steps(string sound, string icon, string color) => Step(10, (9, "Boom"), (40, color), (41, icon), (42, sound));
        Assert.DoesNotContain(Check(Game(Steps("if(game.Count > 2, coin, none)", "if(game.Count > 2, skull, none)", "if(game.Count > 2, #c0392b, game.Tint)"))),
            c => c.Message.Contains("sound") || c.Message.Contains("icon") || c.Message.Contains("color"));

        var wrong = Check(Game(Steps("if(game.Count > 2, coin, bel)", "if(game.Count > 2, skul, crown)", "game.Count")));
        Assert.Single(wrong, c => c.Message.Contains("sound \"bel\" has no file yet") && c.Message.Contains("Did you mean bell?"));
        Assert.Single(wrong, c => c.Message.Contains("there is no icon \"skul\""));
        Assert.Single(wrong, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("takes a color, and game.Count gives a number"));
        Assert.Single(Check(Game(Step(20, (42, "if(game.Nothing > 2, coin, bell)")))), c => c.Message.Contains("game.Nothing"));
    }

    [Theory]
    [InlineData("coin if game.Count > 2 else none", "if(game.Count > 2, coin, none)")]
    [InlineData("\"card.place\" if game.Count > 2 else thunder", "if(game.Count > 2, \"card.place\", thunder)")]
    [InlineData("f\"{game.Tint}\"", "game.Tint")]
    [InlineData("coin", "coin")]
    [InlineData("\"card.place\"", "card.place")]
    public void Code_says_a_formula_for_a_sound(string python, string kept)
    {
        var json = (JsonObject)JsonNode.Parse(Game("", "{}", "{\"thunder\": " + Thunder + "}"))!;
        var changed = CodeChanges.Apply(json, $"@when(game_start)\ndef Boom():\n    play_sound({python})\n    show_message(\"Boom\", sound={python})\n");
        Assert.Empty(changed.Problems);
        var rule = changed.File!["rules"]!.AsArray().Single(r => r!["actions"]!.AsArray().Count == 2)!;
        Assert.Equal(kept, (string?)rule["actions"]![0]!["parameters"]![0]!["value"]);
        Assert.Equal(kept, (string?)rule["actions"]![1]!["parameters"]![1]!["value"]);
        var code = CodeWriter.Write(changed.File!);
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal(code, CodeWriter.Write(back.Game!));
        Assert.Equal(kept, (string?)back.Game!["rules"]!.AsArray().Single(r => r!["actions"]!.AsArray().Count == 2)!["actions"]![0]!["parameters"]![0]!["value"]);
    }

    [Fact]
    public void A_formula_field_offers_the_sounds_and_the_icons()
    {
        var game = (JsonObject)JsonNode.Parse(Game("", "{}", "{\"sea_song\": " + Thunder + "}"))!;
        IEnumerable<string> Offered(string text, string takes) =>
            Card_Game_Engine.Engine.Names.NameCompletion.At(game, text, text.Length, takes: takes).Items.Select(i => i.Text);
        Assert.Contains("sea_song", Offered("if(1 = 1, sea", "sound"));
        Assert.Contains("\"card.place\"", Offered("if(1 = 1, pla", "sound"));
        Assert.Contains("skull", Offered("if(1 = 1, sku", "icon"));
        Assert.DoesNotContain("sea_song", Offered("if(1 = 1, sea", "number"));
    }

    [Fact]
    public void A_choice_renamed_follows_into_the_formula_of_a_sound()
    {
        var game = (JsonObject)JsonNode.Parse(Game(Step(20, (42, "if(game.Tint = \"#112233\", coin, bell)"))))!;
        var renamed = Card_Game_Engine.Engine.Names.NameChanges.Rename(game, "variable", "Tint", "Shade", null);
        Assert.Contains("if(game.Shade = ", (string?)renamed.Game!["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]);
    }

    [Fact]
    public void A_formula_with_a_bare_color_follows_a_rename_too()
    {
        var game = (JsonObject)JsonNode.Parse(Game(Step(10, (9, "Hi"), (40, "if(game.Count > 2, #c0392b, game.Tint)"))))!;
        var renamed = Card_Game_Engine.Engine.Names.NameChanges.Rename(game, "variable", "Tint", "Shade", null);
        Assert.Equal("if(game.Count > 2, #c0392b, game.Shade)", (string?)renamed.Game!["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"]);
    }

    [Fact]
    public void A_card_may_have_no_card_behind_its_picture()
    {
        var game = new TestGame("""{"width": 1, "height": 1, "pictures": {"behind": "none", "items": {"a": "assets/cards/mau/back.svg"}}}""");
        Assert.Equal("none", game.Room.Pictures!.Behind);
    }
}

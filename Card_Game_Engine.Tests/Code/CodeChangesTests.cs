using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Variants;

namespace Card_Game_Engine.Tests.Code;

/// <summary>v0.54, layer 5: an answer in code laid over a game (replace, add, remove, rename, board, ways to play).</summary>
public class CodeChangesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static JsonObject Library(string name) =>
        (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), name + ".json")))!;

    private static JsonObject War => Library("war");

    private static CodeChangeResult Change(JsonObject file, string code)
    {
        var result = CodeChanges.Apply(file, code.Replace("\r\n", "\n"));
        return result;
    }

    private static JsonObject Ok(CodeChangeResult result)
    {
        Assert.True(result.Ok, string.Join("\n", result.Problems));
        return result.File!;
    }

    private static string Code(JsonObject file) => CodeWriter.Write(file);

    private static string Rule(JsonObject file, string name)
    {
        var code = Code(file);
        var start = code.IndexOf($"def {name}():", StringComparison.Ordinal);
        Assert.True(start >= 0, $"no rule {name} in\n{code}");
        var end = code.IndexOf("\n\n", start, StringComparison.Ordinal);
        return code[start..(end < 0 ? code.Length : end)];
    }

    public static IEnumerable<object[]> LibraryGames() => Simulation.LibraryGamesTests.Games();

    /// <summary>An answer that changes nothing gives the game back: ids and all (the game's own code is read with every id).</summary>
    [Theory]
    [MemberData(nameof(CodeReaderTests.GameFiles), MemberType = typeof(CodeReaderTests))]
    public void Nothing_changed_is_the_same_game(string name)
    {
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(CodeGames.PathOf(name)))!;
        var result = Ok(Change(file, "pass"));
        Assert.Equal(Code(file), Code(result));
    }

    [Fact]
    public void A_rule_sent_again_replaces_the_rule()
    {
        var result = Ok(Change(War, """
            @when(game_starts)
            def shuffle_and_deal_26_cards():
                "Shuffle and deal 10 cards each"
                shuffle(P1_Deck)
                move_cards(P1_Deck, P2_Deck, count=10)
            """));
        Assert.Contains("count=10", Rule(result, "shuffle_and_deal_26_cards"));
        var rules = Code(result).Split("\ndef ").Skip(1).Select(r => r[..r.IndexOf('(')]).ToList();
        Assert.Equal("shuffle_and_deal_26_cards", rules[0]); // in its place
        Assert.Equal(8, rules.Count);
    }

    [Fact]
    public void A_new_rule_goes_where_after_says()
    {
        var result = Ok(Change(War, """
            @after(battle)
            @when(game_starts)
            def hello():
                show_message(text="Hello")
            """));
        var rules = Code(result).Split("\ndef ").Skip(1).Select(r => r[..r.IndexOf('(')]).ToList();
        Assert.Equal(new[] { "shuffle_and_deal_26_cards", "battle", "hello" }, rules.Take(3));
        var end = Ok(Change(War, "@when(game_starts)\ndef hello():\n    show_message(text=\"Hello\")"));
        Assert.EndsWith("hello(", string.Join("", Code(end).Split("\ndef ").Last().TakeWhile(c => c != ')')));
    }

    [Fact]
    public void Remove_takes_things_out()
    {
        var result = Ok(Change(War, "remove(Battle, battle, game.Cards_up, \"Every card is somewhere\")\n" + """
            @when(game_starts)
            def shuffle_and_deal_26_cards():
                shuffle(P1_Deck)
            @when(cards(P1_Deck) == 0)
            def compare_the_top_cards():
                pass
            @when(cards(P1_Deck) == 0)
            def player_1_wins():
                end_game(text="Player 1 wins")
            @when(cards(P1_Deck) == 0)
            def player_2_wins():
                end_game(text="Player 2 wins")
            @when(cards(P1_Deck) == 0)
            def both_ran_out():
                end_game(text="A draw")
            """));
        var code = Code(result);
        Assert.DoesNotContain("Battle = PlayerAction", code);
        Assert.DoesNotContain("def battle", code);
        Assert.DoesNotContain("Cards_up", code);
        Assert.DoesNotContain("always(", code);
    }

    [Fact]
    public void Rename_follows_in_every_formula()
    {
        var result = Ok(Change(War, "rename(Cards_Left, Score)\nrename(P1_Deck, North_pile)\nrename(battle, fight)"));
        var code = Code(result);
        Assert.Contains("player.Score = Number(0", code);
        Assert.Contains("Player_1.Score = cards(", code);
        Assert.DoesNotContain("Cards_Left", code);
        Assert.Contains("North_pile = Cell(row=3, column=5", code);
        Assert.Contains("def fight():", code);
        Assert.Contains("label=\"P1 Deck\"", code); // what a person sees stays
    }

    [Fact]
    public void A_wider_board_keeps_rows_and_columns_and_numbers_follow()
    {
        var result = Ok(Change(War, "board(rows=3, columns=6)"));
        Assert.Equal(6, (int)result["width"]!);
        var game = result.Deserialize<CreateGame>(Web)!;
        Assert.Equal("P1 Deck", game.Grid[16].Label); // row 3, column 5 on a board 6 wide
        Assert.Contains("P1_Deck = Cell(row=3, column=5", Code(result));
    }

    [Fact]
    public void A_cell_placed_elsewhere_moves_and_its_rules_follow()
    {
        var result = Ok(Change(War, "P1_Deck = Cell(row=2, column=5, label=\"P1 Deck\", sees=nobody)"));
        var game = result.Deserialize<CreateGame>(Web)!;
        Assert.Equal("P1 Deck", game.Grid[9].Label);
        Assert.Contains("shuffle(P1_Deck)", Rule(result, "shuffle_and_deal_26_cards"));
    }

    [Fact]
    public void A_problem_in_the_answer_is_told_at_its_line()
    {
        var result = Change(War, "# a comment\n@when(game_starts)\ndef hello():\n    fly(P1_Deck)");
        Assert.False(result.Ok);
        Assert.Contains(result.Problems, p => p.Line == 4 && p.Message.Contains("\"fly\" is not a step", StringComparison.Ordinal));
    }

    [Fact]
    public void A_problem_left_in_the_game_names_its_part()
    {
        var result = Change(War, "remove(P1_Won_cards)");
        Assert.False(result.Ok);
        Assert.Contains(result.Problems, p => p.Line == 0 && p.Message.Contains("not in your answer", StringComparison.Ordinal) &&
                                              p.Message.Contains("P1_Won_cards", StringComparison.Ordinal));
    }

    [Fact]
    public void A_thing_sent_again_keeps_its_id()
    {
        var result = Ok(Change(War, "Player_2 = Player(\"Top player\", sits=top, team=None, perspective=2)\nPlayer_3 = Player(\"Third\", team=None)"));
        var players = result.Deserialize<CreateGame>(Web)!.Players;
        Assert.Equal(new[] { -1, -2, -3 }, players.Select(p => p.Id));
    }

    [Fact]
    public void A_new_way_to_play_is_stored_as_its_changes()
    {
        var result = Change(War, """
            way_to_play("Quick", "Ten cards each.")
            @when(game_starts)
            def shuffle_and_deal_26_cards():
                shuffle(P1_Deck)
                move_cards(P1_Deck, P2_Deck, count=10)
            """);
        var file = Ok(result);
        Assert.Equal("way", result.Kind);
        Assert.Equal("quick", result.WayId);
        var way = file["variants"]!.AsArray().Single()!;
        Assert.Equal("Ten cards each.", way["description"]!.ToString());
        // only what the answer changed is stored: one rule, nothing the reader merely writes its own way
        var changes = way["changes"]!.AsObject();
        Assert.Equal(new[] { "rules" }, changes.Select(c => c.Key).ToArray());
        var (game, problems, warnings) = VariantGames.Of(file.Deserialize<CreateGame>(Web)!, "quick");
        Assert.Empty(problems);
        Assert.Empty(warnings);
        Assert.Contains("count=10", Rule(JsonSerializer.SerializeToNode(game, Web)!.AsObject(), "shuffle_and_deal_26_cards"));
        Assert.Contains("count=26", Rule(file, "shuffle_and_deal_26_cards")); // the game itself is as it was

        // corrected: laid over the way as it is
        var again = Change(file, "way_to_play(\"Quick\")\nrename(Cards_Left, Score)");
        var corrected = Ok(again);
        Assert.Equal("quick", again.WayId);
        Assert.Single(corrected["variants"]!.AsArray());
        var (played, _, _) = VariantGames.Of(corrected.Deserialize<CreateGame>(Web)!, "quick");
        var code = CodeWriter.Write(JsonSerializer.SerializeToNode(played, Web)!.AsObject());
        Assert.Contains("count=10", code);
        Assert.Contains("player.Score", code);
    }

    /// <summary>v0.63: what was switched on in the builder is not in the code, so no answer takes it back or stores it in a way to play.</summary>
    [Fact]
    public void What_the_maker_switched_on_stays()
    {
        var war = War;
        war["modules"] = new JsonArray("variables", "timers", "keys");
        var changed = Ok(Change(war, "game.Extra = Number(0)"));
        Assert.Equal(new[] { "variables", "timers", "keys" }, changed["modules"]!.AsArray().Select(m => m!.ToString()));

        var file = Ok(Change(war, "way_to_play(\"Quick\")\n@when(game_starts)\ndef shuffle_and_deal_26_cards():\n    shuffle(P1_Deck)"));
        var changes = file["variants"]!.AsArray().Single()!["changes"]!.AsObject();
        Assert.Equal(new[] { "rules" }, changes.Select(c => c.Key).ToArray());
    }

    public static IEnumerable<object[]> Ways()
    {
        foreach (var name in new[] { "in-sync", "old-maid" })
            foreach (var way in Library(name)["variants"]!.AsArray())
                yield return new object[] { name, way!["id"]!.ToString() };
    }

    /// <summary>Each of In Sync's and Old Maid's ways to play, sent as code over the game alone, gives the same game to play.</summary>
    [Theory]
    [MemberData(nameof(Ways))]
    public void A_Library_way_to_play_rebuilt_from_code_plays_the_same(string name, string wayId)
    {
        var file = Library(name);
        var way = file["variants"]!.AsArray().OfType<JsonObject>().Single(v => v["id"]!.ToString() == wayId);
        var (wanted, _, _) = VariantGames.Of(file.Deserialize<CreateGame>(Web)!, wayId);
        var wantedJson = JsonSerializer.SerializeToNode(wanted, Web)!.AsObject();

        var game = (JsonObject)file.DeepClone();
        game.Remove("variants");
        var change = CodeChanges.Between(game, wantedJson);
        var code = $"way_to_play({JsonSerializer.Serialize(way["name"]!.ToString())}, id={JsonSerializer.Serialize(wayId)})\n{change}";
        if (Environment.GetEnvironmentVariable("CGE_CODE_OUT") is { Length: > 0 } folder)
            File.WriteAllText(Path.Combine(folder, $"way-{name}-{wayId}.py"), code);
        var rebuilt = Ok(Change(game, code));

        var (played, problems, warnings) = VariantGames.Of(rebuilt.Deserialize<CreateGame>(Web)!, wayId);
        Assert.Empty(problems);
        Assert.Empty(warnings);
        var got = CodeWriter.Write(JsonSerializer.SerializeToNode(played, Web)!.AsObject());
        if (Environment.GetEnvironmentVariable("CGE_CODE_OUT") is { Length: > 0 } output)
        {
            File.WriteAllText(Path.Combine(output, $"way-{name}-{wayId}.wanted.py"), CodeWriter.Write(wantedJson));
            File.WriteAllText(Path.Combine(output, $"way-{name}-{wayId}.got.py"), got);
        }

        Assert.Equal(CodeWriter.Write(wantedJson), got);
    }

    /// <summary>v0.58: what counts for bots and who chooses the seats are written on the game's line: a change writes only what changes.</summary>
    [Fact]
    public void A_line_of_the_game_s_settings_changes_only_what_it_writes()
    {
        var file = War;
        file["allowUndo"] = true;
        var result = Ok(Change(file, "game(\"War\", players_choose_seats=True)"));
        Assert.Equal((true, true, null), ((bool)result["allowUndo"]!, (bool)result["playersChooseSeats"]!, (string?)result["botGoal"]));
        Assert.Equal(file["rules"]!.AsArray().Count, result["rules"]!.AsArray().Count);
        result = Ok(Change(result, """
            game.Battles = Number(0)
            game("War", bot_goal=["game.Battles", "me.Cards_Left"], allow_undo=False)
            """));
        Assert.Equal((false, true), ((bool?)result["allowUndo"] ?? false, (bool)result["playersChooseSeats"]!));
        Assert.Contains("game.Battles", result["botGoal"]!.ToJsonString());
        result = Ok(Change(result, "game(\"War\", bot_goal=\"me.Cards_Left\")")); // one line in the place of two
        Assert.DoesNotContain("game.Battles", (string)result["botGoal"]!);
        Assert.Contains("me.Cards_Left", (string)result["botGoal"]!);
    }

    /// <summary>The settings a question got later (its cards, v0.59) don't move the others: who answers still comes second.</summary>
    [Fact]
    public void A_question_s_settings_in_order_mean_what_they_always_meant()
    {
        var result = Ok(Change(War, """
            game.Bid = Number(0)
            Bid_Now = PlayerAction("Bid now", shown_to=[Player_1])

            @when(Bid_Now)
            def bid():
                "Player 1 bids"
                ask(game.Bid, Player_1)
            """));
        var ask = result["rules"]!.AsArray().Last()!["actions"]![0]!["parameters"]!.AsArray();
        Assert.Equal(new[] { (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Variable, (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Player }, ask.Select(p => (int)p!["id"]!));
    }

    /// <summary>v0.57: the AI knows the game's own files by their names only: a whole game sent keeps them.</summary>
    [Fact]
    public void A_whole_game_keeps_the_game_s_own_files()
    {
        var file = War;
        file.Remove("files"); // (its own tune)
        file.Remove("appearance");
        var code = Code(file);
        file["files"] = JsonNode.Parse("""{"meadow": {"kind": "picture", "name": "Meadow"}}""");
        Assert.True(JsonNode.DeepEquals(file["files"], Ok(Change(file, code))["files"]));
    }

    /// <summary>A line break inside a formula's own text ({if(..., "\nNil!", "")}, the Library's Spades) broke the code over two lines.</summary>
    [Fact]
    public void A_line_break_inside_a_formula_s_text_comes_back()
    {
        var said = "message(\"Round{if(1 = 1, \\\"\\nWar!\\\", \\\"\\\")}\")";
        var game = Ok(Change(War, $"@when(game_starts)\ndef hello():\n    show_message({said})"));
        Assert.Contains("\nWar!", game["rules"]!.AsArray()[^1]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString());
        var code = Code(game);
        Assert.Contains(said, code);
        Assert.Equal(code, Code(Ok(Change(game, code))));
    }

    /// <summary>v0.59: the words, color and sound of an own effect may be formulas: Python in code, the engine's in the file.</summary>
    [Fact]
    public void An_own_effect_s_formulas_are_Python_in_code()
    {
        var result = Ok(Change(War, """
            effects({"smite": {"looks": "hit", "text": "{len(me.Hand) if game.Round == 2 else 0}!", "color": "#ff0000", "sound": "coin"}})
            game.Round = Number(1)
            """.Replace("len(me.Hand)", "abs(game.Round - 3)")));
        var smite = result["effects"]!["smite"]!;
        Assert.Equal(("{if(game.Round = 2, abs(game.Round - 3), 0)}!", "#ff0000", "coin"), ((string)smite["text"]!, (string)smite["color"]!, (string)smite["sound"]!));
        var code = Code(result);
        Assert.Contains("f\"{(abs(game.Round - 3) if game.Round == 2 else 0)}!\"", code);
        Assert.Equal(code, Code(Ok(Change(War, code))));
    }

    [Fact]
    public void A_whole_game_is_read_as_a_new_game()
    {
        var code = CodeWriter.Write(War);
        var result = CodeChanges.Apply(null, code);
        Assert.Equal("game", result.Kind);
        Assert.Equal(code, Code(Ok(result)));
    }

    [Fact]
    public void The_reference_names_every_step_and_trigger()
    {
        var text = CodeReference.Text;
        if (Environment.GetEnvironmentVariable("CGE_CODE_OUT") is { Length: > 0 } folder) File.WriteAllText(Path.Combine(folder, "reference.md"), text);
        foreach (var action in Card_Game_Engine.Engine.EngineRegistry.Catalog.Actions) Assert.Contains($"`{CodeNames.Of(action)}(", text);
        foreach (var trigger in Card_Game_Engine.Engine.EngineRegistry.Catalog.Triggers.Where(t => t.Id != 0 || true).Skip(1))
            Assert.Contains(CodeNames.Of(trigger), text);
    }

    [Fact]
    public void Every_part_of_the_game_has_its_line()
    {
        var (code, lines) = CodeWriter.WriteWithLines(War);
        var all = code.Split('\n');
        Assert.StartsWith("Player_2 = ", all[lines["/players/1"] - 1]);
        Assert.StartsWith("P1_Deck = ", all[lines["/grid/14"] - 1]);
        Assert.StartsWith("@when(Battle", all[lines["/rules/1"] - 1]);
        Assert.Equal("    pause(1.2)", all[(CodeWriter.LineOf(lines, "/rules/1/actions/2/parameters/0") ?? 0) - 1]);
        Assert.StartsWith("always(", all[lines["/tests/0"] - 1]);
    }

    [Fact]
    public void A_lone_value_is_the_first_setting()
    {
        var result = Ok(Change(War, "@when(game_starts)\ndef hello():\n    show_message(\"Hello\")\n    pause(2)"));
        var rule = Rule(result, "hello");
        Assert.Contains("show_message(\"Hello\")", rule);
        Assert.Contains("pause(2)", rule);
    }

    [Fact]
    public void Settings_without_names_go_in_the_reference_order()
    {
        var result = Ok(Change(War, "game.Count = Number(0)\n\n@when(game_starts)\ndef hello():\n    move_cards(P1_Deck, P1_Battle, 3, 1)\n" +
                                    "    end_game(\"No cards left\", title=\"Over\")\n    show_message(\"Hi\", title=\"Hello\")\n" +
                                    "    move_cards([P1_Deck, P2_Deck], P1_Battle)\n    pause(1)\n    game.Count += 1"));
        var rule = Rule(result, "hello");
        Assert.Contains("move_cards(P1_Deck, P1_Battle, count=3, leave=1)", rule);
        Assert.Contains("end_game(\"No cards left\", title=\"Over\")", rule);
        Assert.Contains("show_message(\"Hi\", title=\"Hello\")", rule);
        Assert.Contains("move_cards(from_positions=[P1_Deck, P2_Deck], to_position=P1_Battle)", rule);
        // a value that is the default is left out, as the builder leaves it (no "set to their default" tip)
        var steps = result["rules"]!.AsArray().OfType<JsonObject>().Single(r => (string?)r["name"] == "hello")["actions"]!.AsArray();
        Assert.Empty(steps[4]!["parameters"]!.AsArray());
        Assert.Single(steps[5]!["parameters"]!.AsArray());

        // a step with no required setting takes one without its name: two texts could be either way round
        var two = CodeChanges.Apply(War, "@when(game_starts)\ndef hello():\n    end_game(\"Over\", \"No cards left\")");
        Assert.Contains(two.Problems, p => p.Line == 3 && p.Message.Contains("give the others by name: title="));
        var tooMany = CodeChanges.Apply(War, "@when(game_starts)\ndef hello():\n    move_cards(P1_Deck, P1_Battle, 1, 0, None, nobody, 7, 8, 9)");
        Assert.Contains(tooMany.Problems, p => p.Line == 3 && p.Message.Contains("in this order: from_position, to_position, count"));
    }

    [Fact]
    public void A_list_made_for_each_item_is_read()
    {
        var result = Ok(Change(War, "game.Count = Number(0)\n\n@when(game_starts)\ndef hello():\n    if any(c.Rank == Ace for c in P1_Deck.cards):\n        pause(2)\n" +
                                    "    game.Count = sum(c.Rank for c in P2_Deck.cards if c.Suit == Hearts)"));
        Assert.Contains("P1_Deck.cards.any(lambda c: c.Rank == Ace)", Rule(result, "hello"));
    }

    [Theory]
    [InlineData("count=all")]
    [InlineData("count=0")]
    public void A_number_that_stands_for_a_word_is_written_as_the_word(string count)
    {
        var result = Ok(Change(War, $"@when(game_starts)\ndef hello():\n    move_cards(P1_Deck, P1_Battle, {count})"));
        Assert.Contains("move_cards(P1_Deck, P1_Battle, count=all)", Rule(result, "hello"));
        var rule = result["rules"]!.AsArray().OfType<JsonObject>().Single(r => (string?)r["name"] == "hello");
        var setting = rule["actions"]![0]!["parameters"]!.AsArray()
            .Single(s => (int)s!["id"]! == (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount)!;
        Assert.Equal("0", setting["value"]!.ToString());
    }

    [Fact]
    public void What_the_answer_does_not_touch_keeps_the_game_s_own_JSON()
    {
        var war = War;
        var result = Ok(Change(war, "@when(game_starts)\ndef hello():\n    pause(2)"));
        Assert.True(JsonNode.DeepEquals(war["tests"], result["tests"]), "the checks were written again");
        var rules = war["rules"]!.AsArray();
        Assert.All(Enumerable.Range(0, rules.Count), i => Assert.True(JsonNode.DeepEquals(rules[i], result["rules"]![i]), $"rule {i} was written again"));
        Assert.Equal(rules.Count + 1, result["rules"]!.AsArray().Count);
    }

    [Fact]
    public void Warnings_marked_safe_come_back_and_stay_through_a_change()
    {
        var war = (JsonObject)War.DeepClone();
        war["safeChecks"] = new JsonArray("Player 1 has no cell only they can see.", "Rule 3 may run again and again.");
        var full = CodeWriter.Write(war);
        Assert.Contains("marked_safe([\"Player 1 has no cell only they can see.\", \"Rule 3 may run again and again.\"])", full);
        var back = CodeReader.Read(full);
        Assert.True(back.Ok, string.Join("\n", back.Problems));
        Assert.True(JsonNode.DeepEquals(war["safeChecks"], back.Game["safeChecks"]), "the marks came back different");

        // the AI is not shown them, and what it answers keeps the game's
        Assert.DoesNotContain("marked_safe", CodeWriter.Write(war, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false }));
        var changed = CodeChanges.Apply(war, "game.Battles = Number(0)");
        Assert.True(changed.Ok, string.Join("\n", changed.Problems.Select(p => p.Message)));
        Assert.True(JsonNode.DeepEquals(war["safeChecks"], changed.File!["safeChecks"]), "a change dropped the marks");
        var whole = CodeChanges.Apply(war, CodeWriter.Write(war, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false }));
        Assert.True(whole.Ok, string.Join("\n", whole.Problems.Select(p => p.Message)));
        Assert.True(JsonNode.DeepEquals(war["safeChecks"], whole.File!["safeChecks"]), "the whole game sent back dropped the marks");
    }

    /// <summary>v0.54: a game's description and "How to play" are words for people; the code never loses them.</summary>
    [Fact]
    public void What_a_game_says_about_itself_stays_through_code_a_change_and_a_whole_answer()
    {
        var war = (JsonObject)War.DeepClone();
        war["description"] = "A battle for two.";
        war["howToPlay"] = "Your turn:\n- Press \"Battle\".";
        void Kept(JsonObject? game, string where)
        {
            Assert.Equal("A battle for two.", game!["description"]?.ToString());
            Assert.True(JsonNode.DeepEquals(war["howToPlay"], game["howToPlay"]), where);
        }

        var back = CodeReader.Read(CodeWriter.Write(war));
        Assert.True(back.Ok, string.Join("\n", back.Problems));
        Kept(back.Game, "written and read back");
        var plain = (JsonObject)War.DeepClone(); // what the AI is shown: without them
        plain.Remove("description");
        plain.Remove("howToPlay");
        Kept(CodeChanges.Apply(war, "game.Battles = Number(0)").File, "a change");
        Kept(CodeChanges.Apply(war, CodeWriter.Write(plain, new CodeWriteOptions { Pictures = false, WaysToPlay = false })).File, "the whole game sent back");
    }

    /// <summary>A way to play can say its own rules; without them it has the game's.</summary>
    [Fact]
    public void A_way_to_play_has_its_own_how_to_play_or_the_game_s()
    {
        var war = (JsonObject)War.DeepClone();
        war["howToPlay"] = "- Press Battle.";
        var other = (JsonObject)war.DeepClone();
        other["howToPlay"] = "- Press Battle twice.";
        var changes = Card_Game_Engine.Engine.Variants.VariantMerge.Diff(war, other, null).Changes!;
        Assert.Equal("- Press Battle twice.", changes["howToPlay"]?.ToString());
        Assert.Equal("- Press Battle twice.", Card_Game_Engine.Engine.Variants.VariantMerge.Apply(war, changes).Game!["howToPlay"]?.ToString());
        Assert.Equal("- Press Battle.", Card_Game_Engine.Engine.Variants.VariantMerge.Apply(war, new JsonObject()).Game!["howToPlay"]?.ToString());
    }

    [Fact]
    public void Part_of_the_usual_deck_is_written_short()
    {
        var chkobba = Library("chkobba");
        var full = CodeWriter.Write(chkobba);
        Assert.Contains("deck = standard_52(without=[8, 9, 10], faces=\"rank-suit\", starts_at=", full);
        // the AI sees no pictures, so no faces either
        Assert.Contains("deck = standard_52(without=[8, 9, 10], starts_at=", CodeWriter.Write(chkobba, new CodeWriteOptions { Pictures = false }));
        var back = CodeReader.Read(full);
        Assert.True(back.Ok, string.Join("\n", back.Problems));
        Assert.True(JsonNode.DeepEquals(chkobba["startingDeck"], back.Game["startingDeck"]), "the 40 cards came back different");

        // almost that deck: one card renamed, or one missing, keeps the list
        var renamed = (JsonObject)chkobba.DeepClone();
        renamed["startingDeck"]![5]!["name"] = "Six of Luck";
        Assert.Contains("deck = Deck([", CodeWriter.Write(renamed));
        var missing = (JsonObject)chkobba.DeepClone();
        missing["startingDeck"]!.AsArray().RemoveAt(5);
        Assert.Contains("deck = Deck([", CodeWriter.Write(missing));

        // what a model would write
        var hearts = CodeReader.Read(CodeWriter.Write(War).Replace("deck = standard_52(starts_at=", "deck = standard_52(ranks=[Ace, \"K\", 7], suits=[\"heart\", Spades], starts_at="));
        Assert.True(hearts.Ok, string.Join("\n", hearts.Problems));
        Assert.Equal(6, hearts.Game["startingDeck"]!.AsArray().Count);
    }
}

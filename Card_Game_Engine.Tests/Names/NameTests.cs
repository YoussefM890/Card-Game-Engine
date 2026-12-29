using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Variants;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Names;

/// <summary>v0.48: where each named thing is used, renaming it everywhere, duplicating it.</summary>
public class NameTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Game = """
        {
          "width": 3, "height": 1, "startingPosition": 2,
          "modules": ["variables"],
          "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
          "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [1], "label": "Hand"}},
          "variables": [
            {"id": 1, "name": "Bid", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 2, "name": "Bidder", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 3, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Bidding",
             "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "Round over"}]}
          ],
          "functions": [{"name": "best", "inputs": [{"name": "x", "type": "number"}], "formula": "max(x, me.Bid)"}],
          "tables": [{"name": "Seats", "columns": [{"name": "Hand", "type": "cell"}, {"name": "Points", "type": "number"}],
                      "rows": [{"Hand": "0", "Points": "1"}]}],
          "manualTriggers": [{"id": -1, "name": "Pass", "visibleTo": [], "availableWhen": "game.Phase = Bidding and best(North.Bid) > 0"}],
          "rules": [
            {"description": "Bid", "triggers": [{"id": -1, "parameters": []}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "me.Bid + tables.Seats.at(0).Points"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "Round over"}]}]}
          ],
          "startingDeck": [], "tests": [{"name": "ends", "formula": "game.Phase = \"Round over\""}]
        }
        """;

    private static JsonObject Parsed(string json = Game) => JsonNode.Parse(json)!.AsObject();

    /// <summary>The game as JSON text with nothing escaped that needs no escaping (+, quotes inside text stay \").</summary>
    private static string Plain(JsonNode game) =>
        game.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static NamedThing Thing(List<NamedThing> things, string kind, string name) =>
        things.Single(t => t.Kind == kind && t.Name == name);

    [Fact]
    public void Names_in_a_formula_are_read_by_their_words()
    {
        var text = "North.Bid + game.Bidder + best(2) + me.Score + \"Bid\" + Round over + tables.Seats.Hand.count";
        var names = Expression.NamesIn(text, new[] { "Round over" });

        Assert.Equal(new[] { "North", "Bid", "Bidder", "best", "Score", "Bid", "Round over", "Seats", "Hand", "count" }, names.Select(n => n.Name));
        Assert.Equal(new[] { NameKindEnum.Word, NameKindEnum.Member, NameKindEnum.Reference, NameKindEnum.Call,
            NameKindEnum.Member, NameKindEnum.Text, NameKindEnum.Text, NameKindEnum.Table, NameKindEnum.Member, NameKindEnum.Member }, names.Select(n => n.Kind));
        Assert.All(names, n => Assert.Equal(n.Name, text[n.Start..n.End]));
    }

    [Fact]
    public void A_lambda_item_and_the_language_words_are_not_names()
    {
        var names = Expression.NamesIn("me.Hand.at(0).rank + me.Hand.where(c => c.rank > game.Bid).count + row.Score + owner.Bid", null);
        Assert.Equal(new[] { "Hand", "rank", "Hand", "rank", "Bid", "count", "Score", "Bid" }, names.Select(n => n.Name));
    }

    [Fact]
    public void Each_thing_lists_the_places_that_use_it()
    {
        var things = NameUses.Of(Parsed());

        var bid = Thing(things, NameKinds.Variable, "Bid");
        Assert.Contains(bid.Places, p => p.Where == "Rule 1 (Bid): Set Variable: value");
        Assert.Contains(bid.Places, p => p.Where == "Rule 1 (Bid): Set Variable: variable" &&
                                         p.Pointer == "/rules/0/actions/0/parameters/0/value");
        Assert.Contains(bid.Places, p => p.Where == "Function \"best\"");
        Assert.DoesNotContain(Thing(things, NameKinds.Variable, "Bidder").Places, p => p.Where.StartsWith("Rule"));

        Assert.Contains(Thing(things, NameKinds.Function, "best").Places, p => p.Where == "Button \"Pass\": Available when");
        Assert.Contains(Thing(things, NameKinds.Button, "Pass").Places, p => p.Where == "Rule 1 (Bid): when \"Pass\" is pressed");
        Assert.Contains(Thing(things, NameKinds.Player, "North").Places, p => p.Where == "Button \"Pass\": Available when");
        Assert.Contains(Thing(things, NameKinds.Player, "North").Places, p => p.Where == "Cell 0 (Hand): visible to");
        Assert.Equal(2, Thing(things, NameKinds.Choice, "Round over").Places.Count); // the Set Variable and the test, never the definition
        Assert.Contains(Thing(things, NameKinds.Column, "Points").Places, p => p.Pointer == "/rules/0/actions/0/parameters/1/value");
        Assert.Contains(Thing(things, NameKinds.Table, "Seats").Places, p => p.Pointer == "/rules/0/actions/0/parameters/1/value");
        Assert.Contains(Thing(things, NameKinds.Cell, "2").Places, p => p.Where == "The deck's starting cell");
    }

    [Fact]
    public void A_renamed_variable_is_renamed_in_every_formula_and_nowhere_else()
    {
        var result = NameChanges.Rename(Parsed(), NameKinds.Variable, "Bid", "Offer");

        Assert.Empty(result.Problems);
        var game = Plain(result.Game!);
        Assert.Contains("me.Offer + tables.Seats.at(0).Points", game);
        Assert.Contains("best(North.Offer)", game);
        Assert.Contains("max(x, me.Offer)", game);
        Assert.Contains("\"name\":\"Bidder\"", game);
        Assert.Contains("\"name\":\"Offer\"", game);
    }

    [Fact]
    public void A_renamed_choice_follows_in_plain_values_quotes_and_words()
    {
        var result = NameChanges.Rename(Parsed(), NameKinds.Choice, "Round over", "Hand done", "Phase");

        Assert.Empty(result.Problems);
        var game = Plain(result.Game!);
        Assert.Contains("\"value\":\"Hand done\"", game);
        Assert.Contains("game.Phase = \\\"Hand done\\\"", game);
        Assert.Equal(2, result.Changed);
    }

    [Fact]
    public void A_choice_written_without_quotes_renamed_to_a_name_that_cannot_stand_alone_gets_quotes()
    {
        // v0.49 review: "Round over" written bare and renamed to "Round-over" gave game.Phase = Round-over (a subtraction)
        var game = Parsed(Game.Replace("\"availableWhen\": \"game.Phase = Bidding and", "\"availableWhen\": \"game.Phase = Round over and"));

        var result = NameChanges.Rename(game, NameKinds.Choice, "Round over", "Round-over", "Phase");

        Assert.Empty(result.Problems);
        var written = Plain(result.Game!);
        Assert.Contains("game.Phase = \\\"Round-over\\\" and best", written);
        Assert.Contains("game.Phase = \\\"Round-over\\\"\"}", written); // the test's own quotes stay single
    }

    [Fact]
    public void A_rename_keeps_each_way_to_play_and_lays_it_over_the_game_as_it_was()
    {
        // v0.49 review: the ways to play were laid over the game already renamed, against their "was" prints
        var game = Parsed();
        Card_Game_Engine.Engine.Variants.VariantMerge.EnsureIds(game);
        var other = (JsonObject)game.DeepClone();
        other["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"] = "me.Bid * 2";
        var changes = Card_Game_Engine.Engine.Variants.VariantMerge.Diff(game, other).Changes!;
        game["variants"] = new JsonArray(new JsonObject { ["id"] = "double", ["name"] = "Double", ["changes"] = changes });

        var result = NameChanges.Rename(game, NameKinds.Variable, "Bid", "Bet");

        Assert.Empty(result.Problems);
        var renamed = result.Game!;
        var variant = (JsonObject)renamed["variants"]![0]!["changes"]!;
        var plain = (JsonObject)renamed.DeepClone();
        plain.Remove("variants");
        var laid = Card_Game_Engine.Engine.Variants.VariantMerge.Apply(plain, variant);
        Assert.Empty(laid.Warnings);
        Assert.Equal("me.Bet * 2", laid.Game!["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"]!.GetValue<string>());
        Assert.Equal("me.Bet + tables.Seats.at(0).Points", renamed["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"]!.GetValue<string>());
    }

    [Fact]
    public void A_renamed_column_keeps_its_rows_values()
    {
        var result = NameChanges.Rename(Parsed(), NameKinds.Column, "Points", "Score", "Seats");

        Assert.Empty(result.Problems);
        Assert.Equal("1", result.Game!["tables"]![0]!["rows"]![0]!["Score"]!.GetValue<string>());
        Assert.Contains("tables.Seats.at(0).Score", Plain(result.Game));
    }

    /// <summary>Renaming the player North made the side "North-South" of a table's cell "Up-South": it was read as North minus South.</summary>
    [Fact]
    public void A_name_with_a_dash_is_one_name_and_no_subtraction()
    {
        var game = Parsed("""
            {"players": [{"id": -1, "role": "North", "teamId": 1}, {"id": -2, "role": "South", "teamId": 1}], "teams": [{"id": 1, "name": "North-South"}],
             "variables": [{"id": 1, "name": "Speed", "type": 2, "scope": 0, "initialValue": "1", "options": [{"id": 1, "name": "Half"}, {"id": 2, "name": "Half-way"}, {"id": 3, "name": "12"}]}],
             "tables": [{"id": 1, "name": "Seats", "columns": [{"name": "Side", "type": "team"}], "rows": [{"id": 1, "Side": "North-South"}]}],
             "rules": [{"triggers": [{"id": 1, "parameters": []}], "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "Half-way"}]}]}]}
            """);
        var player = NameChanges.Rename(game, NameKinds.Player, "North", "Up");
        Assert.Empty(player.Problems);
        Assert.Equal("North-South", player.Game!["tables"]![0]!["rows"]![0]!["Side"]!.ToString());
        var side = NameChanges.Rename(game, NameKinds.Team, "North-South", "Us");
        Assert.Equal("Us", side.Game!["tables"]![0]!["rows"]![0]!["Side"]!.ToString());
        string Set(JsonObject of) => of["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"]!.ToString();
        Assert.Equal("Half-way", Set(NameChanges.Rename(game, NameKinds.Choice, "Half", "Slow", "Speed").Game!));
        Assert.Equal("Even", Set(NameChanges.Rename(game, NameKinds.Choice, "Half-way", "Even", "Speed").Game!));
        // A rule may set it to a number a formula gives: a person decides
        Assert.Contains("is also a number", NameChanges.Rename(game, NameKinds.Choice, "12", "Dozen", "Speed").Unsure.Single());
    }

    [Fact]
    public void A_name_that_is_taken_is_refused()
    {
        var result = NameChanges.Rename(Parsed(), NameKinds.Variable, "Bid", "bidder");
        Assert.Null(result.Game);
        Assert.Contains("There is already a variable named \"bidder\".", result.Problems);
        Assert.Contains("one of the functions every game has", NameChanges.Rename(Parsed(), NameKinds.Function, "best", "max").Problems[0]);
    }

    [Fact]
    public void A_duplicate_is_a_copy_with_a_new_name_and_id_right_after_it()
    {
        var result = NameChanges.Duplicate(Parsed(), NameKinds.Variable, "Bid", "Bid_2");

        var variables = result.Game!["variables"]!.AsArray();
        Assert.Equal(4, variables.Count);
        Assert.Equal("Bid_2", variables[1]!["name"]!.GetValue<string>());
        Assert.Equal(4, variables[1]!["id"]!.GetValue<int>());
        Assert.Empty(Thing(NameUses.Of(result.Game), NameKinds.Variable, "Bid_2").Places);
    }

    // ---------------------------------------------------------------- every Library game

    /// <summary>The file without what its ways to play change, then the game each way to play makes.</summary>
    private static List<JsonNode> Played(JsonObject file)
    {
        var variants = (file["variants"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        var plain = WithoutPrints(file);
        foreach (var variant in (plain["variants"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>()) variant.Remove("changes");
        return variants.Select(v => VariantMerge.Resolve(file, v["id"]!.ToString()))
            .Select(r => { Assert.Empty(r.Problems); return WithoutPrints(r.Game!); }).Prepend(plain).ToList();
    }

    private static JsonNode WithoutPrints(JsonNode game)
    {
        var copy = game.DeepClone();
        void Strip(JsonNode? node)
        {
            if (node is JsonObject o)
            {
                o.Remove("was");
                foreach (var (_, value) in o.ToList()) Strip(value);
            }
            else if (node is JsonArray a)
            {
                foreach (var item in a) Strip(item);
            }
        }

        Strip(copy["variants"]);
        return copy;
    }

    private static string FirstDifference(JsonNode? a, JsonNode? b, string at)
    {
        if (JsonNode.DeepEquals(a, b)) return "";
        if (a is JsonObject x && b is JsonObject y)
        {
            foreach (var key in x.Select(p => p.Key).Union(y.Select(p => p.Key)))
                if (!JsonNode.DeepEquals(x[key], y[key]))
                    return FirstDifference(x[key], y[key], $"{at}/{key}");
        }
        else if (a is JsonArray l && b is JsonArray m && l.Count == m.Count)
        {
            for (var i = 0; i < l.Count; i++)
                if (!JsonNode.DeepEquals(l[i], m[i]))
                    return FirstDifference(l[i], m[i], $"{at}/{i}");
        }

        return $"{at}: {a?.ToJsonString()} became {b?.ToJsonString()}";
    }

    private static string LibraryFolder([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets", "library");
    }

    public static IEnumerable<object[]> Games() =>
        Directory.GetFiles(LibraryFolder(), "*.json")
            .Where(f => Path.GetFileName(f) != "index.json")
            .OrderBy(f => f)
            .Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    /// <summary>
    /// Every variable, function, table, column, choice, player and side of the game gets a new name: the game must
    /// check and play as before, and the same renames backwards must give the file back as it was.
    /// </summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void A_Library_game_with_every_name_changed_plays_the_same_and_renames_back(string name)
    {
        var original = Parsed(File.ReadAllText(Path.Combine(LibraryFolder(), name + ".json")));
        var order = new[] { NameKinds.Column, NameKinds.Choice, NameKinds.Variable, NameKinds.Function, NameKinds.Table, NameKinds.Player, NameKinds.Team };
        var things = NameUses.Of(original).Where(t => order.Contains(t.Kind)).OrderBy(t => Array.IndexOf(order, t.Kind)).ToList();

        var game = original;
        var done = new List<(NamedThing Thing, string To)>();
        var unsure = 0;
        foreach (var thing in things)
        {
            var to = $"Zq{done.Count + 1}";
            var renamed = NameChanges.Rename(game, thing.Kind, thing.Name, to, thing.Of);
            if (renamed.Problems.Count > 0)
            {
                output.WriteLine($"  {thing.Kind} \"{thing.Name}\": {string.Join(" ", renamed.Problems)}");
                continue; // a name the game itself has twice (the checker says so): left as it is
            }

            foreach (var line in renamed.Unsure) output.WriteLine($"  unsure: {line}");
            unsure += renamed.Unsure.Count;
            game = renamed.Game!;
            done.Add((thing, to));
        }

        // The ones a thing belongs to were renamed after it: back in the other order, with the new names
        var back = game;
        foreach (var (thing, to) in Enumerable.Reverse(done))
        {
            var result = NameChanges.Rename(back, thing.Kind, to, thing.Name, thing.Of);
            Assert.Empty(result.Problems);
            back = result.Game!;
        }

        // A way to play is written again from the renamed game, so its "was" prints (what the game's part looked like
        // when the variant was made) are printed afresh, and what the game gives it by itself is left out (v0.54: a
        // square a moved cell left is not used without a word). The game it makes is the same, and so is everything else.
        foreach (var (was, now) in Played(original).Zip(Played(back)))
            Assert.True(JsonNode.DeepEquals(was, now), $"renaming back did not give the same game: {FirstDifference(was, now, "")}");

        var before = GameChecker.Check(original.Deserialize<global::CreateGame>(Json)!);
        var changed = game.Deserialize<global::CreateGame>(Json)!;
        var after = GameChecker.Check(changed);
        foreach (var check in after) output.WriteLine($"  check {check.Severity}: {check.Message}");
        // v0.49: a choice that was also a variable's name (a Phase "Turn" and game.Turn) is warned about; with every name
        // made unique that warning is gone, by design
        // v0.61: what is said of Player 1 isn't said again of the Player 2 a way to play adds; of "Zq1" and Player 2 it is (Aim Test)
        static bool SharedWord(GameCheck c) => c.Message.Contains("is also the name of");
        static bool OncePerSeat(GameCheck c) => c.Message.StartsWith("Variant ") && c.Message.Contains("has no cell only they can see");
        // v0.60: a called suit or color with another name than the cards' own no longer matches them: the rename said so
        // (Unsure), and the checker says it about a function that compares the two
        // v0.61: the same for a column's name that stayed as it was, because another table has one of that name (Snake)
        bool ToldBefore(GameCheck c) => unsure > 0 && (c.Message.Contains("is not a choice of variable") || c.Message.Contains(": A row of "));
        var expected = before.Where(c => !SharedWord(c) && !OncePerSeat(c)).Select(c => c.Severity).OrderBy(s => s).ToList();
        Assert.Equal(expected, after.Where(c => !ToldBefore(c) && !OncePerSeat(c)).Select(c => c.Severity).OrderBy(s => s));

        // The bots play the game with the renames that need no person: a word that is also another thing's name
        // may be copied from one to the other by name (a variable takes a card's suit), and a person decides those
        var safe = original;
        foreach (var (thing, to) in done)
        {
            var result = NameChanges.Rename(safe, thing.Kind, thing.Name, to, thing.Of);
            if (result.Unsure.Count == 0) safe = result.Game!;
        }

        changed = safe.Deserialize<global::CreateGame>(Json)!;
        Assert.Equal(expected, GameChecker.Check(changed).Where(c => !SharedWord(c) && !OncePerSeat(c)).Select(c => c.Severity).OrderBy(s => s));
        // A fixed seed (v0.53): see CellMovesTests.A_shuffled_Library_game_plays_the_same_and_shuffles_back
        var games = name == "rummy-51" ? 1 : 10;
        var report = Simulator.Run(changed, new SimulationOptions(Games: games, MaxMoves: 20000, TimeLimitSeconds: 300, VaryOptions: true, Seed: 3));
        foreach (var problem in report.Problems) output.WriteLine($"  problem {JsonSerializer.Serialize(problem)}");
        Assert.Equal(games, report.Finished);
    }
}

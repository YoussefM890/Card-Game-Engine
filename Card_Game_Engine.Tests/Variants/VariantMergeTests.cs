using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Variants;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Variants;

/// <summary>
/// Game variants (v0.43): a variant holds only what differs from its game. Laying it over the game and working
/// it out from two games are each other's opposite, on small cases and on every Library game.
/// </summary>
public class VariantMergeTests
{
    private readonly ITestOutputHelper _output;

    public VariantMergeTests(ITestOutputHelper output) => _output = output;

    private const string Game = """
    {
      "name": "Pairs", "width": 3, "height": 1, "startingPosition": 0, "allowUndo": true,
      "board": { "fill": true, "bestHeld": "upright" },
      "grid": { "0": { "id": 0, "label": "Deck", "visibility": 3 }, "1": { "id": 1, "label": "Pile", "visibility": 2 } },
      "players": [{ "id": -1, "role": "Seat 1" }, { "id": -2, "role": "Seat 2" }],
      "variables": [{ "id": 1, "name": "Round", "type": 0, "scope": 0, "initialValue": "1" }],
      "rules": [
        { "id": 1, "description": "Deal", "triggers": [{ "id": 0, "parameters": [] }],
          "actions": [{ "id": 2, "parameters": [{ "id": 1, "value": "0" }, { "id": 2, "value": "1" }] }],
          "rules": [{ "id": 2, "description": "First round", "triggers": [], "actions": [], "rules": [] }] },
        { "id": 3, "description": "Win", "triggers": [{ "id": 8, "parameters": [{ "id": 13, "value": "cards(0) = 0" }] }], "actions": [], "rules": [] }
      ],
      "variants": [{ "id": "3p", "name": "3 players", "changes": {
        "name": null,
        "board": { "bestHeld": "side" },
        "players": [{ "id": -3, "role": "Seat 3" }],
        "variables": [{ "id": 1, "initialValue": "2" }],
        "rules": [
          { "id": 1, "rules": [{ "id": 2, "remove": true }, { "id": 5, "description": "Third seat", "triggers": [], "actions": [], "rules": [] }] },
          { "id": 4, "after": "start", "description": "Shuffle", "triggers": [], "actions": [], "rules": [] }
        ]
      } }]
    }
    """;

    private static JsonObject Parsed(string json = Game) => (JsonObject)JsonNode.Parse(json)!;

    [Fact]
    public void A_game_without_a_variant_chosen_is_the_game_itself()
    {
        var result = VariantMerge.Resolve(Parsed(), null);

        Assert.Empty(result.Problems);
        Assert.Null(result.Game!["variants"]);
        Assert.Equal(2, result.Game["players"]!.AsArray().Count);
    }

    [Fact]
    public void A_variant_changes_only_what_it_names()
    {
        var result = VariantMerge.Resolve(Parsed(), "3p");
        var game = result.Game!;

        Assert.Empty(result.Problems);
        Assert.Empty(result.Warnings);
        Assert.Null(game["name"]); // null removes a field
        Assert.Equal("side", game["board"]!["bestHeld"]!.ToString()); // an object is merged field by field
        Assert.True((bool)game["board"]!["fill"]!);
        Assert.Equal(new[] { "Seat 1", "Seat 2", "Seat 3" }, game["players"]!.AsArray().Select(p => p!["role"]!.ToString()));
        Assert.Equal("2", game["variables"]![0]!["initialValue"]!.ToString());
        Assert.Equal("Round", game["variables"]![0]!["name"]!.ToString());

        var rules = game["rules"]!.AsArray();
        Assert.Equal(new[] { "Shuffle", "Deal", "Win" }, rules.Select(r => r!["description"]!.ToString()));
        var deal = rules[1]!["actions"]!.AsArray(); // v0.52: one list, its inner rules in it
        Assert.Single(deal, item => item!["rule"] == null); // the Deal rule keeps its actions
        Assert.Equal(new[] { "Third seat" }, deal.Where(item => item!["rule"] != null).Select(item => item!["rule"]!["description"]!.ToString()));
        Assert.Null(rules[0]!["after"]);
    }

    [Fact]
    public void A_variant_changes_one_of_the_games_functions_by_id()
    {
        var game = Parsed();
        game["functions"] = JsonNode.Parse("""
            [{ "id": 1, "name": "big", "inputs": [{ "name": "n", "type": "number" }], "formula": "n > 10" },
             { "id": 2, "name": "small", "inputs": [{ "name": "n", "type": "number" }], "formula": "n < 3" }]
            """);
        game["variants"]![0]!["changes"]!["functions"] = JsonNode.Parse("""[{ "id": 1, "formula": "n > 20" }]""");

        var result = VariantMerge.Resolve(game, "3p");

        Assert.Empty(result.Problems);
        var functions = result.Game!["functions"]!.AsArray();
        Assert.Equal(new[] { "big", "small" }, functions.Select(f => f!["name"]!.ToString()));
        Assert.Equal("n > 20", functions[0]!["formula"]!.ToString());
        Assert.Equal("n < 3", functions[1]!["formula"]!.ToString());
    }

    [Fact]
    public void A_variant_changes_one_of_the_games_timers_by_id()
    {
        var game = Parsed();
        game["timers"] = JsonNode.Parse("""
            [{ "id": 1, "name": "Turn_Clock", "time": "30" }, { "id": 2, "name": "Sand", "time": "60", "place": "cell", "cell": 0 }]
            """);
        game["variants"]![0]!["changes"]!["timers"] = JsonNode.Parse("""[{ "id": 1, "time": "10" }]""");

        var result = VariantMerge.Resolve(game, "3p");

        Assert.Empty(result.Problems);
        var timers = result.Game!["timers"]!.AsArray();
        Assert.Equal(new[] { "Turn_Clock 10", "Sand 60" }, timers.Select(t => $"{t!["name"]} {t["time"]}"));
    }

    [Fact]
    public void An_unknown_variant_is_a_problem()
    {
        Assert.Contains("no variant \"5p\"", VariantMerge.Resolve(Parsed(), "5p").Problems[0]);
    }

    [Fact]
    public void A_variant_on_another_board_moves_the_cells_and_the_rules_follow()
    {
        var changes = Parsed("""{ "cells": { "0": 4 }, "width": 4, "height": 2 }""");
        var game = VariantMerge.Apply(VariantMerge.Resolve(Parsed(), null).Game!, changes).Game!;

        Assert.Equal(4, (int)game["width"]!);
        Assert.Equal("Deck", game["grid"]!["4"]!["label"]!.ToString());
        Assert.Equal("4", game["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString());
        Assert.Equal("cards(4) = 0", game["rules"]![1]!["triggers"]![0]!["parameters"]![0]!["value"]!.ToString());
    }

    // v0.62: an action with keys, in the game above without its variant
    private static JsonObject WithKeys(string keys, string more = "")
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        game["manualTriggers"] = JsonNode.Parse($$"""[{"id": -1, "name": "Turn", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 9, "from": [1]}], "keys": {{keys}}{{more}}}]""");
        return game;
    }

    [Fact]
    public void The_cells_a_key_taps_follow_a_variants_board()
    {
        var changes = Parsed("""{ "cells": { "1": 5 }, "width": 4, "height": 2 }""");
        var game = VariantMerge.Apply(WithKeys("""[{"key": "Up", "taps": [1, 0]}, {"key": "Left", "taps": ["if(cards(1) > 0, 1, 0)"]}]"""), changes).Game!;

        Assert.Equal("[5]", game["manualTriggers"]![0]!["picks"]![0]!["from"]!.ToJsonString());
        Assert.Equal("[5,0]", game["manualTriggers"]![0]!["keys"]![0]!["taps"]!.ToJsonString());
        Assert.Contains("cards(5)", game["manualTriggers"]![0]!["keys"]![1]!["taps"]![0]!.ToString());
    }

    [Fact]
    public void A_variant_has_the_games_keys_until_it_says_others()
    {
        var game = WithKeys("""[{"key": "Space"}]""");
        var named = WithKeys("""[{"key": "Space"}]""");
        named["manualTriggers"]![0]!["name"] = "Go";
        var renamed = VariantMerge.Diff(game, named).Changes!;
        Assert.DoesNotContain("keys", renamed.ToJsonString());

        // The game gets another key later: a variant that only renamed the action has it too
        var later = WithKeys("""[{"key": "K", "taps": [1]}]""");
        Assert.Equal("K", VariantMerge.Apply(later, renamed).Game!["manualTriggers"]![0]!["keys"]![0]!["key"]!.ToString());

        var other = WithKeys("""[{"key": "Up", "taps": [1]}, {"key": "Down"}]""", ", \"hideKeys\": true");
        var diff = VariantMerge.Diff(game, other);
        Assert.Empty(diff.Problems);
        Assert.True(VariantMerge.Same(other, VariantMerge.Apply(diff.Game, diff.Changes!).Game));
        Assert.Empty(VariantMerge.Apply(diff.Game, diff.Changes!).Warnings);
    }

    [Fact]
    public void Working_out_the_differences_gives_only_what_differs()
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var other = VariantMerge.Resolve(Parsed(), "3p").Game!;
        other["rules"]![2]!["description"] = "Win the round";

        var diff = VariantMerge.Diff(game, other);
        _output.WriteLine(diff.Changes!.ToJsonString());

        Assert.Empty(diff.Problems);
        Assert.True(VariantMerge.Same(other, VariantMerge.Apply(diff.Game, diff.Changes).Game));
        Assert.Null(diff.Changes["grid"]);
        Assert.Null(diff.Changes["startingPosition"]);
        var win = diff.Changes["rules"]!.AsArray().First(r => (int)r!["id"]! == 3)!.AsObject();
        Assert.Equal(new[] { "id", "was", "description" }, win.Select(f => f.Key)); // not its triggers or actions
    }

    /// <summary>v0.44: a game written apart (by an AI) has no ids and repeats a rule's name under every seat.</summary>
    [Fact]
    public void Rules_with_the_same_name_pair_up_under_their_parents()
    {
        const string rules = """
        [ { "description": "", "triggers": [], "actions": [], "rules": [
              { "description": "Next player", "triggers": [], "actions": [], "rules": [] },
              { "description": "Count", "triggers": [], "actions": [], "rules": [] } ] },
          { "description": "", "triggers": [], "actions": [], "rules": [
              { "description": "Next player", "triggers": [], "actions": [], "rules": [] },
              { "description": "Count", "triggers": [], "actions": [], "rules": [] } ] } ]
        """;
        var game = new JsonObject { ["width"] = 1, ["height"] = 1, ["rules"] = JsonNode.Parse(rules) };
        var same = new JsonObject { ["width"] = 1, ["height"] = 1, ["rules"] = JsonNode.Parse(rules) };
        var nothing = VariantMerge.Diff(game, same, null);
        Assert.Empty(nothing.Problems);
        Assert.False(nothing.Changes!.ContainsKey("rules"));

        // One inner rule reworded in the second parent: only that one differs
        var other = new JsonObject { ["width"] = 1, ["height"] = 1, ["rules"] = JsonNode.Parse(rules) };
        other["rules"]![1]!["rules"]![1]!["finishFirst"] = true;
        var one = VariantMerge.Diff(new JsonObject { ["width"] = 1, ["height"] = 1, ["rules"] = JsonNode.Parse(rules) }, other, null);
        var changed = Assert.Single(one.Changes!["rules"]!.AsArray());
        Assert.Single(changed!["rules"]!.AsArray());
    }

    [Fact]
    public void A_new_order_is_kept()
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var other = (JsonObject)game.DeepClone();
        var rules = other["rules"]!.AsArray();
        var first = rules[0]!;
        rules.RemoveAt(0);
        rules.Add(first);

        var diff = VariantMerge.Diff(game, other);

        Assert.Equal("[3,1]", diff.Changes!["rulesOrder"]!.ToJsonString());
        Assert.True(VariantMerge.Same(other, VariantMerge.Apply(diff.Game, diff.Changes).Game));
    }

    [Fact]
    public void A_part_the_game_gets_under_the_number_of_one_a_variant_added_is_reported()
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var other = (JsonObject)game.DeepClone();
        other["rules"]!.AsArray().Add(Parsed("""{ "id": 9, "description": "Bonus", "triggers": [], "actions": [], "rules": [] }"""));
        var changes = VariantMerge.Diff(game, other).Changes!;
        Assert.Equal("new", changes["rules"]![0]!["was"]!.ToString()); // a part the variant adds says so
        Assert.Empty(VariantMerge.Apply(game, changes).Warnings);
        Assert.Null(VariantMerge.Apply(game, changes).Game!["rules"]![2]!["was"]);

        // Later the game itself gets a rule 9
        game["rules"]!.AsArray().Add(Parsed("""{ "id": 9, "description": "Reshuffle", "triggers": [], "actions": [], "rules": [] }"""));
        var result = VariantMerge.Apply(game, changes);

        Assert.Contains(result.Warnings, w => w.Contains("rule \"Reshuffle\"") && w.Contains("one this variant added"));
    }

    [Fact]
    public void Moving_a_cell_of_the_game_keeps_every_variant_right()
    {
        var file = Parsed();
        file["variants"]!.AsArray().Add(Parsed("""{ "id": "wide", "name": "Wide", "changes": { "cells": { "1": 3 }, "width": 4 } }"""));
        var wideBefore = VariantMerge.Resolve(file, "wide").Game!;
        Assert.Equal("Pile", wideBefore["grid"]!["3"]!["label"]!.ToString());

        // The Deck goes from square 0 to the free square 2, in the game itself
        var moved = VariantMerge.MoveCells(file, new Dictionary<int, int> { [0] = 2 });
        _output.WriteLine(moved.Game!["variants"]!.ToJsonString());

        Assert.Empty(moved.Problems);
        Assert.Equal(2, (int)moved.Game["startingPosition"]!);
        // A variant on the game's own board gets the same move, and what it changes still lands on the right rules
        var same = VariantMerge.Resolve(moved.Game, "3p");
        Assert.Empty(same.Warnings);
        Assert.Equal("Deck", same.Game!["grid"]!["2"]!["label"]!.ToString());
        Assert.Equal(new[] { "Shuffle", "Deal", "Win" }, same.Game["rules"]!.AsArray().Select(r => r!["description"]!.ToString()));
        Assert.Equal("cards(2) = 0", same.Game["rules"]![2]!["triggers"]![0]!["parameters"]![0]!["value"]!.ToString());
        Assert.Equal(3, same.Game["players"]!.AsArray().Count);
        // A variant on a board of its own stays exactly as it was
        var wide = VariantMerge.Resolve(moved.Game, "wide");
        Assert.Empty(wide.Warnings);
        Assert.True(VariantMerge.Same(wideBefore, wide.Game));
    }

    /// <summary>v0.54: the Board page's changes reach the ways to play as a move does.</summary>
    [Fact]
    public void A_row_put_into_the_game_reaches_the_ways_on_its_board_only()
    {
        var file = Parsed();
        file["variants"]!.AsArray().Add(Parsed("""{ "id": "wide", "name": "Wide", "changes": { "cells": { "1": 3 }, "width": 4 } }"""));
        var wideBefore = VariantMerge.Resolve(file, "wide").Game!;
        var (width, height) = ((int)file["width"]!, (int)file["height"]!);

        var made = BoardEdit.Apply(file, new BoardChange { Kind = "insertRow", To = 0 }).Result;

        Assert.Empty(made.Problems);
        Assert.Equal(height + 1, (int)made.Game!["height"]!);
        var same = VariantMerge.Resolve(made.Game, "3p");
        Assert.Empty(same.Warnings);
        Assert.Equal("Deck", same.Game!["grid"]![$"{width}"]!["label"]!.ToString());
        Assert.Equal($"cards({width}) = 0", same.Game["rules"]![2]!["triggers"]![0]!["parameters"]![0]!["value"]!.ToString());
        var wide = VariantMerge.Resolve(made.Game, "wide");
        Assert.Empty(wide.Warnings);
        Assert.True(VariantMerge.Same(wideBefore, wide.Game));
    }

    [Fact]
    public void A_game_changed_where_a_variant_changes_it_too_is_reported()
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var other = (JsonObject)game.DeepClone();
        other["rules"]![1]!["description"] = "Win the round";
        other["variables"]![0]!["initialValue"] = "3";
        var changes = VariantMerge.Diff(game, other).Changes!;

        // Later the game's own Win rule is changed, and its Round variable is taken out
        game["rules"]![1]!["finishFirst"] = true;
        game["variables"]!.AsArray().Clear();
        var result = VariantMerge.Apply(game, changes);

        Assert.Empty(result.Problems);
        Assert.Contains(result.Warnings, w => w.Contains("rule \"Win\"") && w.Contains("changed after a variant changed it"));
        Assert.Contains(result.Warnings, w => w.Contains("variable 1") && w.Contains("no longer has"));
        Assert.Equal("Win the round", result.Game!["rules"]![1]!["description"]!.ToString()); // the variant's change still counts
        Assert.True((bool)result.Game["rules"]![1]!["finishFirst"]!); // and so does the game's
        Assert.Empty(result.Game["variables"]!.AsArray());
    }

    [Fact]
    public void The_order_of_a_steps_parameters_is_no_change()
    {
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var other = (JsonObject)game.DeepClone();
        other["rules"]![0]!["description"] = "Deal two";
        var changes = VariantMerge.Diff(game, other).Changes!;

        // The same game written by another hand (the builder, a file and the AI chat each have their order)
        var turned = (JsonObject)game.DeepClone();
        var parameters = turned["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray();
        var first = parameters[0]!.DeepClone();
        parameters.RemoveAt(0);
        parameters.Add(first);

        Assert.True(VariantMerge.Same(game, turned));
        Assert.Empty(VariantMerge.Apply(turned, changes).Warnings);
    }

    [Fact]
    public void A_mark_made_before_the_order_stopped_counting_still_matches()
    {
        // Until v0.43 a part's print took the parameters in the order they were written
        var game = VariantMerge.Resolve(Parsed(), null).Game!;
        var parameters = game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray();
        var first = parameters[0]!.DeepClone();
        parameters.RemoveAt(0);
        parameters.Add(first); // written 2, 1
        var print = typeof(VariantMerge).GetMethod("Print", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var old = (string)print.Invoke(null, new object[] { game["rules"]![0]!, "rules", true })!;
        var now = (string)print.Invoke(null, new object[] { game["rules"]![0]!, "rules", false })!;
        Assert.NotEqual(old, now);

        var changes = (JsonObject)JsonNode.Parse($$"""{ "rules": [{ "id": 1, "was": "{{old}}", "description": "Deal two" }] }""")!;
        Assert.Empty(VariantMerge.Apply(game, changes).Warnings);
        changes["rules"]![0]!["was"] = "00000000";
        Assert.Contains(VariantMerge.Apply(game, changes).Warnings, w => w.Contains("changed after a variant changed it"));
    }

    [Fact]
    public void Rules_permission_lines_and_tests_get_ids_where_they_have_none()
    {
        var game = Parsed("""
        { "rules": [{ "description": "A", "rules": [{ "description": "A.1" }] }, { "id": 7, "description": "B" }],
          "permissions": { "entries": [{ "description": "P" }] }, "tests": [{ "name": "T" }, { "name": "U" }] }
        """);

        Assert.True(VariantMerge.EnsureIds(game));
        Assert.False(VariantMerge.EnsureIds(game));

        Assert.Equal(8, (int)game["rules"]![0]!["id"]!);
        Assert.Equal(9, (int)game["rules"]![0]!["actions"]![0]!["rule"]!["id"]!); // v0.52: in the rule's list
        Assert.Equal(1, (int)game["permissions"]!["entries"]![0]!["id"]!);
        Assert.Equal(2, (int)game["tests"]![1]!["id"]!);
    }

    [Fact]
    public void An_empty_list_takes_every_part_away_and_a_list_left_out_keeps_them()
    {
        var game = Parsed("""
        { "permissions": { "denyByDefault": true, "entries": [{ "id": 1, "description": "P" }, { "id": 2, "description": "Q" }] },
          "tests": [{ "id": 1, "name": "T" }] }
        """);

        var cleared = VariantMerge.Apply(game, Parsed("""{ "permissions": { "entries": [] } }""")).Game!;
        var kept = VariantMerge.Apply(game, Parsed("""{ "permissions": { "denyByDefault": false } }""")).Game!;

        Assert.Empty(cleared["permissions"]!["entries"]!.AsArray());
        Assert.Single(cleared["tests"]!.AsArray());
        Assert.Equal(2, kept["permissions"]!["entries"]!.AsArray().Count);
    }

    // ---------------------------------------------------------------- every Library game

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
    /// A Library game is changed all over (cells shuffled, a rule out, a rule in, rules reordered, a button and a
    /// permission line changed): the differences must give that very game back, and stay small.
    /// </summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void The_differences_of_a_changed_Library_game_give_it_back(string name)
    {
        var game = Parsed(File.ReadAllText(Path.Combine(LibraryFolder(), name + ".json")));
        game.Remove("variants"); // the game itself: a Library game's own variants are not part of this
        VariantMerge.EnsureIds(game);

        // Only the cells moved: the variant holds the moves and nothing about rules
        var cells = ((JsonObject)game["grid"]!)
            .Where(e => e.Value!["unused"]?.GetValue<bool>() != true && e.Value["mergeTo"] == null)
            .Select(e => int.Parse(e.Key)).OrderBy(id => id).ToList();
        var random = new Random(43);
        var targets = cells.OrderBy(_ => random.Next()).ToList();
        var moves = cells.Zip(targets).Where(m => m.First != m.Second).ToDictionary(m => m.First, m => m.Second);
        var moved = CellMoves.Apply(game, moves);
        var other = moved.Game!;

        var onlyCells = VariantMerge.Diff(game, other, moves);
        Assert.Empty(onlyCells.Problems);
        Assert.Equal(moves.Count > 0 ? new[] { "cells" } : Array.Empty<string>(), onlyCells.Changes!.Select(c => c.Key));

        // And changed all over
        var rules = other["rules"]!.AsArray();
        var copy = (JsonObject)rules[0]!.DeepClone();
        copy["description"] = "A rule of the variant";
        Renumber(copy, 900);
        if (rules.Count > 2) rules.RemoveAt(rules.Count - 2);
        rules.Insert(1, copy);
        var last = rules[^1]!;
        rules.RemoveAt(rules.Count - 1);
        rules.Insert(0, last);
        other["name"] = name + " again";
        if (other["manualTriggers"] is JsonArray { Count: > 0 } buttons) buttons[0]!["name"] = "Another name";
        if (other["permissions"]?["entries"] is JsonArray { Count: > 0 } entries) entries.RemoveAt(0);
        if (other["tests"] is JsonArray { Count: > 0 } tests) tests[^1]!["name"] = "Another test";

        var diff = VariantMerge.Diff(game, other, moves);
        Assert.Empty(diff.Problems);
        var back = VariantMerge.Apply(diff.Game, diff.Changes!);
        Assert.Empty(back.Problems);
        if (moved.Unsure.Count == 0) Assert.Empty(back.Warnings); // (a game that works its cells out by number is told so: Four in a Row)
        var wrong = other.Select(f => f.Key).Union(back.Game!.Select(f => f.Key))
            .Where(key => !VariantMerge.Same(other[key], back.Game![key])).ToList();
        Assert.True(wrong.Count == 0, "the differences did not give the changed game back: " + string.Join(", ", wrong));

        var (whole, changes) = (other.ToJsonString().Length, diff.Changes!.ToJsonString().Length);
        _output.WriteLine($"{name}: the game is {whole} characters, the differences {changes} ({100 * changes / whole}%)");
        Assert.True(changes < whole / 2, "the differences are not much smaller than the game");
    }

    /// <summary>
    /// In Sync for three seats was written as a game of its own, on a bigger board, before variants existed. As a
    /// variant of In Sync it must be far smaller than the game, and give that very game.
    /// </summary>
    [Fact]
    public void A_game_written_apart_becomes_a_small_variant()
    {
        var planning = Path.Combine(LibraryFolder(), "..", "..", "..", "..", ".planning", "in-sync-3-players.json");
        if (!File.Exists(planning)) return; // a private file: not on every machine
        var game = Parsed(File.ReadAllText(Path.Combine(LibraryFolder(), "in-sync.json")));
        var other = Parsed(File.ReadAllText(planning));
        VariantMerge.EnsureIds(game);
        VariantMerge.EnsureIds(other, game);

        var moves = CellMoves.ByLabel(game, other);
        var diff = VariantMerge.Diff(game, other, moves);
        Assert.Empty(diff.Problems);
        Assert.True(VariantMerge.Same(other, VariantMerge.Apply(diff.Game, diff.Changes!).Game));

        var (whole, changes) = (other.ToJsonString().Length, diff.Changes!.ToJsonString().Length);
        _output.WriteLine($"In Sync for 3: the game is {whole} characters, the differences {changes} ({100 * changes / whole}%), moves {moves.Count}");
        foreach (var (key, value) in diff.Changes)
            _output.WriteLine($"  {key}: {(value is JsonArray list ? $"{list.Count} parts, " : "")}{value?.ToJsonString().Length ?? 0} characters");
        foreach (var rule in diff.Changes["rules"] as JsonArray ?? new JsonArray())
            _output.WriteLine($"    rule {rule!["id"]}: {string.Join(", ", rule.AsObject().Select(f => f.Key))}");
    }

    [Fact]
    public void A_cell_the_variant_describes_is_used_even_where_the_game_left_it_unused()
    {
        // v0.46 (Old Maid "Offer"): the AI gave the seat's offer cell a label and visibility but no "unused": false
        var game = Parsed();
        game["grid"]!["2"] = new JsonObject { ["id"] = 2, ["unused"] = true };
        var changes = (JsonObject)JsonNode.Parse("""
            { "grid": { "2": { "label": "Offer", "visibility": 4, "visibleTo": [-1] },
                        "1": { "unused": true, "label": "Old pile" } } }
            """)!;

        var result = VariantMerge.Apply(game, changes).Game!;

        Assert.False(result["grid"]!["2"]!["unused"]!.GetValue<bool>());
        Assert.Equal("Offer", result["grid"]!["2"]!["label"]!.GetValue<string>());
        // A variant that says "unused" itself is taken at its word
        Assert.True(result["grid"]!["1"]!["unused"]!.GetValue<bool>());
    }

    [Fact]
    public void A_variant_that_only_touches_an_unused_cell_keeps_it_unused()
    {
        var game = Parsed();
        game["grid"]!["2"] = new JsonObject { ["id"] = 2, ["unused"] = true };
        var changes = (JsonObject)JsonNode.Parse("""{ "grid": { "2": { "id": 2 } } }""")!;

        var result = VariantMerge.Apply(game, changes).Game!;

        Assert.True(result["grid"]!["2"]!["unused"]!.GetValue<bool>());
    }

    private static void Renumber(JsonObject rule, int id)
    {
        rule["id"] = id;
        var i = 0;
        void Walk(JsonArray? items) // v0.52: the inner rules in the rule's list, inside its blocks too
        {
            foreach (var item in (items ?? new JsonArray()).OfType<JsonObject>())
                if (item["rule"] is JsonObject inner) Renumber(inner, id * 10 + i++);
                else Walk(item["actions"] as JsonArray);
        }

        Walk(rule["actions"] as JsonArray);
    }
}

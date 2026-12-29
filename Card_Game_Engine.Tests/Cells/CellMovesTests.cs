using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Simulation;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>
/// Moving cells (v0.43): a cell that moves takes every mention of it along. Each kind of mention has its own
/// test here, and every Library game is shuffled and shuffled back.
/// </summary>
public class CellMovesTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly ITestOutputHelper _output;

    public CellMovesTests(ITestOutputHelper output) => _output = output;

    /// <summary>A 4 x 2 board: Deck 0, Pile 1, Hand 4 (covers 4 and 5), square 7 Not used, the rest plain.</summary>
    private const string Game = """
    {
      "width": 4, "height": 2, "startingPosition": 0, "startingDeck": [],
      "players": [{ "id": -1, "role": "Seat 1", "perspective": 0 }],
      "grid": {
        "0": { "id": 0, "visibility": 3, "visibleTo": [], "visibleToTeams": [], "label": "Deck" },
        "1": { "id": 1, "visibility": 2, "visibleTo": [], "visibleToTeams": [], "label": "Pile" },
        "4": { "id": 4, "visibility": 2, "visibleTo": [], "visibleToTeams": [], "label": "Hand", "mergeTo": 5, "layout": "row" },
        "7": { "id": 7, "visibility": 3, "visibleTo": [], "visibleToTeams": [], "unused": true }
      },
      "variables": [
        { "id": 1, "name": "Spot", "type": 6, "scope": 0, "initialValue": "1" },
        { "id": 2, "name": "Taken", "type": 5, "scope": 0, "initialValue": "" },
        { "id": 3, "name": "Score", "type": 0, "scope": 1, "initialValue": "cards(4)" },
        { "id": 4, "name": "Points", "type": 0, "scope": 3, "initialValue": "0", "exceptions": [{ "when": "cell(1).top.Rank = 7", "value": "2" }] }
      ],
      "manualTriggers": [{
        "id": -1, "name": "Take", "visibleTo": [-1], "availableWhen": "cards(0) > 0 and cell(1).top.Rank = cell(4).top.Rank", "shownWhen": "",
        "picks": [{ "variable": 2, "from": [1, 4], "which": "this.Suit = cell(1).top.Suit" }]
      }],
      "permissions": { "denyByDefault": false, "entries": [
        { "effect": 0, "cells": [1, 4], "when": "here = 1 or this.Rank > cell(1).top.Rank", "description": "Higher only" }
      ] },
      "rules": [{
        "description": "Deal", "triggers": [{ "id": 0, "parameters": [] }],
        "actions": [
          { "id": 2, "parameters": [{ "id": 1, "value": "0" }, { "id": 2, "value": "4" }, { "id": 0, "value": "cards(0) - 1" }] },
          { "id": 3, "parameters": [{ "id": 5, "value": "0, 1" }] },
          { "id": 6, "parameters": [{ "id": 12, "value": 1 }, { "id": 9, "value": "4" }] },
          { "id": 6, "parameters": [{ "id": 12, "value": 3 }, { "id": 9, "value": "4" }] },
          { "id": 10, "parameters": [{ "id": 9, "value": "Cell 1 holds {cards(1)} cards, total {total(c => c.Points, 0, 1)}." }] }
        ],
        "rules": [{
          "description": "Pile full", "triggers": [{ "id": 8, "parameters": [{ "id": 13, "value": "rank(1, 4, 7) > 0 and game.Spot = 4 and Seat 1.Score > 1" }] }],
          "actions": [{ "id": 2, "parameters": [{ "id": 7, "value": "game.Taken, 1" }, { "id": 8, "value": "from(game.Taken)" }] }]
        }]
      }],
      "tests": [{ "name": "Deck is dealt", "kind": 0, "formula": "cards(0) = 0 and adds(c => c.Points, 7, 1, 4)" }]
    }
    """;

    private static JsonObject Parsed(string json = Game) => (JsonObject)JsonNode.Parse(json)!;

    private static JsonObject Moved(Dictionary<int, int> moves, int? width = null, int? height = null, string json = Game)
    {
        var result = CellMoves.Apply(Parsed(json), moves, width, height);
        Assert.Empty(result.Problems);
        return result.Game!;
    }

    private static string Setting(JsonNode game, int rule, string list, int element, int setting, int? inner = null)
    {
        var node = game["rules"]![rule]!;
        if (inner is { } i) node = node["actions"]!.AsArray().Where(item => item?["rule"] != null).ElementAt(i)!["rule"]!; // v0.52: in the list
        return node[list]![element]!["parameters"]![setting]!["value"]!.ToString();
    }

    [Fact]
    public void A_swap_takes_every_mention_along()
    {
        // Pile 1 and plain cell 2 change places... 2 has no settings, so use a swap of Deck 0 and Pile 1
        var game = Moved(new() { [0] = 1, [1] = 0 });

        Assert.Equal("Pile", game["grid"]!["0"]!["label"]!.ToString());
        Assert.Equal("Deck", game["grid"]!["1"]!["label"]!.ToString());
        Assert.Equal(0, (int)game["grid"]!["0"]!["id"]!);
        Assert.Equal(1, (int)game["startingPosition"]!);

        // rule settings: one cell, a list of cells, a count that is a formula
        Assert.Equal("1", Setting(game, 0, "actions", 0, 0));
        Assert.Equal("4", Setting(game, 0, "actions", 0, 1));
        Assert.Equal("cards(1) - 1", Setting(game, 0, "actions", 0, 2));
        Assert.Equal("1, 0", Setting(game, 0, "actions", 1, 0));
        // a message's {...} parts; the words around them stay as written
        Assert.Equal("Cell 1 holds {cards(0)} cards, total {total(c => c.Points, 1, 0)}.", Setting(game, 0, "actions", 4, 0));
        // rank(cell, cell, rank): the last number is a rank, not a cell; Seat 1.Score is a player's value
        Assert.Equal("rank(0, 4, 7) > 0 and game.Spot = 4 and Seat 1.Score > 1", Setting(game, 0, "triggers", 0, 0, inner: 0));
        Assert.Equal("game.Taken, 0", Setting(game, 0, "actions", 0, 0, inner: 0));

        var button = game["manualTriggers"]![0]!;
        Assert.Equal("cards(1) > 0 and cell(0).top.Rank = cell(4).top.Rank", button["availableWhen"]!.ToString());
        Assert.Equal("[0,4]", button["picks"]![0]!["from"]!.ToJsonString());
        Assert.Equal("this.Suit = cell(0).top.Suit", button["picks"]![0]!["which"]!.ToString());

        var permission = game["permissions"]!["entries"]![0]!;
        Assert.Equal("[0,4]", permission["cells"]!.ToJsonString());
        Assert.Equal("here = 0 or this.Rank > cell(0).top.Rank", permission["when"]!.ToString());

        Assert.Equal("0", game["variables"]![0]!["initialValue"]!.ToString()); // a Cell variable starts at a cell
        Assert.Equal("cell(0).top.Rank = 7", game["variables"]![3]!["exceptions"]![0]!["when"]!.ToString());
        Assert.Equal("2", game["variables"]![3]!["exceptions"]![0]!["value"]!.ToString());
        Assert.Equal("cards(1) = 0 and adds(c => c.Points, 7, 0, 4)", game["tests"]![0]!["formula"]!.ToString());
    }

    [Fact]
    public void The_value_of_a_cell_variable_is_a_cell_and_a_number_variables_is_not()
    {
        var game = Moved(new() { [4] = 2 });

        Assert.Equal("2", Setting(game, 0, "actions", 2, 1)); // Set Variable Spot (a Cell variable) to 4
        Assert.Equal("4", Setting(game, 0, "actions", 3, 1)); // Set Variable Score (a number) to 4
        Assert.Equal("cards(2)", game["variables"]![2]!["initialValue"]!.ToString());
        Assert.Equal("rank(1, 2, 7) > 0 and game.Spot = 2 and Seat 1.Score > 1", Setting(game, 0, "triggers", 0, 0, inner: 0));
    }

    [Fact]
    public void A_games_own_functions_take_their_cells_along()
    {
        var json = Parsed();
        json["functions"] = JsonNode.Parse("""
            [{"id": 1, "name": "spots", "inputs": [], "with": [{"name": "first", "formula": "cell(1).cards"}],
              "formula": "list(cell(1), cell(4)).where(s => s.cards.count > cards(1))"}]
            """);
        var game = Moved(new() { [4] = 2, [1] = 0, [0] = 1 }, json: json.ToJsonString());

        Assert.Equal("list(cell(0), cell(2)).where(s => s.cards.count > cards(0))", game["functions"]![0]!["formula"]!.ToString());
        Assert.Equal("cell(0).cards", game["functions"]![0]!["with"]![0]!["formula"]!.ToString());
    }

    /// <summary>A function's input that is a cell names no cell itself: what calls it does. A sum with it is still worked out.</summary>
    [Theory]
    [InlineData("suit(hand, Hearts) = cards(hand) and cards(4) = 0", "suit(hand, Hearts) = cards(hand) and cards(9) = 0", 0)]
    [InlineData("cards(hand + 1) = 0", "cards(hand + 1) = 0", 1)]
    public void An_input_that_is_a_cell_needs_no_new_number(string formula, string moved, int told)
    {
        var unsure = new List<string>();
        var cells = new FormulaCells { HoldsACell = _ => false, NewNumber = cell => cell == 4 ? 9 : cell };
        Assert.Equal(moved, Expression.MoveCells(formula, cells, false, unsure));
        Assert.Equal(told, unsure.Count);
    }

    [Fact]
    public void A_merged_cell_keeps_its_size_and_leaves_its_squares_not_used()
    {
        var game = Moved(new() { [4] = 2 });

        Assert.Equal("Hand", game["grid"]!["2"]!["label"]!.ToString());
        Assert.Equal(3, (int)game["grid"]!["2"]!["mergeTo"]!);
        Assert.True((bool)game["grid"]!["4"]!["unused"]!);
        Assert.True((bool)game["grid"]!["5"]!["unused"]!); // v0.54: every square it covered, not only its first
    }

    [Fact]
    public void A_cell_used_in_place_of_another_replaces_it()
    {
        var game = Moved(new() { [0] = 1 });

        Assert.Equal("Deck", game["grid"]!["1"]!["label"]!.ToString());
        Assert.True((bool)game["grid"]!["0"]!["unused"]!);
        // what named the Pile (1) now means the cell that sits there; what named the Deck (0) follows it
        Assert.Equal("1, 1", Setting(game, 0, "actions", 1, 0));
        Assert.Equal("[1,4]", game["permissions"]!["entries"]![0]!["cells"]!.ToJsonString());
    }

    [Fact]
    public void A_shift_moves_a_whole_group_at_once()
    {
        var game = Moved(new() { [0] = 1, [1] = 2, [2] = 3, [3] = 0 });

        Assert.Equal("Deck", game["grid"]!["1"]!["label"]!.ToString());
        Assert.Equal("Pile", game["grid"]!["2"]!["label"]!.ToString());
        Assert.Null(game["grid"]!["0"]); // the plain cell 3 came here: plain cells have no settings
        Assert.Equal("1, 2", Setting(game, 0, "actions", 1, 0));
    }

    [Fact]
    public void A_new_board_size_keeps_every_cell_in_its_row_and_column()
    {
        var game = Moved(new(), width: 6, height: 3);

        Assert.Equal(6, (int)game["width"]!);
        Assert.Equal("Hand", game["grid"]!["6"]!["label"]!.ToString());
        Assert.Equal(7, (int)game["grid"]!["6"]!["mergeTo"]!);
        Assert.True((bool)game["grid"]!["9"]!["unused"]!);
        Assert.Equal("6", Setting(game, 0, "actions", 0, 1));
        Assert.Equal("cards(0) > 0 and cell(1).top.Rank = cell(6).top.Rank", game["manualTriggers"]![0]!["availableWhen"]!.ToString());

        // and back: the same game
        var back = Moved(new(), width: 4, height: 2, json: game.ToJsonString());
        var original = Parsed();
        Card_Game_Engine.Models.Global.Classes.RuleFormat.Upgrade(original.AsObject()); // v0.52: written in the one-list shape
        Assert.True(JsonNode.DeepEquals(original, back));
    }

    [Fact]
    public void A_board_too_small_for_a_cell_the_game_names_is_refused()
    {
        var result = CellMoves.Apply(Parsed(), new Dictionary<int, int>(), width: 4, height: 1);

        Assert.Null(result.Game);
        Assert.Contains(result.Problems, p => p.Contains("cell 4 (Hand)") && p.Contains("fall off the board"));
    }

    [Fact]
    public void Moves_that_cannot_be_made_are_refused()
    {
        Assert.Contains("not a cell", CellMoves.Apply(Parsed(), new Dictionary<int, int> { [7] = 2 }).Problems[0]);
        Assert.Contains("the board ends at 7", CellMoves.Apply(Parsed(), new Dictionary<int, int> { [0] = 9 }).Problems[0]);
        Assert.Contains("Two cells", CellMoves.Apply(Parsed(), new Dictionary<int, int> { [0] = 2, [1] = 2 }).Problems[0]);
        Assert.Contains("does not fit", CellMoves.Apply(Parsed(), new Dictionary<int, int> { [4] = 3 }).Problems[0]);
    }

    [Fact]
    public void A_cell_that_is_worked_out_or_compared_by_order_is_listed_for_a_person()
    {
        var json = Game.Replace("\"here = 1 or this.Rank > cell(1).top.Rank\"", "\"here < 4\"")
            .Replace("\"from(game.Taken)\"", "\"1 + Seat 1.Score\"");
        var result = CellMoves.Apply(Parsed(json), new Dictionary<int, int> { [0] = 1, [1] = 0 });

        Assert.Empty(result.Problems);
        Assert.Contains(result.Unsure, u => u.StartsWith("Permission \"Higher only\": When") && u.Contains("by their order"));
        Assert.Contains(result.Unsure, u => u.StartsWith("Rule 1.1 (Pile full): Move Cards") && u.Contains("works a cell number out"));
        Assert.Equal("here < 4", result.Game!["permissions"]!["entries"]![0]!["when"]!.ToString());
    }

    [Fact]
    public void Where_a_cell_is_used_is_listed()
    {
        var uses = CellMoves.Uses(Parsed());

        Assert.Contains("The deck's starting cell", uses[0]);
        Assert.Contains("Rule 1 (Deal): Shuffle Deck: at positions", uses[0]);
        Assert.Contains("Button \"Take\": pick 1, From", uses[4]);
        Assert.Contains("Permission \"Higher only\": When", uses[1]);
        Assert.False(uses.ContainsKey(7));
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
    /// Every one-square cell of the game is sent to another one's square; the game must check and play as before,
    /// and the same moves backwards must give the file back as it was.
    /// </summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void A_shuffled_Library_game_plays_the_same_and_shuffles_back(string name)
    {
        var original = Parsed(File.ReadAllText(Path.Combine(LibraryFolder(), name + ".json")));
        var cells = ((JsonObject)original["grid"]!)
            .Where(e => e.Value!["unused"]?.GetValue<bool>() != true && e.Value["mergeTo"] == null)
            .Select(e => int.Parse(e.Key)).OrderBy(id => id).ToList();
        var random = new Random(43);
        var targets = cells.OrderBy(_ => random.Next()).ToList();
        var moves = cells.Zip(targets).Where(m => m.First != m.Second).ToDictionary(m => m.First, m => m.Second);

        var shuffled = CellMoves.Apply(original, moves);
        Assert.Empty(shuffled.Problems);
        foreach (var line in shuffled.Unsure) _output.WriteLine($"  unsure: {line}");

        var back = CellMoves.Apply(shuffled.Game!, moves.ToDictionary(m => m.Value, m => m.Key));
        Assert.Empty(back.Problems);
        Assert.True(JsonNode.DeepEquals(original, back.Game), "the way back did not give the same game");

        var before = GameChecker.Check(original.Deserialize<global::CreateGame>(Json)!);
        var game = shuffled.Game.Deserialize<global::CreateGame>(Json)!;
        var after = GameChecker.Check(game);
        foreach (var check in after) _output.WriteLine($"  check {check.Severity}: {check.Message}");
        // The one thing a shuffle may change: the tip about a board that isn't symmetric (it is about the looks)
        static IEnumerable<CheckSeverityEnum> Findings(IEnumerable<GameCheck> checks) =>
            checks.Where(c => !c.Message.Contains("isn't symmetric")).Select(c => c.Severity).OrderBy(s => s);
        Assert.Equal(Findings(before), Findings(after));

        if (shuffled.Unsure.Count > 0) return; // a cell worked out by a formula: the game says so, a person moves it
        // Rummy 51's bot games are long (about 18 s each since v0.47, see LibraryGamesTests.FewerGames): one, as the suite runs many at once
        // A fixed seed (v0.53): about one Rummy 51 bot game in three runs for minutes, near MaxMoves, so a random one
        // sometimes missed the time limit; seed 3 plays a game of normal length (about 300 moves)
        var games = Simulation.LibraryGamesTests.GamesOf(name, 20);
        var report = Simulator.Run(game, new SimulationOptions(Games: games, MaxMoves: 20000, TimeLimitSeconds: 300, VaryOptions: true, Seed: 3));
        foreach (var problem in report.Problems) _output.WriteLine($"  problem {JsonSerializer.Serialize(problem)}");
        Assert.Equal(games, report.Finished);
        // A "happens in some game" test needs many games to show (In Sync's "Shells reach 3" misses in about half
        // the runs of 20): LibraryGamesTests judges those over 200 games. Here the tests that hold in every game count.
        Assert.All(report.Tests.Where(t => t.Kind != GameTestKindEnum.Sometimes),
            t => Assert.True(t.Passed, $"test \"{t.Name}\" failed"));
    }
}

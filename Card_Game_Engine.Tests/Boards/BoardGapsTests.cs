using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.Boards;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Variants;

namespace Card_Game_Engine.Tests.Boards;

/// <summary>
/// v0.61: how far apart the cells stand, for the whole board. How they are drawn is tested on the page's side
/// (ClientApp/tests/gaps.test.mjs); here: the file, its code, the ways to play and the board step.
/// </summary>
public class BoardGapsTests
{
    private const string Game = """
    {
      "name": "Squares", "width": 2, "height": 1, "startingPosition": 0,
      "grid": { "0": { "id": 0, "label": "Left", "visibility": 2 }, "1": { "id": 1, "label": "Right", "visibility": 2 } },
      "players": [{ "id": -1, "role": "Player 1" }, { "id": -2, "role": "Player 2" }],
      "rules": [], "startingDeck": [], "manualTriggers": []
    }
    """;

    private static JsonObject With(string? board)
    {
        var game = (JsonObject)JsonNode.Parse(Game)!;
        if (board != null) game["board"] = JsonNode.Parse(board);
        return game;
    }

    private static (string? Width, string? Height) GapsOf(JsonNode? file) =>
        (file?["board"]?["gapWidth"]?.ToString(), file?["board"]?["gapHeight"]?.ToString());

    /// <summary>The whole board stays tight in the middle (nothing said: hands use the free space).</summary>
    private static bool Tight(JsonNode? board) => board?["freeSpace"]?.GetValue<bool>() == false;

    [Fact]
    public void A_gap_is_between_0_and_24_and_the_table_takes_the_nearest()
    {
        Assert.Empty(BoardSettings.Problems(new BoardSettings { GapWidth = 0, GapHeight = 24 }));
        Assert.Empty(BoardSettings.Problems(new BoardSettings()));
        var problems = BoardSettings.Problems(new BoardSettings { GapWidth = -3, GapHeight = 40.5 }).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Contains("gap width -3 is not between 0 and 24", problems[0]);
        Assert.Contains("gap height 40.5 ", problems[1]);

        var table = BoardSettings.ForTable(new BoardSettings { Fill = false, BestHeld = "side", BiggerCards = "none", GapWidth = -3, GapHeight = 40.5 })!;
        Assert.Equal((0, 24, false, "side", "none"), (table.GapWidth, table.GapHeight, table.Fill, table.BestHeld, table.BiggerCards));
        Assert.True(table.FreeSpace);
        Assert.False(BoardSettings.ForTable(new BoardSettings { FreeSpace = false })!.FreeSpace);
        Assert.Null(BoardSettings.ForTable(null));
        Assert.Null(BoardSettings.ForTable(new BoardSettings())!.GapWidth);
    }

    [Theory]
    [InlineData("""{"gapWidth": 0, "gapHeight": 0}""", "fill=True, gap_width=0, gap_height=0")]
    [InlineData("""{"fill": false, "gapHeight": 2.5}""", "fill=False, gap_height=2.5")]
    [InlineData("""{"fill": true, "bestHeld": "side"}""", "fill=True, best_held=\"side\"")]
    [InlineData("""{"gapWidth": 0, "freeSpace": false}""", "fill=True, gap_width=0, free_space=False")]
    [InlineData("""{"gapWidth": 0, "freeSpace": true}""", "fill=True, gap_width=0")]
    public void The_gaps_are_said_in_code_too(string board, string said)
    {
        var code = CodeWriter.Write(With(board));
        Assert.Contains($"board(rows=1, columns=2, {said})", code);

        var read = CodeReader.Read(code);
        Assert.Empty(read.Problems);
        var before = JsonNode.Parse(board)!;
        Assert.Equal((before["gapWidth"]?.ToString(), before["gapHeight"]?.ToString()), GapsOf(read.Game));
        Assert.Equal(before["fill"]?.ToString() ?? "true", read.Game["board"]!["fill"]!.ToString());
        Assert.Equal(Tight(before), Tight(read.Game["board"]));
    }

    [Fact]
    public void A_way_to_play_has_gaps_of_its_own_and_may_go_back_to_the_usual_ones()
    {
        foreach (var (mine, other) in new[] { ((string?)null, (string?)"""{"fill": true, "gapWidth": 0}"""), ("""{"fill": true, "gapWidth": 0, "gapHeight": 2}""", null),
                     ("""{"fill": true, "gapWidth": 0}""", """{"fill": true, "gapHeight": 16}""") })
        {
            var game = With(mine);
            var diff = VariantMerge.Diff((JsonObject)game.DeepClone(), With(other));
            Assert.Empty(diff.Problems);
            var played = VariantMerge.Apply((JsonObject)game.DeepClone(), diff.Changes!);
            Assert.Empty(played.Problems);
            Assert.Equal(GapsOf(With(other)), GapsOf(played.Game));

            // and written as code and read again, it is the same way to play
            game["variants"] = new JsonArray(new JsonObject { ["id"] = "w", ["name"] = "Way", ["changes"] = diff.Changes!.DeepClone() });
            var read = CodeReader.Read(CodeWriter.Write(game));
            Assert.Empty(read.Problems);
            Assert.Equal(GapsOf(With(other)), GapsOf(VariantMerge.Resolve(read.Game, "w").Game));
        }
    }

    [Fact]
    public void A_way_to_play_may_keep_its_board_tight_and_another_may_not()
    {
        foreach (var (mine, other) in new[] { ("""{"gapWidth": 0}""", """{"gapWidth": 0, "freeSpace": false}"""), ("""{"gapWidth": 0, "freeSpace": false}""", """{"gapWidth": 0}""") })
        {
            var game = With(mine);
            var diff = VariantMerge.Diff((JsonObject)game.DeepClone(), With(other));
            Assert.Empty(diff.Problems);
            game["variants"] = new JsonArray(new JsonObject { ["id"] = "w", ["name"] = "Way", ["changes"] = diff.Changes!.DeepClone() });
            var read = CodeReader.Read(CodeWriter.Write(game));
            Assert.Empty(read.Problems);
            Assert.Equal((Tight(With(mine)["board"]), Tight(With(other)["board"])),
                (Tight(read.Game["board"]), Tight(VariantMerge.Resolve(read.Game, "w").Game["board"])));
        }
    }

    private static JsonObject Accepted(string? board)
    {
        var game = With(board);
        foreach (var key in new[] { "name", "rules", "startingDeck", "manualTriggers" }) game.Remove(key);
        return game;
    }

    [Fact]
    public void What_the_person_set_on_the_Board_page_stays_in_the_game_that_is_built_on_it()
    {
        var mine = Accepted("""{"fill": false, "gapWidth": 0}""");
        var (json, _) = FixedBoard.Lay(mine, (JsonObject)JsonNode.Parse("""{"name": "G", "rules": [], "board": {"gapWidth": 16, "gapHeight": 2, "bestHeld": "side"}}""")!);
        Assert.Equal(("0", "2", "false", "side"), (GapsOf(json).Width, GapsOf(json).Height, json["board"]!["fill"]!.ToString(), json["board"]!["bestHeld"]!.ToString()));

        var (tight, _) = FixedBoard.Lay(Accepted("""{"gapWidth": 0, "freeSpace": false}"""), (JsonObject)JsonNode.Parse("""{"name": "G", "rules": [], "board": {"gapWidth": 2, "freeSpace": true}}""")!);
        Assert.True(Tight(tight["board"]));

        Assert.Contains("gap_width=0", FixedBoard.Code(mine));
        var (silent, _) = FixedBoard.LayCode(mine, "game(\"G\")");
        Assert.Equal(("0", null), GapsOf(silent));
        var (said, problems) = FixedBoard.LayCode(mine, "game(\"G\")\nboard(rows=1, columns=2, gap_width=16, gap_height=2)");
        Assert.True(said != null, string.Join("\n", problems));
        Assert.Equal(("0", "2"), GapsOf(said));
    }

    [Fact]
    public void A_board_without_settings_leaves_them_to_the_game()
    {
        var (json, _) = FixedBoard.Lay(Accepted(null), (JsonObject)JsonNode.Parse("""{"name": "G", "rules": [], "board": {"gapWidth": 0, "gapHeight": 0}}""")!);
        Assert.Equal(("0", "0"), GapsOf(json));
        var (code, problems) = FixedBoard.LayCode(Accepted(null), "game(\"G\")\nboard(rows=1, columns=2, gap_width=0, gap_height=0)");
        Assert.True(code != null, string.Join("\n", problems));
        Assert.Equal(("0", "0"), GapsOf(code));
        Assert.Null(FixedBoard.Lay(Accepted(null), (JsonObject)JsonNode.Parse("""{"name": "G", "rules": []}""")!).File["board"]);
    }

    [Fact]
    public void A_change_asked_for_in_the_chat_keeps_the_gaps()
    {
        var (made, problems) = BoardChanges.Apply(Accepted("""{"gapWidth": 0, "gapHeight": 2}"""), JsonNode.Parse("""{"rows": 2, "cells": [{"cell": "Left", "sees": "nobody"}]}"""));
        Assert.True(made != null, string.Join("\n", problems));
        Assert.Equal(("0", "2"), GapsOf(made));
    }
}

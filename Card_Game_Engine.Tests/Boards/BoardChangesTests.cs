using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Boards;

namespace Card_Game_Engine.Tests.Boards;

/// <summary>v0.54, the board step: what the person asks the AI to change on a board they edited by hand.</summary>
public class BoardChangesTests
{
    private static JsonObject Board(int players = 2)
    {
        var made = BoardRequest.Make((JsonObject)JsonNode.Parse($$"""
            {"players": {"max": {{players}} }, "places": [{"name": "Hand", "per": "player", "sees": "owner", "start": "4 each"},
             {"name": "Deck", "per": "player", "sees": "nobody", "start": "the rest"}, {"name": "Discard", "per": "table", "sees": "everyone", "start": "empty"}]}
            """)!, JsonNode.Parse("""[{"side": [[{"place": "Hand", "wide": 3}, {"place": "Deck"}]], "middle": [[{"place": "Discard"}]]}]""")).Boards.Single();
        return new JsonObject
        {
            ["width"] = made.Width, ["height"] = made.Height, ["grid"] = made.Grid.DeepClone(), ["startingPosition"] = made.StartingPosition,
            ["players"] = new JsonArray(made.Players.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["role"] = p.Role, ["perspective"] = (int)p.Perspective }).ToArray()),
        };
    }

    /// <summary>"row,column wide x tall" of a cell, from 1.</summary>
    private static string At(JsonObject board, string label)
    {
        var width = (int)board["width"]!;
        var (key, cell) = ((JsonObject)board["grid"]!).Single(c => c.Value!["label"]?.ToString() == label);
        var (id, last) = (int.Parse(key), int.Parse(cell!["mergeTo"]?.ToString() ?? key));
        return $"{id / width + 1},{id % width + 1} {last % width - id % width + 1}x{last / width - id / width + 1}";
    }

    private static JsonObject Changed(JsonObject board, string change)
    {
        var (made, problems) = BoardChanges.Apply(board, JsonNode.Parse(change));
        Assert.True(made != null, string.Join("\n", problems));
        return made!;
    }

    [Fact]
    public void A_change_for_one_player_is_done_for_the_one_across_too()
    {
        var board = Board();
        Assert.Equal(("3,5 1x1", "1,1 1x1", "3,1 4x1"), (At(board, "Player 1 deck"), At(board, "Player 2 deck"), At(board, "Player 1 hand")));
        // The deck to the left of the hand: both listed cells swap room
        var made = Changed(board, """{"cells": [{"cell": "Player 1 deck", "column": 1}, {"cell": "Player 1 hand", "column": 2}]}""");
        Assert.Equal(("3,1 1x1", "3,2 4x1", "1,5 1x1", "1,1 4x1"),
            (At(made, "Player 1 deck"), At(made, "Player 1 hand"), At(made, "Player 2 deck"), At(made, "Player 2 hand")));
        Assert.Equal("10", made["startingPosition"]!.ToString()); // the deck starts on Player 1's pile, wherever it lies
    }

    [Fact]
    public void Four_players_follow_round_the_table()
    {
        var made = Changed(Board(4), """{"cells": [{"cell": "Player 1 deck", "name": "Player 1 stock", "cards": "scatter"}]}""");
        foreach (var player in new[] { 1, 2, 3, 4 })
            Assert.Contains((JsonObject)made["grid"]!, c => c.Value!["label"]?.ToString() == $"Player {player} stock" && c.Value["layout"]?.ToString() == "scatter");
    }

    [Fact]
    public void What_the_person_did_by_hand_stays()
    {
        var board = Board();
        var grid = (JsonObject)board["grid"]!;
        grid.Single(c => c.Value!["label"]?.ToString() == "Player 2 deck").Value!["label"] = "Their stock";
        var made = Changed(board, """{"rows": 4, "cells": [{"cell": "Player 1 hand", "row": 4}, {"cell": "Player 1 deck", "row": 4, "only": true}], "add": [{"name": "Market", "row": 3, "column": 2, "wide": 2}]}""");
        Assert.Equal(("1,1 1x1", "4,1 4x1", "1,2 4x1", "3,2 2x1"), (At(made, "Their stock"), At(made, "Player 1 hand"), At(made, "Player 2 hand"), At(made, "Market")));
    }

    [Fact]
    public void A_player_cell_is_added_and_taken_off_for_everyone()
    {
        var made = Changed(Board(), """{"rows": 5, "cells": [{"cell": "Player 1 hand", "row": 5}, {"cell": "Player 1 deck", "row": 5}, {"cell": "Discard", "row": 3}], "add": [{"name": "Player 1 field", "row": 4, "column": 1, "wide": 2, "cards": "row"}]}""");
        Assert.Equal(("4,1 2x1", "2,4 2x1"), (At(made, "Player 1 field"), At(made, "Player 2 field")));
        var less = Changed(made, """{"remove": ["Player 1 field"]}""");
        Assert.DoesNotContain((JsonObject)less["grid"]!, c => c.Value!["label"]?.ToString().EndsWith("field") == true);
    }

    /// <summary>Two lanes each: Player 2's left one lies straight above Player 1's right one.</summary>
    private static JsonObject Lanes()
    {
        var board = Changed(Board(), """
            {"rows": 5, "cells": [{"cell": "Player 1 hand", "row": 5}, {"cell": "Player 1 deck", "row": 5}, {"cell": "Discard", "row": 3}],
             "add": [{"name": "Player 1 left lane", "row": 4, "column": 2}, {"name": "Player 1 right lane", "row": 4, "column": 4}]}
            """);
        Assert.Equal(("2,4 1x1", "2,2 1x1"), (At(board, "Player 2 left lane"), At(board, "Player 2 right lane")));
        return board;
    }

    [Fact]
    public void Another_players_cell_placed_wrong_is_turned_unless_it_alone_is_meant()
    {
        // As an AI that places the far seat itself does: left above left
        var made = Changed(Lanes(), """
            {"cells": [{"cell": "Player 2 left lane", "row": 2, "column": 1}, {"cell": "Player 2 right lane", "row": 2, "column": 2},
                       {"cell": "Player 1 left lane", "column": 1}, {"cell": "Player 1 right lane", "column": 2}]}
            """);
        Assert.Equal(("4,1 1x1", "4,2 1x1", "2,5 1x1", "2,4 1x1"),
            (At(made, "Player 1 left lane"), At(made, "Player 1 right lane"), At(made, "Player 2 left lane"), At(made, "Player 2 right lane")));
        var alone = Changed(Lanes(), """
            {"cells": [{"cell": "Player 1 left lane", "column": 1}, {"cell": "Player 2 left lane", "row": 2, "column": 3, "only": true}]}
            """);
        Assert.Equal(("4,1 1x1", "2,3 1x1"), (At(alone, "Player 1 left lane"), At(alone, "Player 2 left lane")));
    }

    [Fact]
    public void Cells_added_or_taken_off_for_both_players_by_name_are_one_change()
    {
        var made = Changed(Lanes(), """
            {"add": [{"name": "Player 2 bank", "row": 3, "column": 1}, {"name": "Player 1 bank", "row": 3, "column": 1}],
             "remove": ["Player 1 left lane", "Player 2 left lane"]}
            """);
        Assert.Equal(("3,1 1x1", "3,5 1x1"), (At(made, "Player 1 bank"), At(made, "Player 2 bank")));
        Assert.DoesNotContain((JsonObject)made["grid"]!, c => c.Value!["label"]?.ToString().EndsWith("left lane") == true);
    }

    [Fact]
    public void A_shared_pile_may_lie_beside_the_lanes_and_two_hands_line_up()
    {
        var made = Changed(Lanes(), """
            {"rows": 4, "columns": 6, "cells": [{"cell": "Player 1 hand", "row": 4, "column": 2}, {"cell": "Player 1 deck", "row": 4, "column": 6},
              {"cell": "Player 1 left lane", "row": 3, "column": 3}, {"cell": "Player 1 right lane", "row": 3, "column": 4},
              {"cell": "Discard", "row": 2, "column": 5, "wide": 1, "tall": 2, "sees": "nobody"}]}
            """);
        Assert.Equal(("4,2 4x1", "1,2 4x1", "2,5 1x2"), (At(made, "Player 1 hand"), At(made, "Player 2 hand"), At(made, "Discard")));
        Assert.Equal(("2,4 1x1", "2,3 1x1"), (At(made, "Player 2 left lane"), At(made, "Player 2 right lane")));
    }

    [Fact]
    public void The_looks_and_names_a_change_set_are_told()
    {
        var made = BoardChanges.Apply(Lanes(), JsonNode.Parse("""
            {"cells": [{"cell": "Discard", "sees": "nobody", "name": "Graveyard"}, {"cell": "Player 1 hand", "sees": "owner"},
                       {"cell": "Player 1 left lane", "cards": "row"}]}
            """));
        Assert.Equal(new[] { "Graveyard", "Player 1 left lane", "Player 2 left lane" }, made.Looks.Order());
        Assert.Equal("Graveyard", Assert.Single(made.Names).Value);
    }

    [Fact]
    public void What_does_not_fit_is_said_in_words()
    {
        var (made, problems) = BoardChanges.Apply(Board(), JsonNode.Parse("""{"cells": [{"cell": "Discard", "row": 3, "column": 1}, {"cell": "Shop", "row": 1}]}"""));
        Assert.Null(made);
        Assert.Contains(problems, p => p.Contains("would lie on"));
        Assert.Contains(problems, p => p.Contains("no cell \"Shop\""));
    }

    [Fact]
    public void A_board_shown_before_is_not_made_again()
    {
        var facts = (JsonObject)JsonNode.Parse("""{"players": 2, "places": [{"name": "Hand", "per": "player", "sees": "owner"}, {"name": "Deck", "per": "table", "sees": "nobody"}]}""")!;
        JsonNode Plan(string name, int wide) => JsonNode.Parse($$"""[{"name": "{{name}}", "side": [[{"place": "Hand", "wide": {{wide}} }]], "middle": [[{"place": "Deck"}]]}]""")!;
        var first = BoardRequest.Make(facts, Plan("One", 3)).Boards.Single();
        // As the app sends it back: the numbers come from the browser
        var shown = (JsonObject)JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(first, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)))!;
        var again = BoardRequest.Make(facts, Plan("Another name", 3), new[] { shown });
        Assert.True(again.Repeated && again.Boards.Count == 0 && again.Problems.Contains(BoardRequest.SameAgain));
        Assert.Single(BoardRequest.Make(facts, Plan("One", 5), new[] { shown }).Boards);
    }

    [Fact]
    public void The_game_starts_its_deck_where_the_board_says_and_keeps_looks_set_by_hand()
    {
        var board = Board();
        var discard = ((JsonObject)board["grid"]!).Single(c => c.Value!["label"]?.ToString() == "Discard").Key;
        board["kept"] = new JsonArray(int.Parse(discard));
        var (file, _) = FixedBoard.Lay(board, (JsonObject)JsonNode.Parse($$"""{"name": "G", "startingPosition": 3, "grid": {"{{discard}}": {"visibility": 3, "layout": "row"} } }""")!);
        Assert.Equal((board["startingPosition"]!.ToString(), "2", null), (file["startingPosition"]!.ToString(), file["grid"]![discard]!["visibility"]!.ToString(), file["grid"]![discard]!["layout"]?.ToString()));
        var (code, problems) = FixedBoard.LayCode(board, "game(\"G\")\ndeck = standard_52()\n");
        Assert.True(code != null, string.Join("\n", problems));
        Assert.Equal(board["startingPosition"]!.ToString(), code!["startingPosition"]!.ToString());
        Assert.Contains("deck starts on", FixedBoard.LayCode(board, "game(\"G\")\ndeck = standard_52(starts_at=Discard)\n").Problems.Single());
    }

    [Theory]
    [InlineData("""{"name": "Stock", "per": "table", "sees": "nobody", "start": "all cards, shuffled"}, {"name": "Hand", "per": "player", "sees": "owner", "start": "empty"}""", "Stock")]
    [InlineData("""{"name": "Hand", "per": "player", "sees": "owner", "start": "4 each"}, {"name": "Draw pile", "per": "player", "sees": "nobody", "start": "the rest, shuffled"}""", "Player 1 draw pile")]
    [InlineData("""{"name": "Hand", "per": "player", "sees": "owner", "start": "dealt: all cards"}, {"name": "Table", "per": "table", "sees": "everyone", "start": "empty"}""", "Table")]
    public void The_deck_starts_on_the_pile_that_holds_the_cards(string places, string on)
    {
        var facts = (JsonObject)JsonNode.Parse($$"""{"players": 2, "places": [{{places}}]}""")!;
        var (side, middle) = (new JsonArray(), new JsonArray());
        foreach (var place in (JsonArray)facts["places"]!)
            (place!["per"]!.ToString() == "player" ? side : middle).Add(new JsonObject { ["place"] = place["name"]!.ToString() });
        var made = BoardRequest.Make(facts, new JsonArray(new JsonObject { ["side"] = new JsonArray(side), ["middle"] = new JsonArray(middle) })).Boards.Single();
        Assert.Equal(on, made.Cells.Single(c => c.Id == made.StartingPosition).Label);
    }
}

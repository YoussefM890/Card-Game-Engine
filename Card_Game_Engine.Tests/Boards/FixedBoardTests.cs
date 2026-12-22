using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Boards;

namespace Card_Game_Engine.Tests.Boards;

/// <summary>v0.54, the board step: a game the AI wrote on the board the person accepted.</summary>
public class FixedBoardTests
{
    private static JsonObject Board()
    {
        var made = BoardRequest.Make((JsonObject)JsonNode.Parse("""
            {"players": {"max": 2}, "places": [{"name": "Hand", "per": "player", "sees": "owner"}, {"name": "Deck", "per": "player", "sees": "nobody"}, {"name": "Lane", "per": "player", "sees": "everyone"}]}
            """)!, JsonNode.Parse("""[{"side": [[{"place": "Hand", "wide": 3}, {"place": "Deck"}], [{"place": "Lane", "count": 2}]]}]""")).Boards.Single();
        return new JsonObject
        {
            ["width"] = made.Width, ["height"] = made.Height, ["grid"] = made.Grid.DeepClone(),
            ["players"] = new JsonArray(made.Players.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["role"] = p.Role, ["perspective"] = (int)p.Perspective }).ToArray()),
        };
    }

    private static JsonObject Cell(JsonObject file, string label) =>
        (JsonObject)((JsonObject)file["grid"]!).Select(c => c.Value!).Single(c => c["label"]?.ToString() == label);

    [Fact]
    public void A_game_in_JSON_keeps_the_board_and_may_say_how_a_cell_looks()
    {
        var board = Board();
        var lane = Cell(board, "Player 1 lane 1")["id"]!.ToString();
        var (file, _) = FixedBoard.Lay(board, (JsonObject)JsonNode.Parse($$"""
            {"name": "G", "width": 9, "height": 9, "rules": [{"description": "R"}],
             "players": [{"id": -2, "role": "Them", "perspective": 1, "teamId": 7}],
             "grid": {"{{lane}}": {"label": "Mine", "visibility": 3, "layout": "row", "mergeTo": 99}, "80": {"label": "New"} } }
            """)!);
        Assert.Equal(board["width"]!.ToString(), file["width"]!.ToString());
        Assert.Equal(("3", "row", null), (Cell(file, "Player 1 lane 1")["visibility"]!.ToString(), Cell(file, "Player 1 lane 1")["layout"]!.ToString(), Cell(file, "Player 1 lane 1")["mergeTo"]?.ToString()));
        Assert.DoesNotContain(((JsonObject)file["grid"]!), c => c.Value!["label"]?.ToString() is "New" or "Mine");
        Assert.Equal(("Player 2", "2", "7"), (file["players"]![1]!["role"]!.ToString(), file["players"]![1]!["perspective"]!.ToString(), file["players"]![1]!["teamId"]!.ToString()));
        Assert.Equal("R", file["rules"]![0]!["description"]!.ToString());
    }

    [Fact]
    public void A_game_in_code_uses_the_boards_cells_by_name()
    {
        var board = Board();
        var written = FixedBoard.Code(board);
        Assert.Contains("Player_1_lane_1", written);
        var (file, problems) = FixedBoard.LayCode(board, """
            game("Lanes")
            game.Phase = Choice("Dealing", "Playing", start="Dealing")
            Stock = PlayerAction("Draw one", name="Draw")

            @when(Stock)
            def draws():
                "Draws a card"
                move_cards(Player_1_deck, Player_1_hand)
            """);
        Assert.True(file != null, string.Join("\n", problems) + "\n" + written);
        Assert.Equal("Lanes", file!["name"]!.ToString());
        Assert.Single((JsonArray)file["rules"]!);
        Assert.Equal(board["width"]!.ToString(), file["width"]!.ToString());
        Assert.Equal(Cell(board, "Player 2 hand")["id"]!.ToString(), Cell(file, "Player 2 hand")["id"]!.ToString());
        var game = file.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(Cell(board, "Player 1 deck")["id"]!.ToString(), game.Rules[0].Actions[0].Parameters.First(p => p.Id == 1).Value);
    }

    [Fact]
    public void Code_that_repeats_the_board_as_it_is_is_fine()
    {
        var board = Board();
        var written = FixedBoard.Code(board);
        Assert.DoesNotContain("Deck(", written);
        var (file, problems) = FixedBoard.LayCode(board, written + "\nStock = PlayerAction(\"Draw one\", name=\"Draw\")\n");
        Assert.True(file != null, string.Join("\n", problems));
        Assert.Equal(((JsonObject)board["grid"]!).Count, ((JsonObject)file!["grid"]!).Count);
    }

    [Fact]
    public void Code_that_changes_the_accepted_board_is_told_so()
    {
        var (file, problems) = FixedBoard.LayCode(Board(), "game(\"Lanes\")\nboard(rows=6, columns=6)\nShop = Cell(6, 6, label=\"Shop\")\n");
        Assert.Null(file);
        Assert.Contains(problems, p => p.Contains("stays as it is"));
    }
}

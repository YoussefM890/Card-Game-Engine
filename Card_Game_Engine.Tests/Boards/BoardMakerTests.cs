using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Boards;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Boards;

/// <summary>v0.54, the board step: a whole board made from one player's side and the middle.</summary>
public class BoardMakerTests
{
    private static BoardsMade Make(int players, string places, string boards, string more = "") =>
        BoardRequest.Make((JsonObject)JsonNode.Parse($$"""{"players": {"min": 1, "max": {{players}}}, "places": [{{places}}]{{more}}}""")!,
            JsonNode.Parse(boards));

    private static MadeBoard One(int players, string places, string board, string more = "")
    {
        var made = Make(players, places, $"[{board}]", more);
        Assert.True(made.Boards.Count == 1, string.Join("\n", made.Problems) + made.Skip);
        return made.Boards[0];
    }

    private static string Place(string name, string per = "player", string sees = "everyone") =>
        $$"""{"name": "{{name}}", "per": "{{per}}", "sees": "{{sees}}"}""";

    /// <summary>The board as text: a cell by its player and its name's first letters, "." for a square not used.</summary>
    private static string Drawn(MadeBoard board)
    {
        var squares = new string[board.Width * board.Height];
        foreach (var cell in board.Cells)
            for (var r = 0; r < cell.Rows; r++)
            for (var c = 0; c < cell.Columns; c++)
                squares[cell.Id + r * board.Width + c] = (cell.Player is { } p ? $"{-p}" : "") + string.Concat(cell.Own.Split(' ').Select(w => w[0]));
        return string.Join("\n", Enumerable.Range(0, board.Height)
            .Select(r => string.Join(" ", squares.Skip(r * board.Width).Take(board.Width).Select(s => (s ?? ".").PadRight(3))).TrimEnd()));
    }

    /// <summary>What a seat sees: the board turned as the play screen turns it (rotateGrid in signalr.functions.ts).</summary>
    private static List<List<string?>> SeenBy(MadeBoard board, int player)
    {
        var grid = Enumerable.Range(0, board.Height).Select(r => Enumerable.Range(0, board.Width).Select(c =>
            board.Cells.FirstOrDefault(x => r >= x.Id / board.Width && r < x.Id / board.Width + x.Rows && c >= x.Id % board.Width &&
                                            c < x.Id % board.Width + x.Columns) is { } cell
                ? (cell.Player is { } owner ? (owner == player ? "mine:" : "other:") : "") + cell.Own : null).ToList()).ToList();
        var turns = board.Players.Single(p => p.Id == player).Perspective switch
        {
            PerspectiveEnum.Right => 1, PerspectiveEnum.Top => 2, PerspectiveEnum.Left => 3, _ => 0,
        };
        for (var t = 0; t < turns; t++)
            grid = Enumerable.Range(0, grid[0].Count).Select(r => Enumerable.Range(0, grid.Count).Select(c => grid[grid.Count - 1 - c][r]).ToList()).ToList();
        return grid;
    }

    private const string Frontline = """
        {"name": "Lanes in front",
         "side": [[{"place": "Hand", "wide": 3}, {"place": "Draw pile"}],
                  [{"place": "Lane", "count": 3, "names": ["Left lane", "Middle lane", "Right lane"]}]],
         "middle": []}
        """;

    private static readonly string FrontlinePlaces = $"{Place("Hand", sees: "owner")}, {Place("Draw pile", sees: "nobody")}, {Place("Lane")}";

    [Fact]
    public void Two_sides_face_each_other_turned_half_way_round()
    {
        var board = One(2, FrontlinePlaces, Frontline);
        // Five wide, not four: three lanes are centred on both sides, so each lane faces a lane
        Assert.Equal("""
            2Dp 2H  2H  2H  2H
            .   2Rl 2Ml 2Ll .
            .   1Ll 1Ml 1Rl .
            1H  1H  1H  1H  1Dp
            """.ReplaceLineEndings("\n"), Drawn(board));
        Assert.Equal("Player 2 left lane", board.Cells.Single(c => c.Player == -2 && c.Own == "Left lane").Label);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Every_player_sees_their_own_side_the_same_way(int players)
    {
        var board = One(players, FrontlinePlaces, Frontline);
        foreach (var seat in board.Players)
        {
            var seen = SeenBy(board, seat.Id);
            var lanes = seen[^2].Where(s => s?.StartsWith("mine:") == true).ToList();
            Assert.Equal(new[] { "mine:Left lane", "mine:Middle lane", "mine:Right lane" }, lanes);
            Assert.Equal(new[] { "mine:Hand", "mine:Draw pile" }, seen[^1].Where(s => s?.StartsWith("mine:") == true).Distinct());
            Assert.True(seen.Count <= BoardMaker.MaxRows);
        }
    }

    [Fact]
    public void A_place_that_comes_a_billion_times_is_too_wide() // (and the server does not make them)
    {
        var made = Make(2, Place("Lane"), """{"side": [[{"place": "Lane", "count": 2000000000}]]}""");
        Assert.Empty(made.Boards);
        Assert.Contains("squares wide", Assert.Single(made.Problems));
    }

    [Fact]
    public void Hearts_comes_out_as_the_Library_has_it()
    {
        var board = One(4, $"{Place("Hand", sees: "owner")}, {Place("Tricks", sees: "nobody")}, {Place("Pass", sees: "owner")}, {Place("Card")}, {Place("Deck", "table", "nobody")}", """
            {"side": [[{"place": "Tricks"}, {"place": "Hand", "wide": 5}], [{"place": "Pass", "wide": 3}], [{"place": "Card"}]],
             "middle": [[{"place": "Deck"}]]}
            """);
        Assert.Equal((7, 7), (board.Width, board.Height));
        Assert.Equal("""
            2T  3H  3H  3H  3H  3H  3T
            2H  .   3P  3P  3P  .   4H
            2H  2P  .   3C  .   4P  4H
            2H  2P  2C  D   4C  4P  4H
            2H  2P  .   1C  .   4P  4H
            2H  .   1P  1P  1P  .   4H
            1T  1H  1H  1H  1H  1H  4T
            """.ReplaceLineEndings("\n"), Drawn(board));
    }

    [Fact]
    public void Three_players_leave_no_empty_edge_where_nobody_sits()
    {
        var board = One(3, $"{Place("Hand", sees: "owner")}, {Place("Books")}, {Place("Pond", "table", "nobody")}", """
            {"side": [[{"place": "Hand", "wide": 5}], [{"place": "Books", "wide": 3}]], "middle": [[{"place": "Pond", "wide": 3, "tall": 3}]]}
            """);
        Assert.Equal(7, board.Width);
        Assert.True(board.Height <= 6, Drawn(board));
        Assert.Equal(new[] { PerspectiveEnum.Bottom, PerspectiveEnum.Left, PerspectiveEnum.Right }, board.Players.Select(p => p.Perspective));
    }

    [Fact]
    public void Play_to_the_right_seats_the_second_player_there() =>
        Assert.Equal(PerspectiveEnum.Right, One(4, Place("Hand"), """{"side": [[{"place": "Hand"}]]}""", """, "turnOrder": "counter-clockwise" """).Players[1].Perspective);

    [Fact]
    public void One_player_has_a_side_and_the_middle() =>
        Assert.Equal("F\n1H", Drawn(One(1, $"{Place("Hand")}, {Place("Foundation", "table")}",
            """{"side": [[{"place": "Hand"}]], "middle": [[{"place": "Foundation"}]]}""")));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Whatever_fits_is_a_board_the_checker_takes(int players)
    {
        // Every mix of sizes, so rows that need the corners, tall cells and wide middles all come by
        var tried = 0;
        foreach (var hand in new[] { 1, 3, 5 })
        foreach (var beside in new[] { 0, 1, 2 })
        foreach (var lanes in new[] { 0, 1, 2, 3, 4 })
        foreach (var tall in new[] { 1, 2 })
        foreach (var middle in new[] { 0, 1, 2, 3 })
        {
            var row = string.Join(", ", new[] { $$"""{"place": "Hand", "wide": {{hand}}}""" }.Concat(beside == 0 ? Array.Empty<string>()
                : new[] { $$"""{"place": "Pile", "count": {{beside}}}""" }));
            var places = new List<string> { Place("Hand", sees: "owner") };
            if (beside > 0) places.Add(Place("Pile"));
            if (lanes > 0) places.Add(Place("Lane"));
            if (middle > 0) places.Add(Place("Shared", "table"));
            var made = Make(players, string.Join(", ", places), $$"""
                [{"side": [[{{row}}]{{(lanes > 0 ? $", [{{\"place\": \"Lane\", \"count\": {lanes}, \"tall\": {tall}}}]" : "")}}],
                  "middle": [{{(middle > 0 ? $"[{{\"place\": \"Shared\", \"wide\": {middle}}}]" : "")}}]}]
                """);
            if (made.Boards.Count == 0)
            {
                Assert.All(made.Problems, p => Assert.DoesNotContain("room for each other", p)); // only ever too big
                continue;
            }

            tried++;
            var board = made.Boards[0];
            Assert.Equal(players * (1 + beside + lanes) + (middle > 0 ? 1 : 0), board.Cells.Count);
            foreach (var seat in board.Players)
                Assert.Equal(Enumerable.Range(1, lanes).Select(i => lanes == 1 ? "mine:Lane" : $"mine:Lane {i}"),
                    SeenBy(board, seat.Id).SelectMany(r => r).Where(s => s?.StartsWith("mine:Lane") == true).Distinct().OrderBy(s => s));
            var game = JsonSerializer.Deserialize<global::CreateGame>(new JsonObject
            {
                ["width"] = board.Width, ["height"] = board.Height, ["grid"] = board.Grid.DeepClone(),
                ["players"] = new JsonArray(board.Players.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["role"] = p.Role, ["perspective"] = (int)p.Perspective }).ToArray()),
            }.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.DoesNotContain(GameChecker.Check(game), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("cell", StringComparison.OrdinalIgnoreCase) && c.Message.Contains("merge"));
        }

        Assert.True(tried > 40, $"{tried}");
    }

    [Theory]
    [InlineData("""{"side": [[{"place": "Hand"}]], "middle": []}""", "\"Deck\" has no cell")]
    [InlineData("""{"side": [[{"place": "Hand"}, {"place": "Deck"}]]}""", "one for the whole table")]
    [InlineData("""{"side": [[{"place": "Hand"}, {"place": "Shop"}]], "middle": [[{"place": "Deck"}]]}""", "\"Shop\", which is not a place")]
    [InlineData("""{"side": [[{"place": "Hand"}, {"place": "Hand"}]], "middle": [[{"place": "Deck"}]]}""", "Two cells are called")]
    [InlineData("""{"side": [[{"place": "Hand", "tall": 4}]], "middle": [[{"place": "Deck"}]]}""", "9 rows high")]
    [InlineData("""{"side": "Hand"}""", "could not be read")]
    public void A_board_that_can_not_be_made_says_why(string board, string says)
    {
        var made = Make(2, $"{Place("Hand", sees: "owner")}, {Place("Deck", "table")}", $"[{board}]");
        Assert.Empty(made.Boards);
        Assert.Contains(made.Problems, p => p.Contains(says));
    }

    [Fact]
    public void Games_a_side_can_not_describe_are_left_to_the_build()
    {
        Assert.NotNull(Make(6, Place("Hand"), "[]").Skip);
        Assert.NotNull(Make(4, Place("Tricks", "team"), "[]").Skip);
        Assert.NotNull(Make(2, "", "[]").Skip);
    }

    [Fact]
    public void Two_boards_that_come_out_the_same_are_one() =>
        Assert.Single(Make(2, FrontlinePlaces, $"[{Frontline}, {Frontline.Replace("Lanes in front", "Another")}]").Boards);

    [Fact]
    public void A_hand_is_its_owners_to_see_and_a_draw_pile_nobodys()
    {
        var grid = One(2, FrontlinePlaces, Frontline).Grid;
        var hand = grid.Select(g => g.Value!).Single(c => c["label"]?.ToString() == "Player 1 hand");
        Assert.Equal((4, "[-1]", "fan"), (hand["visibility"]!.GetValue<int>(), hand["visibleTo"]!.ToJsonString(), hand["layout"]!.ToString()));
        Assert.Equal(3, grid.Select(g => g.Value!).Single(c => c["label"]?.ToString() == "Player 1 draw pile")["visibility"]!.GetValue<int>());
    }
}

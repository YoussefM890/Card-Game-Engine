using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.54: what a person does on the Board page. A board is drawn as text: a letter per cell, "." empty, "x" Not used.</summary>
public class BoardEditTests
{
    /// <summary>A game with this board; every lettered cell is named by its letter and rule 1 deals to <paramref name="named"/>.</summary>
    private static JsonObject Game(string board, char? named = null)
    {
        var rows = board.Split('/');
        var width = rows[0].Length;
        var all = string.Concat(rows);
        var grid = new JsonObject();
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i] == 'x') grid[$"{i}"] = new JsonObject { ["id"] = i, ["unused"] = true };
            if (!char.IsUpper(all[i]) || all.IndexOf(all[i]) != i) continue;
            var cell = new JsonObject { ["id"] = i, ["label"] = all[i].ToString(), ["visibility"] = 4, ["visibleTo"] = new JsonArray(-1) };
            if (all.LastIndexOf(all[i]) is var last && last != i) cell["mergeTo"] = last;
            grid[$"{i}"] = cell;
        }

        var start = all.ToList().FindIndex(char.IsUpper);
        return new JsonObject
        {
            ["width"] = width, ["height"] = rows.Length, ["startingPosition"] = start, ["players"] = new JsonArray(), ["grid"] = grid,
            ["rules"] = named is not { } n ? new JsonArray() : (JsonArray)JsonNode.Parse($$"""
                [{"description": "Deal", "triggers": [{"id": 0, "parameters": []}], "actions": [{"id": 2, "parameters": [{"id": 1, "value": "{{all.IndexOf(n)}}"}]}]}]
                """)!,
        };
    }

    private static string Drawn(JsonObject game)
    {
        var (width, height) = ((int)game["width"]!, (int)game["height"]!);
        var squares = Enumerable.Repeat('.', width * height).ToArray();
        foreach (var (key, cell) in ((JsonObject)game["grid"]!).OrderBy(c => int.Parse(c.Key)))
        {
            var id = int.Parse(key);
            Assert.Equal(id, (int)cell!["id"]!);
            var last = cell["mergeTo"] is { } to ? (int)to : id;
            var letter = cell["unused"]?.ToString() == "true" ? 'x' : cell["label"]?.ToString()[0] ?? '_';
            for (var r = id / width; r <= last / width; r++)
            for (var c = id % width; c <= last % width; c++)
            {
                Assert.Equal('.', squares[r * width + c]); // no two cells on one square
                squares[r * width + c] = letter;
            }
        }

        return string.Join("/", squares.Chunk(width).Select(r => new string(r)));
    }

    private static int At(string board, char cell) => board.Replace("/", "").IndexOf(cell);

    private static string Moved(string board, char cell, int to)
    {
        var made = BoardEdit.Apply(Game(board), new BoardChange { Kind = "move", Cell = At(board, cell), To = to });
        Assert.Empty(made.Result.Problems);
        return Drawn(made.Result.Game!);
    }

    [Theory]
    [InlineData("A.x/xxx", 2, "x.A/xxx")] // onto a square that is not used: the old place is not used
    [InlineData("A.x/xxx", 1, ".Ax/xxx")] // onto a plain empty cell: the old place is one
    [InlineData("AA.x/xxxx", 1, ".AAx/xxxx")]
    [InlineData("AAxx/x..x", 5, "..xx/xAAx")] // a big one over two plain cells: both come where it was
    [InlineData("AAxx/xxxx", 7, "xxxx/xxAA")] // it would stick out: pushed back in
    [InlineData("A./B.", 1, ".A/B.")]
    public void The_empty_squares_a_cell_lands_on_go_where_it_was(string board, int to, string after) => Assert.Equal(after, Moved(board, 'A', to));

    [Theory]
    [InlineData("AB", 1, "BA")]
    [InlineData("AAAB", 3, "BAAA")] // a hand and a pile side by side: they change their order
    [InlineData("BAAA", 0, "AAAB")]
    [InlineData("AAxB", 3, "xBAA")] // what lay under the new place goes where it was, in the same order
    [InlineData("ACBB", 2, "BBCA")]
    [InlineData("A/A/B", 2, "B/A/A")] // the same in a column
    [InlineData("AAx/xxB", 5, "xBx/xAA")] // the PO's case: the square beside the small one was not used, so one that comes free is
    [InlineData("AA./..B", 5, ".B./.AA")]
    [InlineData("AA/BC", 2, "BC/AA")] // onto two cells: both go where it was
    [InlineData("AAx/AAC/xBx", 7, "xCx/BAA/xAA")] // it covers two of them there: both go where it was
    public void Two_cells_change_places(string board, int to, string after) => Assert.Equal(after, Moved(board, 'A', to));

    [Fact]
    public void Cells_that_fit_no_other_way_trade_their_sizes_too()
    {
        var tight = BoardEdit.Apply(Game("ABB/ACC", 'B'), new BoardChange { Kind = "move", Cell = 0, To = 1 });
        Assert.Contains("and sizes", tight.Said);
        Assert.Equal("BAA/BCC", Drawn(tight.Result.Game!));
        Assert.Equal("0", tight.Result.Game!["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString()); // the rule follows B
        Assert.Equal((1, 0), (tight.Selected, tight.Took));
    }

    [Fact]
    public void A_cell_may_take_the_place_of_another()
    {
        var made = BoardEdit.Apply(Game("ABx", 'B'), new BoardChange { Kind = "replace", Cell = 0, To = 1 });
        Assert.Equal("xAx", Drawn(made.Result.Game!));
        Assert.Equal("1", made.Result.Game!["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString());
        Assert.Contains("instead of B", made.Said);
    }

    [Theory]
    [InlineData("Axx/xxx", 0, 4, "AAx/AAx")]
    [InlineData("AAx/AAx", 0, 1, "AAx/xxx")] // smaller: what comes free is like the other empty squares
    [InlineData("AA./AA.", 0, 1, "AA./...")]
    [InlineData("xAx/xxx", 0, 1, "AAx/xxx")] // to the left: its number changes
    [InlineData("ABx/xxx", 0, 1, "AAx/xxx")] // over another cell: that one is part of it
    [InlineData("ABB/xxx", 0, 1, "AAA/xxx")] // over half of one: all of it
    public void A_cell_is_made_bigger_or_smaller(string board, int first, int last, string after)
    {
        var made = BoardEdit.Apply(Game(board, board.Contains('B') ? 'B' : null), new BoardChange { Kind = "resize", Cell = At(board, 'A'), First = first, Last = last });
        Assert.Empty(made.Result.Problems);
        Assert.Equal(after, Drawn(made.Result.Game!));
        Assert.Equal(first, made.Selected);
        if (!board.Contains('B')) return;
        Assert.Equal("0", made.Result.Game!["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString());
        Assert.Contains("B is part of it", made.Said);
    }

    [Fact]
    public void Merging_keeps_what_the_squares_say_and_empty_ones_become_a_cell()
    {
        var game = Game("x.B/xxx");
        ((JsonObject)game["grid"]!["2"]!).Remove("visibility");
        game["grid"]!["1"] = JsonNode.Parse("""{"id": 1, "visibility": 3, "visibleTo": [], "layout": "row"}""");
        var made = BoardEdit.Apply(game, new BoardChange { Kind = "merge", First = 0, Last = 2 }).Result.Game!;
        Assert.Equal("BBB/xxx", Drawn(made));
        Assert.Equal(("3", "row"), (made["grid"]!["0"]!["visibility"]!.ToString(), made["grid"]!["0"]!["layout"]!.ToString()));
        var empty = BoardEdit.Apply(Game("Bxx/xxx"), new BoardChange { Kind = "merge", First = 4, Last = 5 }).Result.Game!;
        Assert.Equal(5, (int)empty["grid"]!["4"]!["mergeTo"]!);
        Assert.Null(empty["grid"]!["4"]!["unused"]);
    }

    [Fact]
    public void A_cell_is_split_into_cells_seen_by_the_same_players()
    {
        var made = BoardEdit.Apply(Game("AAx"), new BoardChange { Kind = "split", Cell = 0 }).Result.Game!;
        Assert.Equal("A_x", Drawn(made));
        Assert.Equal("[-1]", made["grid"]!["1"]!["visibleTo"]!.ToJsonString());
        Assert.NotEmpty(BoardEdit.Apply(Game("Ax"), new BoardChange { Kind = "split", Cell = 0 }).Result.Problems);
    }

    [Theory]
    [InlineData("AB/AC", "insertRow", 1, "AB/Ax/AC")] // the merged cell it goes through grows, the others move on
    [InlineData("AB/AC", "insertRow", 2, "AB/AC/xx")]
    [InlineData("AB/..", "insertColumn", 0, ".AB/...")]
    [InlineData("AAB/xxC", "insertColumn", 1, "AAAB/xxxC")]
    [InlineData("AAB/xxC", "removeColumn", 0, "AB/xC")] // and gets smaller, also when its first square goes
    [InlineData("AB/xx/.C", "removeRow", 1, "AB/.C")]
    public void Rows_and_columns_are_put_in_and_taken_out(string board, string kind, int at, string after)
    {
        var made = BoardEdit.Apply(Game(board, board.Contains('C') ? 'C' : 'A'), new BoardChange { Kind = kind, To = at });
        Assert.Empty(made.Result.Problems);
        Assert.Equal(after, Drawn(made.Result.Game!));
        var rule = made.Result.Game!["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString();
        Assert.Equal(after.Replace("/", "").IndexOf(board.Contains('C') ? 'C' : 'A').ToString(), rule);
    }

    [Fact]
    public void A_row_with_a_cell_a_rule_names_stays()
    {
        var kept = BoardEdit.Apply(Game("AB/xC", 'C'), new BoardChange { Kind = "removeRow", To = 1 });
        Assert.Null(kept.Result.Game);
        Assert.Contains(kept.Result.Problems, p => p.Contains("(C)"));
        var gone = BoardEdit.Apply(Game("AB/xC"), new BoardChange { Kind = "removeRow", To = 1 });
        Assert.Equal("AB", Drawn(gone.Result.Game!));
        Assert.Contains("with C", gone.Said);
        Assert.NotEmpty(BoardEdit.Apply(Game("AB"), new BoardChange { Kind = "removeRow", To = 0 }).Result.Problems);
    }

    /// <summary>Whatever is moved where, no cell is lost, none lies on another, and the empty squares are as many as before.</summary>
    [Theory]
    [InlineData("AAx/BC./DDD")]
    [InlineData("AABB/xCCx/D.EF")]
    [InlineData("AAB/AAC/DxE")]
    [InlineData("AxB/CCC/DDx/EEE")]
    public void Any_move_keeps_every_cell_and_every_empty_square(string board)
    {
        var letters = board.Where(char.IsUpper).Distinct().ToList();
        foreach (var cell in letters)
            for (var to = 0; to < board.Replace("/", "").Length; to++)
            {
                var made = BoardEdit.Apply(Game(board, letters[0]), new BoardChange { Kind = "move", Cell = At(board, cell), To = to });
                if (made.Result.Game == null)
                {
                    Assert.Contains("already", made.Result.Problems.Single());
                    continue;
                }

                var after = Drawn(made.Result.Game);
                Assert.True(board.Count(c => c == 'x') == after.Count(c => c == 'x') && board.Count(c => c == '.') == after.Count(c => c == '.')
                            && letters.All(after.Contains), $"{board}: {cell} to {to} gave {after}");
                Assert.Equal(after.Replace("/", "").IndexOf(letters[0]).ToString(), made.Result.Game["rules"]![0]!["actions"]![0]!["parameters"]![0]!["value"]!.ToString());
            }
    }
}

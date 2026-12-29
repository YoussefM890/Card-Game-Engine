using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// v0.61 (the PO's idea): from a cell to other cells. "Go" leads to one cell (cell.up(3)), "path" gives all cells on the way,
/// nearest first (cell.path(up, until c => c.count > 0)). The board, * a card, [ ] merged, x not used:
/// <code>
///  0  1  2* [3  3]
///  5  6  7  [3  3]
/// 10 11 12  13 14
/// [15 15 15 15] x
/// 20 21 22* 23 24
/// </code>
/// </summary>
public class CellWaysTests
{
    private const string Board = """
        {
          "width": 5, "height": 5, "startingPosition": 20,
          "modules": ["variables", "tables"],
          "grid": {"3": {"mergeTo": 9}, "15": {"mergeTo": 18}, "19": {"unused": true}},
          "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
          "variables": [
            {"id": 1, "name": "Heading", "type": 2, "scope": 0, "initialValue": "Right",
             "options": [{"id": 1, "name": "Up"}, {"id": 2, "name": "Right"}, {"id": 3, "name": "Down left"}, {"id": 4, "name": "Nowhere"}]},
            {"id": 2, "name": "Head", "type": 6, "scope": 0, "initialValue": "12"},
            {"id": 3, "name": "Steps", "type": 0, "scope": 0, "initialValue": "2"},
            {"id": 4, "name": "Colour", "type": 2, "scope": 0, "initialValue": "Red", "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}]}],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "manualTriggers": [{"id": 1, "name": "Pass", "availableWhen": "FORMULA"}],
          "rules": []
        }
        """;

    private static TestGame NewGame()
    {
        var game = new TestGame(Board.Replace("FORMULA", "Yes"));
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("5 of Hearts", 2);
        game.Place("6 of Spades", 22);
        return game;
    }

    [Theory]
    [InlineData("cell(12).up", 7)]
    [InlineData("cell(12).up(2)", 2)]
    [InlineData("cell(12).up(0)", 12)]
    [InlineData("cell(12).up(-2)", 22)] // a number under 0 goes the other way; the merged cell is one step
    [InlineData("cell(12).left", 11)]
    [InlineData("cell(12).left(edge)", 10)]
    [InlineData("cell(10).left(edge)", 10)]
    [InlineData("cell(12).right(edge)", 14)]
    [InlineData("cell(12).up(1).right", 3)] // the merged cell that covers the square
    [InlineData("cell(12).up_right", 3)]
    [InlineData("cell(12).up_left(2)", 0)]
    [InlineData("cell(12).down", 15)]
    [InlineData("cell(12).down(2)", 22)] // straight on after a merged cell
    [InlineData("cell(3).down", 13)]
    [InlineData("cell(3).left", 2)]
    [InlineData("cell(18).up", 10)] // a covered square is its merged cell, which counts by its first square
    [InlineData("cell(20).up(2).right(3)", 13)] // a knight's way: turn after the first
    [InlineData("cell(12).go(up)", 7)]
    [InlineData("cell(12).go(up, 2)", 2)]
    [InlineData("cell(12).go(\"Up left\")", 6)]
    [InlineData("game.Head.go(game.Heading)", 13)]
    [InlineData("game.Head.go(game.Heading, game.Steps)", 14)]
    [InlineData("cell(12).up(while c => c.count = 0)", 7)] // before the card
    [InlineData("cell(12).up(until c => c.count > 0)", 2)] // on the card
    [InlineData("cell(2).down(while c => c.count = 0)", 15)]
    [InlineData("cell(7).up(while c => c.count = 0)", 7)] // the first one isn't: stays
    public void Go_leads_to_one_cell(string formula, int cell) => Assert.Equal(cell, NewGame().Eval(formula).AsNumber());

    [Theory]
    [InlineData("cell(12).up(3)")]
    [InlineData("cell(12).right(3)")]
    [InlineData("cell(0).up")]
    [InlineData("cell(15).right")] // a square the game doesn't use
    [InlineData("cell(14).up(2)")] // the merged cell is the top
    [InlineData("cell(12).left(until c => c.count > 0)")] // no card that way
    [InlineData("cell(0).up.right.down")] // on from no cell
    [InlineData("cell(19).up")]
    public void Past_the_edge_there_is_no_cell(string formula)
    {
        var game = NewGame();
        Assert.False(game.Eval($"{formula}.exists").AsBool());
        Assert.Equal(0, game.Eval($"{formula}.count").AsNumber());
        Assert.Equal(0, game.Eval($"{formula}.path(up).count").AsNumber());
        Assert.False(game.Eval($"{formula} = 7").AsBool());
        Assert.True(game.Eval($"{formula} <> 7").AsBool());
        Assert.False(game.Eval($"{formula} < 7 or {formula} >= 7").AsBool());
        Assert.Throws<NothingYetException>(() => game.Eval($"cards({formula})")); // a step that needs the cell says so
    }

    [Theory]
    [InlineData("cell(12).path(up)", "7, 2")]
    [InlineData("cell(12).path(up, left)", "7, 2, 11, 10")]
    [InlineData("cell(12).path(left, 1)", "11")]
    [InlineData("cell(12).path(up, until c => c.count > 0)", "7, 2")]
    [InlineData("cell(12).path(up, while c => c.count = 0)", "7")]
    [InlineData("cell(12).path(straight)", "7, 2, 15, 22, 11, 10, 13, 14")]
    [InlineData("cell(12).path(diagonal, 1)", "6, 3, 15")] // the merged cells are there once
    [InlineData("cell(12).path(around, 1)", "7, 15, 11, 13, 6, 3")]
    [InlineData("cell(14).path(up)", "3")]
    [InlineData("cell(0).path(up)", "")]
    [InlineData("game.Head.path(game.Heading)", "13, 14")]
    [InlineData("cell(12).path(up, edge)", "7, 2")]
    public void Path_gives_the_cells_on_the_way(string formula, string cells) => Assert.Equal(cells, NewGame().Eval(formula).ToString());

    [Fact]
    public void A_path_is_a_list_like_any_other()
    {
        var game = NewGame();
        Assert.Equal(1, game.Eval("cell(12).path(up).count(c => c.count > 0)").AsNumber());
        Assert.Equal("5 of Hearts", game.Eval("cell(12).path(up, until c => c.count > 0).last.top.Name").ToString());
        Assert.True(game.Eval("cell(12).path(around).has(2)").AsBool());
        Assert.False(game.Eval("cell(12).path(left, right).any(c => c.count > 0)").AsBool());
        Assert.Equal("5 of Hearts", game.Eval("cell(12).path(up).cards").ToString());
        Assert.Equal("2", game.Eval("list(cell(12), cell(13)).path(up).where(c => c.top.Suit = Hearts)").ToString());
    }

    [Theory]
    [InlineData("cell(12).row", 3)]
    [InlineData("cell(12).column", 3)]
    [InlineData("cell(12).wide + cell(12).tall", 2)]
    [InlineData("cell(3).wide * 10 + cell(3).tall", 22)]
    [InlineData("cell(9).column", 4)] // covered by 3
    [InlineData("cell(18).row", 4)]
    [InlineData("cell(15).wide", 4)]
    public void A_cell_knows_its_place(string formula, int number) => Assert.Equal(number, NewGame().Eval(formula).AsNumber());

    [Theory]
    [InlineData("cell(12).go(game.Steps)", "takes a direction")]
    [InlineData("cell(12).go(nowhere)", "is not a direction")]
    [InlineData("cell(12).go(up, left)", "one direction")]
    [InlineData("cell(12).up(left)", "goes up")]
    [InlineData("cell(12).path(up, 2, edge)", "how far twice")]
    [InlineData("cell(12).path(2)", "takes a direction")]
    [InlineData("cell(12).path(up, c => c.count > 0)", "write until c => ...")]
    [InlineData("cell(12).path(up, until c => c.top)", "needs yes/no")]
    [InlineData("cell(12).path(up).any(until c => c.count > 0)", "where a way over the board stops")]
    [InlineData("cell(12).row(2)", "nothing between brackets")]
    [InlineData("cell(12).go(game.Colour)", "no direction among its choices")]
    [InlineData("cell(12).upp", "Did you mean up")]
    [InlineData("game.Steps.up", "cell(17).up")]
    [InlineData("cell(12).path(top)", "is not a direction")]
    public void The_checks_say_what_is_wrong(string formula, string says)
    {
        Assert.Contains(Says(formula), m => m.Contains(says));
        Assert.ThrowsAny<ExpressionException>(() => NewGame().Eval(formula).AsBool());
    }

    [Theory]
    [InlineData("game.Head.path(up, left, until c => c.count > 0).any(c => c.top.Suit = Hearts)")]
    [InlineData("game.Head.go(game.Heading).exists and game.Head.down(while c => c.count = 0) = game.Head.left(edge)")]
    [InlineData("game.Head.row = 3 and game.Head.path(around, 1).count = 8")]
    public void The_checks_take_what_is_right(string formula) => Assert.Empty(Says(formula));

    private static List<string> Says(string formula)
    {
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(Board.Replace("FORMULA", System.Text.Json.JsonEncodedText.Encode(formula).ToString()),
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        return GameChecker.Check(game).Select(c => c.Message).Where(m => m.Contains("Pass") || m.Contains(formula)).Where(m => !m.Contains("has no rule")).ToList();
    }

    /// <summary>A game whose table of squares has a column called Up or Row (Chess, Snake) means its own, as before.</summary>
    [Fact]
    public void A_column_of_the_games_own_comes_first()
    {
        var game = new TestGame(Board.Replace("FORMULA", "Yes").Replace("\"rules\": []", """
            "rules": [],
            "tables": [{"id": 1, "name": "Squares", "columns": [{"name": "Square", "type": "cell"}, {"name": "Up", "type": "number"}],
                        "key": "Square", "rows": [{"Square": 12, "Up": 99}, {"Square": 13, "Up": 98}]}]
            """));
        Assert.Equal(99, game.Eval("cell(12).Up").AsNumber());
        Assert.Equal(11, game.Eval("cell(12).left").AsNumber());
    }

    [Fact]
    public void Cells_moved_on_the_board_keep_their_ways()
    {
        var unsure = new List<string>();
        var game = new FormulaCells { HoldsACell = name => name == "Head", NewNumber = n => n + 100 };
        Assert.Equal("cell(112).up(3).count = 0 and game.Head.up = 107 and game.Head.path(up, 2).has(cell(102))",
            Expression.MoveCells("cell(12).up(3).count = 0 and game.Head.up = 7 and game.Head.path(up, 2).has(cell(2))", game, false, unsure));
        Assert.Empty(unsure);
    }

    /// <summary>Between the brackets of a way, left is the direction, also in a game with a player called Left.</summary>
    [Fact]
    public void A_player_called_Left_hides_no_direction()
    {
        var game = new TestGame(Board.Replace("FORMULA", "Yes").Replace("\"North\"", "\"Left\"").Replace("\"South\"", "\"Up\""));
        Assert.Equal(11, game.Eval("cell(12).go(left)").AsNumber());
        Assert.Equal(11, game.Eval("cell(12).go(Left)").AsNumber());
        Assert.Equal(4, game.Eval("cell(12).path(Up, Left).count").AsNumber());
    }

    /// <summary>Each cell of a way is a cell, so a number it is compared with is one too; a column of the game's own called Up is not.</summary>
    [Fact]
    public void Each_cell_of_a_way_moves_with_the_board()
    {
        var game = new FormulaCells { HoldsACell = name => name == "Head", OwnColumn = name => name == "Left", NewNumber = n => n + 100 };
        string Moved(string formula) => Expression.MoveCells(formula, game, false, new List<string>());
        Assert.Equal("game.Head.up(until c => c = 102)", Moved("game.Head.up(until c => c = 2)"));
        Assert.Equal("game.Head.path(up).any(c => c = 102 and c.count = 2)", Moved("game.Head.path(up).any(c => c = 2 and c.count = 2)"));
        Assert.Equal("game.Head.path(up).where(c => c.up <> 102).first = 107", Moved("game.Head.path(up).where(c => c.up <> 2).first = 7"));
        Assert.Equal("game.Head.Left = 2", Moved("game.Head.Left = 2"));
        Assert.Equal("game.Head.path(up).count = 2", Moved("game.Head.path(up).count = 2"));
        Assert.Equal("game.Head.path(up).random = 102", Moved("game.Head.path(up).random = 2"));
        Assert.Equal("game.Head.path(up).random(2).last = 102", Moved("game.Head.path(up).random(2).last = 2"));
    }

    [Fact]
    public void The_words_of_a_way_are_no_names_of_the_game() =>
        Assert.Equal(new[] { "count", "Up" }, Expression.NamesIn("here.path(up, left, until c => c.count = Up)", null).Select(n => n.Name)
            .Where(n => n != "here").ToArray());
}

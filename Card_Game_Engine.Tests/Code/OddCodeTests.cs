using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Code;

/// <summary>
/// v0.54: code and formulas come from outside, so whatever is sent gets an answer in words: nothing nested or
/// counted without end may stop the server, and a small slip is told with its line.
/// </summary>
public class OddCodeTests
{
    private static JsonObject War =>
        (JsonObject)JsonNode.Parse(File.ReadAllText(CodeGames.PathOf(CodeGames.All().First(f => f.Replace('\\', '/').EndsWith("/war.json")))))!;

    private static string Problems(CodeChangeResult result) => string.Join("\n", result.Problems.Select(p => p.Message));

    private static string Many(string text, int times) => string.Concat(Enumerable.Repeat(text, times));

    public static IEnumerable<object[]> Deep() => new[]
    {
        "x = " + Many("(", 20000) + "1" + Many(")", 20000),
        "x = " + Many("[", 20000) + "1" + Many("]", 20000),
        "x = " + Many("f(", 20000) + "1" + Many(")", 20000),
        "x = " + Many("not ", 20000) + "1",
        "x = " + Many("-", 20000) + "1",
        "x = " + Many("lambda c: ", 20000) + "1",
        "x = a" + Many(".b", 20000),
        "x = a" + Many("(1)", 20000),
        "def rule():\n" + string.Concat(Enumerable.Range(1, 13).Select(i => new string(' ', i) + "if x:\n")) + new string(' ', 14) + "pass",
    }.Select(code => new object[] { code });

    [Theory]
    [MemberData(nameof(Deep))]
    public void Code_nested_without_end_is_told_not_read(string code)
    {
        var result = CodeChanges.Apply(null, code);
        Assert.Null(result.File);
        Assert.Contains("write it simpler", Problems(result));
    }

    [Fact]
    public void Blocks_and_brackets_a_game_could_have_are_read()
    {
        var blocks = string.Concat(Enumerable.Range(1, 12).Select(i => new string(' ', i * 4) + $"if cards({Many("(", 20)}P1_Deck{Many(")", 20)}) > {i}:\n"));
        var result = CodeChanges.Apply(War, "@when(game_starts)\ndef deep():\n" + blocks + new string(' ', 52) + "shuffle(P1_Deck)");
        Assert.Equal("", Problems(result));
    }

    [Fact]
    public void A_formula_nested_or_long_without_end_is_an_error_in_words()
    {
        foreach (var formula in new[]
                 {
                     Many("(", 20000) + "1" + Many(")", 20000), Many("not ", 20000) + "Yes", Many("-", 20000) + "1", Many("abs(", 20000) + "1" + Many(")", 20000),
                     "1" + Many("+1", 20000), "Yes" + Many(" and Yes", 20000), "Yes" + Many(" or Yes", 20000), "game" + Many(".a", 20000),
                 })
            Assert.Contains("inside each other", ReadError(formula).Replace("in a row", "inside each other"));
        Assert.Contains("inside each other", Assert.ThrowsAny<Exception>(() => Expression.FromPython(Many("(", 20000) + "1" + Many(")", 20000), new FormulaCode())).Message);
    }

    private static string ReadError(string formula) =>
        Assert.ThrowsAny<ExpressionException>(() => Expressions.TypedGame.With("").Eval(formula, -1)).Message;

    [Fact]
    public void A_long_formula_of_a_real_size_is_worked_out()
    {
        Assert.Equal(501, Expressions.TypedGame.With("").Eval("1" + Many("+1", 500), -1).AsNumber());
        Assert.Equal(1, Expressions.TypedGame.With("").Eval(Many("(", 60) + "1" + Many(")", 60), -1).AsNumber());
    }

    [Fact]
    public void Max_inside_max_is_read_once_each() // (twice each would be 2^60 readings)
    {
        Assert.Equal(Many("max(", 60) + "1" + Many(", 2)", 60), Expression.FromPython(Many("max(", 60) + "1" + Many(", 2)", 60), new FormulaCode()));
        Assert.Equal("max(1, 2, 3)", Expression.FromPython("max(1, 2, 3,)", new FormulaCode()));
        Assert.Equal("max()", Expression.FromPython("max()", new FormulaCode()));
    }

    [Theory]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1)\ndeck = standard_52(copies=2000000000, starts_at=A)", "at most 2000 cards")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1)\ndeck = standard_52(jokers=2000000000, starts_at=A)", "at most 2000 cards")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1)\ndeck = Deck([Card(\"Ace\", \"Spades\", copies=2000000000)], starts_at=A)", "at most 2000 cards")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1)\ndeck = Deck([Card(\"Ace\", \"Spades\", copies=1500), Card(\"2\", \"Spades\", copies=1500)], starts_at=A)", "at most 2000 cards")]
    [InlineData("board(rows=2000000000, columns=2000000000)\nA = Cell(row=1, column=1)", "at most 50 rows")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1, tall=2000000000)", "at most 50 rows")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=2000000000, column=1)", "at most 50 rows")]
    [InlineData("board(rows=2, columns=2)\nA = Cell(row=1, column=1, wide=2147483647)", "off the board")]
    public void Sizes_no_game_has_are_told(string code, string problem)
    {
        Assert.Contains(problem, Problems(CodeChanges.Apply(null, "game(\"X\")\n" + code)));
    }

    [Fact]
    public void A_change_to_a_giant_board_is_told()
    {
        Assert.Contains("at most 50 rows", Problems(CodeChanges.Apply(War, "board(rows=100000, columns=100000)")));
    }

    // ---- slips

    [Theory]
    [InlineData("Battle = PlayerAction(\n    \"Play it\",\n)")]
    [InlineData("Battle = PlayerAction(\n    \"Play it\"\n)")]
    [InlineData("Battle = PlayerAction(\n    \"Play it\",  # what it does, (all of it)\n\n    # nothing more\n)")]
    [InlineData("Battle = PlayerAction(\n    \"Play it\", )")]
    [InlineData("Battle = PlayerAction(\n)")]
    public void A_button_sent_again_over_several_lines_keeps_its_id(string code)
    {
        var id = (int)War["manualTriggers"]![0]!["id"]!;
        var result = CodeChanges.Apply(War, code);
        Assert.Equal("", Problems(result));
        Assert.Equal(id, (int)result.File!["manualTriggers"]![0]!["id"]!);
    }

    [Theory]
    [InlineData("{if(cards(1) = 1, \"it's a war\", \"play\")}")]
    [InlineData("Now: {if(cards(1) = 1, \"it's\", \"no\")}, {cards(1)}")]
    [InlineData("{if(cards(1) = 1, \"a war\", \"play\")}")]
    public void A_message_with_an_apostrophe_comes_back(string message)
    {
        var game = War;
        game["manualTriggers"]![0]!["description"] = message;
        var result = CodeChanges.Apply(game, "game.Extra = Number(0)");
        Assert.Equal("", Problems(result));
        Assert.Equal(message, result.File!["manualTriggers"]![0]!["description"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("\\u{2660}")]
    [InlineData("\\xzz")]
    [InlineData("\\u 266")]
    public void A_sign_with_a_wrong_number_is_told_with_its_line(string sign)
    {
        var result = CodeChanges.Apply(null, $"game(\"X\")\nboard(rows=2, columns=2, look=\"{sign}\")");
        Assert.Null(result.File);
        var problem = Assert.Single(result.Problems);
        Assert.Equal(2, problem.Line);
        Assert.Contains("or write the sign itself", problem.Message);
    }

    [Fact]
    public void A_sign_with_a_right_number_is_the_sign()
    {
        Assert.Equal("♠A", CodeChanges.Apply(War, "game(\"\\u2660\\x41\")", over: true).File!["name"]!.GetValue<string>());
    }

    [Fact]
    public void Cards_of_the_games_own_are_not_drawn_as_standard_cards()
    {
        // 1, 2, 3... would be Hearts, Diamonds, Clubs: a blue 1 was drawn as the Ace of Diamonds
        var file = CodeChanges.Apply(null, """
            game("Towers")
            South = Player()
            board(rows=1, columns=2)
            Stock = Cell(row=1, column=1)
            card_columns(
                rank=Column(options=["1", "2", "Queen", Option("Storm", number=20)]),
                suit=Column("Colour", options=["Red", "Blue", "No colour", "Spades"]),
                color=Column(off=True))
            deck = Deck([Card("1", "Blue"), Card("Queen", "Red"), Card("Storm", "No colour")], starts_at=Stock)
            """).File!;
        int[] Ids(string column) => file["cardColumns"]![column]!["options"]!.AsArray().Select(o => (int)o!["id"]!).ToArray();
        Assert.Equal(new[] { 101, 2, 12, 104 }, Ids("rank"));
        Assert.Equal(new[] { 101, 102, 5, 4 }, Ids("suit"));
        Assert.Equal((101, 102), ((int)file["startingDeck"]![0]!["value"]!, (int)file["startingDeck"]![0]!["suit"]!));

        // Written back, no id has to be said; one that is said keeps its number and no other takes it
        var code = CodeWriter.Write(file);
        Assert.DoesNotContain("id=", code[code.IndexOf("card_columns", StringComparison.Ordinal)..code.IndexOf("deck = Deck", StringComparison.Ordinal)]);
        var said = CodeChanges.Apply(null, code.Replace("\"Red\", \"Blue\"", "Option(\"Red\", id=102), \"Blue\"")).File!;
        Assert.Equal(new[] { 102, 103, 5, 4 }, said["cardColumns"]!["suit"]!["options"]!.AsArray().Select(o => (int)o!["id"]!));
    }
}

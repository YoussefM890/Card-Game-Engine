using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Chance;

/// <summary>v0.61: random(1, 6) and .random as formulas: what they give, what they refuse, and that nothing keeps an answer.</summary>
public class RandomWordsTests
{
    private const string Roll = """{"id": 1, "name": "roll", "inputs": [], "formula": "random(1, 1000000)"}""";
    private const string Twice = """{"id": 2, "name": "twice", "inputs": [{"name": "n", "type": "number"}], "formula": "roll() * 0 + random(1, 1000000) + n * 0"}""";

    private static TestGame Game(string functions = "", string variables = "", string column = "")
    {
        var game = new TestGame(ChanceGame.Json(functions: functions, variables: variables, column: column));
        game.Room.Random = new Random(3);
        return game;
    }

    private static ExprValue Drawn(TestGame game, string formula, int? me = null) =>
        Expression.Evaluate(formula, new ExpressionContext(game.Room, GameSnapshot.LiveOf(game.Room), me).Drawing());

    [Fact]
    public void Random_gives_every_whole_number_with_both_ends()
    {
        var game = Game();
        var came = Enumerable.Range(0, 600).Select(_ => Drawn(game, "random(1, 6)").AsNumber()).ToList();
        Assert.Equal(new double[] { 1, 2, 3, 4, 5, 6 }, came.Distinct().Order());
        Assert.All(came.GroupBy(n => n), g => Assert.InRange(g.Count(), 60, 140)); // each about 100 times
        Assert.Equal(new double[] { -2, -1, 0, 1 }, Enumerable.Range(0, 200).Select(_ => Drawn(game, "random(-2, 1)").AsNumber()).Distinct().Order());
        Assert.Equal(4, Drawn(game, "random(4, 4)").AsNumber());
        Assert.Equal(7, Drawn(game, "random(1, 1) + random(2, 2) * 3").AsNumber());
    }

    [Fact]
    public void Even_the_highest_and_the_lowest_chance_stay_inside()
    {
        var game = Game();
        game.Room.Random = new CountedRandom(0, 0.9999999999999999, 0, 0.9999999999999999);
        Assert.Equal(1, Drawn(game, "random(1, 6)").AsNumber());
        Assert.Equal(6, Drawn(game, "random(1, 6)").AsNumber());
        Assert.Equal(-1_000_000_000, Drawn(game, "random(-1000000000, 1000000000)").AsNumber());
        Assert.Equal(1_000_000_000, Drawn(game, "random(-1000000000, 1000000000)").AsNumber());
    }

    [Theory]
    [InlineData("game.players.random", "player")]
    [InlineData("tables.Spots.random", "row")]
    [InlineData("tables.Spots.Cell.random", "cell")]
    [InlineData("cell(0).cards.random", "card")]
    [InlineData("cell(0).cards.random.Rank", "rank")]
    [InlineData("list(Red, Blue).random", "text")]
    [InlineData("game.teams.random", "team")]
    [InlineData("range(1, 6).random", "number")]
    public void One_item_of_any_list(string formula, string what)
    {
        var game = Game();
        var came = Enumerable.Range(0, 200).Select(_ => Drawn(game, formula)).ToList();
        Assert.True(came.Select(v => v.Described() + v.Card?.Id + v.Row?.Index).Distinct().Count() > 1, what);
        var asked = Expression.TypeOf(formula, FormulaSchema.Of(Definition(game)), game.Room.FormulaNames);
        Assert.NotEqual(FormulaKind.List, asked.Kind);
        if (what != "text") Assert.NotEqual(FormulaKind.Unknown, asked.Kind); // (words written out have no type)
    }

    private static global::CreateGame Definition(TestGame game) => game.Room.SavedGame!;

    [Fact]
    public void One_that_passes_is_one_that_passes()
    {
        var game = Game();
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(2, Drawn(game, "tables.Spots.where(Line = 2).random.Line").AsNumber());
            Assert.InRange(Drawn(game, "cell(0).cards.where(c => c.Rank > 5).random.Rank").AsNumber(), 6, 8);
        }
    }

    [Fact]
    public void Several_are_different_ones_and_never_more_than_there_are()
    {
        var game = Game();
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(3, Drawn(game, "range(1, 6).random(3)").Items!.Select(v => v.AsNumber()).Distinct().Count());
            Assert.Equal(Enumerable.Range(1, 6).Select(n => (double)n), Drawn(game, "range(1, 6).random(20)").Items!.Select(v => v.AsNumber()).Order());
        }

        Assert.Empty(Drawn(game, "range(1, 6).random(0)").Items!);
        Assert.Empty(Drawn(game, "cell(5).cards.random(2)").Items!); // nothing there: nothing chosen, as take(2) says
        // every one comes as often as any other
        var first = Enumerable.Range(0, 600).SelectMany(_ => Drawn(game, "range(1, 6).random(2)").Items!.Select(v => v.AsNumber())).GroupBy(n => n);
        Assert.All(first, g => Assert.InRange(g.Count(), 140, 260)); // each about 200 times
    }

    [Theory]
    [InlineData("random(6, 1)", "higher than the second")]
    [InlineData("random(1, 2.5)", "isn't whole")]
    [InlineData("random(1)", "takes two numbers")]
    [InlineData("random(1, 2, 3)", "takes two numbers")]
    [InlineData("random(1, 9999999999)", "up to")]
    [InlineData("cell(5).cards.random", "the list is empty")]
    [InlineData("game.players.where(p => p.Luck > 5).random", "the list is empty")]
    [InlineData("range(1, 6).random(1.5)", "isn't whole")]
    [InlineData("range(1, 6).random(0 - 1)", "below 0")]
    public void What_it_cannot_give_is_said_and_nothing_breaks(string formula, string says)
    {
        var e = Assert.ThrowsAny<ExpressionException>(() => Drawn(Game(), formula));
        Assert.Contains(says, e.Message);
    }

    [Theory]
    [InlineData("random(1, 6)", "random()")]
    [InlineData("game.players.random", ".random")]
    [InlineData("game.players.random(2)", ".random")]
    [InlineData("roll()", "random()")]
    [InlineData("cell(5).cards.random", ".random")] // refused before anything else is said about it
    public void Where_nobody_said_it_may_be_asked_it_is_refused(string formula, string word)
    {
        var e = Assert.ThrowsAny<ExpressionException>(() => Game(Roll).Eval(formula));
        Assert.Contains(word, e.Message);
        Assert.Contains("Set Variable", e.Message);
    }

    // ---- a game's own functions

    [Fact]
    public void A_function_with_chance_answers_something_else_each_time()
    {
        var game = Game(Roll + "," + Twice);
        Assert.NotEqual(Drawn(game, "roll()").AsNumber(), Drawn(game, "roll()").AsNumber());
        // also when it is asked twice with the same inputs in one formula, by itself or through another function
        Assert.All(Enumerable.Range(0, 20), _ => Assert.NotEqual(0, Drawn(game, "roll() - roll()").AsNumber()));
        Assert.All(Enumerable.Range(0, 20), _ => Assert.NotEqual(0, Drawn(game, "twice(1) - twice(1)").AsNumber()));
        Assert.True(Drawn(game, "range(1, 30).map(n => twice(1)).distinct.count").AsNumber() > 25);
        // and while answers are kept over several formulas
        using var look = Expression.Look();
        var came = Enumerable.Range(0, 10).Select(_ => Drawn(game, "twice(7)").AsNumber()).ToList();
        Assert.Equal(10, came.Distinct().Count());
    }

    [Fact]
    public void A_function_without_chance_still_remembers_its_answer()
    {
        var game = Game("""{"id": 1, "name": "fib", "inputs": [{"name": "n", "type": "number"}], "formula": "if(n < 2, n, fib(n - 1) + fib(n - 2))"}""");
        Assert.Equal(832040, Drawn(game, "fib(30)").AsNumber()); // (without its answers kept: millions of steps, and it would be stopped)
    }

    [Fact]
    public void A_name_worked_out_first_is_one_draw_for_the_whole_function()
    {
        var game = Game("""{"id": 1, "name": "same", "inputs": [], "with": [{"name": "die", "formula": "random(1, 1000000)"}], "formula": "die - die"}""");
        Assert.All(Enumerable.Range(0, 20), _ => Assert.Equal(0, Drawn(game, "same()").AsNumber()));
    }

    [Theory]
    [InlineData("random(1, 6)", "random()")]
    [InlineData("1 + game.players.random.Luck", ".random")]
    [InlineData("tables.Spots.random(2).count", ".random")]
    [InlineData("roll() > 3", "roll()")]
    [InlineData("twice(2)", "twice()")]
    [InlineData("game.players.map(p => random(1, 6))", "random()")]
    [InlineData("if(game.Roll = 0, 1, random(1, 6))", "random()")]
    [InlineData("fact(3)", null)]
    [InlineData("game.Roll + 1", null)]
    [InlineData("game.players.take(1)", null)]
    [InlineData("Random", null)]
    public void What_asks_chance_is_known_without_asking_it(string formula, string? word)
    {
        const string fact = """{"id": 3, "name": "fact", "inputs": [{"name": "n", "type": "number"}], "formula": "if(n <= 1, 1, n * fact(n - 1))"}""";
        const string turns = """{"id": 4, "name": "turns", "inputs": [{"name": "n", "type": "number"}], "formula": "if(n <= 1, roll(), turns(n - 1))"}""";
        var game = Game(string.Join(",", Roll, Twice, fact, turns));
        Assert.Equal(word, Expression.ChanceIn(formula, FormulaSchema.Of(Definition(game)), game.Room.FormulaNames));
        Assert.Equal("turns()", Expression.ChanceIn("turns(3)", FormulaSchema.Of(Definition(game)), game.Room.FormulaNames));
    }

    // ---- games from before

    [Fact]
    public void A_game_s_own_function_called_random_goes_on_as_it_did()
    {
        var game = Game("""{"id": 1, "name": "random", "inputs": [{"name": "n", "type": "number"}], "formula": "n * 2"}""");
        Assert.Equal(8, game.Eval("random(4)").AsNumber());
        Assert.Null(Expression.ChanceIn("random(4)", FormulaSchema.Of(Definition(game)), game.Room.FormulaNames));
        Assert.Contains(ChanceGame.Checks(ChanceGame.Json(functions: """{"id": 1, "name": "random", "inputs": [{"name": "n", "type": "number"}], "formula": "n * 2"}""")),
            c => c.StartsWith("Warning") && c.Contains("This game's own"));
    }

    [Fact]
    public void A_value_called_Random_of_what_the_list_holds_is_still_read()
    {
        var game = Game(variables: """{"id": 20, "name": "Random", "type": 0, "scope": 1, "initialValue": "4"}""", column: """{"name": "Random", "type": "number", "formula": "row.Line * 10"}""");
        Assert.Equal(8, game.Eval("game.players.Random.sum").AsNumber());
        Assert.Equal(60, game.Eval("tables.Spots.Random.sum").AsNumber());
        Assert.Null(Expression.ChanceIn("game.players.random.sum", FormulaSchema.Of(Definition(game)), game.Room.FormulaNames));
        // (another list has none: there it is one of them)
        Assert.Equal(".random", Expression.ChanceIn("cell(0).cards.random", FormulaSchema.Of(Definition(game)), game.Room.FormulaNames));
        Assert.NotNull(Drawn(game, "cell(0).cards.random").Card);
        // with a number it is always chance
        Assert.Single(Drawn(game, "game.players.random(1)").Items!);
    }

    [Fact]
    public void A_table_s_own_cells_never_ask_chance()
    {
        var game = Game(column: """{"name": "Lucky", "type": "number", "formula": "random(1, 6)"}""");
        var e = Assert.ThrowsAny<ExpressionException>(() => Drawn(game, "tables.Spots.Lucky.sum"));
        Assert.Contains("Set Variable", e.Message);
    }
}

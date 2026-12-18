using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Tests.Expressions;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// The checker on typed formulas and a game's own functions (v0.47): wrong types after a dot or in a call, unknown
/// inputs, and a function that fails or never stops on sample values, each in plain words naming the function or
/// the formula.
/// </summary>
public class FunctionCheckTests
{
    private static List<GameCheck> Check(string functions = "", string condition = "") => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(TypedGame.Json(functions, condition == "" ? "" : Rule(condition)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    /// <summary>A rule that waits for a formula to hold and then sets Round to 1.</summary>
    private static string Rule(string condition) => $$"""
        {"id": 1, "description": "Watch", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": {{JsonSerializer.Serialize(condition)}}}]}],
         "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []}
        """;

    private static List<GameCheck> About(List<GameCheck> checks, string text) => checks.Where(c => c.Message.Contains(text)).ToList();

    [Fact]
    public void Sound_functions_and_formulas_get_no_finding()
    {
        var checks = Check(TypedGame.RummyFunctions + "," + TypedGame.CountingFunctions,
            "me.Hand.cards.all(c => me.Melds.any(m => fits(c, m.cards))) and isSet(me.Melds.at(0).cards) and fact(3) = 6");
        Assert.Empty(About(checks, "Function"));
        Assert.Empty(About(checks, "formula \""));
    }

    [Theory]
    [InlineData("me.Hand.cards.first.colour = Red", "A card has no \".colour\"")]
    [InlineData("me.Hand.cards.size > 3", "A card has no \".size\"")]
    [InlineData("me.Hand.cards.first + 1 > 3", "needs a number, and it is given a card")]
    [InlineData("isSet(game.Round)", "isSet(cards): \"cards\" takes a list of cards, and it is given a number.")]
    [InlineData("fits(me.Hand.cards.first)", "fits(card, meld) takes 2 values, and it is given 1.")]
    [InlineData("isSat(me.Hand.cards)", "Unknown function isSat()")]
    [InlineData("me.Hand.cards.where(c => game.Nope = c.rank).count > 0", "uses game.Nope, which is not a variable")]
    public void A_formula_with_wrong_types_is_an_error(string condition, string expected)
    {
        var found = Assert.Single(About(Check(TypedGame.RummyFunctions, condition), expected));
        Assert.Equal(CheckSeverityEnum.Error, found.Severity);
        Assert.StartsWith("Rule 1 (Watch)", found.Message);
    }

    [Fact]
    public void A_place_in_a_list_is_not_taken_for_a_variable() =>
        Assert.Empty(About(Check(TypedGame.RummyFunctions, "me.Melds.at(0).cards.count > 0 and game.Order.at(1) = me"), "not a variable"));

    [Fact]
    public void A_named_item_compared_with_a_choice_variable_is_not_an_unknown_choice()
    {
        Assert.Empty(About(Check("", "me.Hand.cards.map(c => c.suit).any(s => game.Lead = s)"), "choices"));
        Assert.NotEmpty(About(Check("", "me.Hand.cards.count > 0 and game.Lead = Clubs"), "\"Clubs\" is not one of Lead's choices"));
    }

    [Theory]
    [InlineData("""{"name": "is set", "inputs": [], "formula": "1"}""", "a function's name is one word")]
    [InlineData("""{"name": "total", "inputs": [], "formula": "1"}""", "every game already has a function named total()")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "1"}, {"name": "F", "inputs": [], "formula": "2"}""", "Two functions are named")]
    [InlineData("""{"name": "f", "inputs": [], "formula": ""}""", "Function f() has no formula")]
    [InlineData("""{"name": "f", "inputs": [{"name": "my card", "type": "card"}], "formula": "1"}""", "the input \"my card\" must be one word")]
    [InlineData("""{"name": "f", "inputs": [{"name": "me", "type": "player"}], "formula": "1"}""", "the input \"me\" already means something")]
    [InlineData("""{"name": "f", "inputs": [{"name": "this", "type": "card"}], "formula": "1"}""", "the input \"this\" already means something")]
    [InlineData("""{"name": "f", "inputs": [{"name": "n", "type": "number"}, {"name": "N", "type": "number"}], "formula": "1"}""", "names more than one of its inputs and parts")]
    [InlineData("""{"name": "f", "inputs": [{"name": "n", "type": "numbr"}], "formula": "n"}""", "Function f(n): input \"n\" has the type \"numbr\", which is not one.")]
    [InlineData("""{"name": "f", "inputs": [{"name": "n", "type": "number"}], "formula": "n +"}""", "Function f(n): formula \"n +\"")]
    [InlineData("""{"name": "f", "inputs": [{"name": "c", "type": "card"}], "formula": "c.colour"}""", "Function f(c): A card has no \".colour\"")]
    [InlineData("""{"name": "f", "inputs": [{"name": "c", "type": "card"}], "formula": "g(c)"}, {"name": "g", "inputs": [{"name": "n", "type": "number"}], "formula": "n"}""", "Function f(c): g(n): \"n\" takes a number, and it is given a card.")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "game.Nope + 1"}""", "Function f(): formula \"game.Nope + 1\" uses game.Nope, which is not a variable")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "here"}""", "\"here\" has no meaning inside a function")]
    [InlineData("""{"name": "f", "inputs": [], "with": [{"name": "x", "formula": "y + 1"}, {"name": "y", "formula": "2"}], "formula": "x"}""", "can't answer")]
    public void A_function_that_cannot_work_is_told(string functions, string expected) =>
        Assert.NotEmpty(About(Check(functions), expected));

    private const string Last = """
        {"name": "last", "inputs": [{"name": "cards", "type": "list of card"}], "formula": "if(cards.count <= 1, cards.first, last(cards.skip(1)))"},
        {"name": "ping", "inputs": [{"name": "n", "type": "number"}], "formula": "pong(n + 1)"},
        {"name": "pong", "inputs": [{"name": "n", "type": "number"}], "formula": "ping(n + 1)"}
        """;

    [Theory]
    [InlineData("high", "a number")]
    [InlineData("isSet", "yes/no")]
    [InlineData("fits", "yes/no")]
    [InlineData("fact", "a number")]
    [InlineData("fib", "a number")]
    [InlineData("points", "a number")]
    [InlineData("scoreOf", "a number")]
    [InlineData("hearts", "a list of cards")]
    // calls itself in the branch that comes second: the first one tells
    [InlineData("last", "a card")]
    // two functions that only call each other never answer: nothing to tell, fits anywhere
    [InlineData("ping", "a value")]
    public void A_functions_answer_is_worked_out_from_its_formula(string name, string expected)
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(
            TypedGame.Json(TypedGame.RummyFunctions + "," + TypedGame.CountingFunctions + "," + Last),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var schema = FormulaSchema.Of(game);
        Assert.Equal(expected, schema.AnswerOf(schema.Function(name)!).Words);
    }

    [Fact]
    public void Each_part_worked_out_first_says_what_it_gives_and_what_is_wrong_in_it()
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(TypedGame.Json(TypedGame.RummyFunctions + """
            , {"name": "odd", "inputs": [{"name": "cards", "type": "list of card"}], "with": [
                {"name": "low", "formula": "cards.where(c => c.rank < 5)"},
                {"name": "top", "formula": "low.first"},
                {"name": "bad", "formula": "top.colour"},
                {"name": "broken", "formula": "1 +"}],
               "formula": "top.rank"}
            """), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var schema = FormulaSchema.Of(game);
        var (parts, answer) = Expression.FunctionPieces(schema.Function("odd")!, schema);
        Assert.Equal(new[] { "a list of cards", "a card", "a value", "a value" }, parts.Select(p => p.Type.Words));
        Assert.Null(parts[0].Problem);
        Assert.Contains("A card has no \".colour\"", parts[2].Problem);
        Assert.Contains("ends too early", parts[3].Problem);
        Assert.Equal("a choice of Rank", answer.Type.Words);
        Assert.Null(answer.Problem);

        var (setParts, setAnswer) = Expression.FunctionPieces(schema.Function("isRun")!, schema);
        Assert.Equal(new[] { "a list of cards", "yes/no", "yes/no" }, setParts.Select(p => p.Type.Words));
        Assert.Equal("yes/no", setAnswer.Type.Words);
    }

    [Theory]
    [InlineData("last(me.Hand.cards) + 1 > 3", "needs a number, and it is given a card")]
    [InlineData("isSet(hearts(me.Hand.cards).first)", "isSet(cards): \"cards\" takes a list of cards, and it is given a card.")]
    public void A_functions_worked_out_answer_is_checked_where_it_is_used(string condition, string expected) =>
        Assert.Single(About(Check(TypedGame.RummyFunctions + "," + TypedGame.CountingFunctions + "," + Last, condition), expected));

    [Fact]
    public void A_function_that_never_stops_is_found_before_playing()
    {
        var checks = Check("""{"name": "forever", "inputs": [{"name": "n", "type": "number"}], "formula": "forever(n + 1)"}""");
        var found = Assert.Single(About(checks, "Function forever(n) does not stop for the sample values tried (n = 0)"));
        Assert.Equal(CheckSeverityEnum.Warning, found.Severity);
        Assert.Contains("called itself more than", found.Message);
    }

    [Fact]
    public void A_function_that_fails_on_sample_values_is_a_warning_with_the_values()
    {
        var checks = Check("""{"name": "share", "inputs": [{"name": "n", "type": "number"}], "formula": "100 / n"}""");
        var found = Assert.Single(About(checks, "Function share(n) can't answer for the sample values tried (n = 0)"));
        Assert.Equal(CheckSeverityEnum.Warning, found.Severity);
        Assert.Contains("Division by zero", found.Message);
    }

    [Fact]
    public void An_input_named_like_a_choice_is_a_warning() =>
        Assert.Equal(CheckSeverityEnum.Warning, Assert.Single(About(
            Check("""{"name": "f", "inputs": [{"name": "hearts", "type": "number"}], "formula": "hearts"}"""),
            "the input \"hearts\" is also a choice")).Severity);
}

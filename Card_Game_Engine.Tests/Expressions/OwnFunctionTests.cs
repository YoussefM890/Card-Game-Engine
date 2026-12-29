using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// A game's own functions (v0.47): typed inputs, a typed answer, asked in any formula, changing nothing. They may
/// call each other and themselves up to a limit. The Rummy questions (is this a set, a run, does this card fit
/// that meld; jokers, Ace low and high) are each written once.
/// </summary>
public class OwnFunctionTests
{
    private const string All = TypedGame.RummyFunctions + "," + TypedGame.CountingFunctions;

    private static TestGame Hand(params string[] cards) => TypedGame.With(All, (0, cards));

    // ---- Rummy: sets

    [Theory]
    [InlineData(true, "7 of Hearts", "7 of Diamonds", "7 of Clubs")]
    [InlineData(true, "7 of Hearts", "7 of Diamonds", "7 of Clubs", "7 of Spades")]
    [InlineData(true, "7 of Hearts", "7 of Diamonds", "Joker")]            // the joker is the third 7
    [InlineData(false, "7 of Hearts", "7 of Diamonds")]                    // too few
    [InlineData(false, "7 of Hearts", "7 of Diamonds", "9 of Clubs")]      // another rank
    [InlineData(false, "7 of Hearts", "7 of Diamonds", "7 of Clubs", "7 of Spades", "Joker")] // five
    [InlineData(false, "5 of Hearts", "6 of Hearts", "7 of Hearts")]       // a run is not a set
    public void A_set_is_three_or_four_of_a_rank(bool expected, params string[] cards) =>
        Assert.Equal(expected, Hand(cards).Eval("isSet(cell(0).cards)").AsBool());

    // ---- Rummy: runs

    [Theory]
    [InlineData(true, "5 of Hearts", "6 of Hearts", "7 of Hearts")]
    [InlineData(true, "7 of Hearts", "5 of Hearts", "6 of Hearts")]            // in any order
    [InlineData(true, "5 of Hearts", "6 of Hearts", "7 of Hearts", "8 of Hearts", "9 of Hearts")]
    [InlineData(true, "5 of Hearts", "Joker", "7 of Hearts")]                  // the joker is the 6
    [InlineData(true, "8 of Hearts", "9 of Hearts", "Joker")]                  // the joker is the 7 or the 10
    [InlineData(true, "Ace of Spades", "2 of Spades", "3 of Spades")]          // Ace low
    [InlineData(true, "Queen of Spades", "King of Spades", "Ace of Spades")]   // Ace high
    [InlineData(true, "Queen of Spades", "Joker", "Ace of Spades")]            // the joker is the King
    [InlineData(false, "King of Spades", "Ace of Spades", "2 of Spades")]      // not round the corner
    [InlineData(false, "5 of Hearts", "6 of Hearts", "8 of Hearts")]           // a gap and no joker
    [InlineData(false, "5 of Hearts", "6 of Hearts", "7 of Spades")]           // two suits
    [InlineData(false, "5 of Hearts", "6 of Hearts")]                          // too few
    [InlineData(false, "5 of Hearts", "9 of Hearts", "Joker")]                 // one joker can't fill three gaps
    public void A_run_is_a_suit_in_a_row_with_the_ace_low_or_high(bool expected, params string[] cards) =>
        Assert.Equal(expected, Hand(cards).Eval("isRun(cell(0).cards)").AsBool());

    // ---- Rummy: does a card fit a meld, and "every card of my hand fits a meld on the table"

    [Fact]
    public void A_card_fits_a_meld_or_does_not()
    {
        // South's hand: 8 and 9 of Hearts, 7 of Spades, 9 of Clubs. Melds on the table: a run 5-6-7 of Hearts
        // (cell 2), a set of 7s (cell 3). West's meld spot (cell 4) is empty.
        var game = TypedGame.With(All,
            (0, new[] { "8 of Hearts", "9 of Hearts", "7 of Spades", "9 of Clubs" }),
            (2, new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }),
            (3, new[] { "7 of Diamonds", "7 of Clubs", "Joker" }));

        bool Fits(string card, int meld) =>
            game.Eval($"fits(cell(0).cards.where(c => c.name = \"{card}\").first, cell({meld}).cards)").AsBool();

        Assert.True(Fits("8 of Hearts", 2));
        Assert.False(Fits("9 of Hearts", 2));   // not before the 8 is there
        Assert.True(Fits("7 of Spades", 3));
        Assert.False(Fits("7 of Spades", 2));
        Assert.False(Fits("9 of Clubs", 3));
        Assert.False(Fits("8 of Hearts", 4));   // nothing to add to

        // The question Rummy 51 unrolled into 165,700 characters: which cards of my hand fit one of my melds
        // (a list going through a list, the outer card still in reach)
        Assert.Equal(2, game.Eval("me.Hand.cards.count(c => me.Melds.any(m => fits(c, m.cards)))", -1).AsNumber());
        Assert.False(game.Eval("me.Hand.cards.all(c => me.Melds.any(m => fits(c, m.cards)))", -1).AsBool());
        Assert.Equal("7 of Spades, 8 of Hearts",
            string.Join(", ", game.Eval("me.Hand.cards.where(c => me.Melds.any(m => fits(c, m.cards))).sort(c => c.rank)", -1).Items!.Select(c => c.ToString())));
        // West has no meld on the table: no card fits
        Assert.Equal(0, game.Eval("South.Hand.cards.count(c => West.Melds.any(m => fits(c, m.cards)))").AsNumber());
    }

    // ---- inputs and answers

    [Theory]
    [InlineData("fact(5)", 120)]
    [InlineData("fact(1 + 2) + 1", 7)]
    [InlineData("FACT(3)", 6)]                              // names don't mind capitals
    [InlineData("points(cell(0).cards)", 7)]               // 7 counts 5, the others 1 (it calls itself card by card)
    [InlineData("points(cell(5).cards)", 0)]
    [InlineData("scoreOf(me)", 13)]                        // a player, and the game's own Round
    [InlineData("scoreOf(West)", 13)]                      // a name where a player goes
    [InlineData("scoreOf(game.Turn)", 13)]
    [InlineData("hearts(cell(0).cards).count", 3)]         // the answer is a list: ask it more
    [InlineData("hearts(tables.Seats.Hand.cards).first.rank", 7)]
    [InlineData("high(cell(0).cards.first)", 7)]
    [InlineData("me.Hand.cards.sum(c => high(c))", 18)]
    public void Functions_take_and_give_any_type(string formula, int expected) =>
        Assert.Equal(expected, Hand("5 of Hearts", "6 of Hearts", "7 of Hearts").Eval(formula, -1).AsNumber());

    [Fact]
    public void A_function_that_calls_itself_a_lot_answers_each_question_once()
    {
        // fib(60) asks fib about 2.5 thousand billion times unless answers are kept; kept, it is 60 questions
        Assert.Equal(1548008755920, Hand().Eval("fib(60)").AsNumber());
    }

    [Fact]
    public void Answers_are_not_kept_once_the_game_has_changed()
    {
        var game = Hand("5 of Hearts");
        Assert.Equal(1, game.Eval("points(cell(0).cards)").AsNumber());
        Assert.Equal(13, game.Eval("scoreOf(me)", -1).AsNumber());
        game.Place("7 of Hearts", 0);
        game.Set("Round", "8");
        Assert.Equal(6, game.Eval("points(cell(0).cards)").AsNumber());
        Assert.Equal(18, game.Eval("scoreOf(me)", -1).AsNumber());
        // One look at the game shares the answers between formulas
        using (Expression.Look())
        {
            Assert.Equal(18, game.Eval("scoreOf(me)", -1).AsNumber());
            Assert.Equal(19, game.Eval("scoreOf(me) + 1", -1).AsNumber());
        }
    }

    // ---- a function as the key of a sort (like Python's sorted(cards, key=lambda c: high(c)))

    [Fact]
    public void A_function_orders_a_list_in_a_formula_and_the_cards_of_a_cell()
    {
        var game = Hand("Ace of Spades", "Queen of Spades", "2 of Spades");
        // In a formula: by the function, the Ace comes last; by plain rank it comes first
        Assert.Equal("Ace of Spades", game.Eval("cell(0).cards.sort(c => high(c)).last", -1).ToString());
        Assert.Equal("Ace of Spades", game.Eval("cell(0).cards.sort(c => c.rank).first", -1).ToString());

        // Sort Cards with Sort By high(this): from the bottom 2, Queen, Ace (the Ace on top)
        var sort = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.SortCards };
        sort.Parameters.Add(new Card_Game_Engine.Models.Global.Classes.Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.AtPositions, Value = "0" });
        sort.Parameters.Add(new Card_Game_Engine.Models.Global.Classes.Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.By, Value = "high(this)" });
        game.Room.Started = true;
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { sort }, null);
        Assert.Equal(new[] { "Ace of Spades", "Queen of Spades", "2 of Spades" }, game.Room.Grid[0].Cards.Select(c => c.Name));
    }

    // ---- limits and plain words

    private static string Fails(string functions, string formula) =>
        Assert.ThrowsAny<ExpressionException>(() => TypedGame.With(functions).Eval(formula, -1)).Message;

    [Fact]
    public void A_function_that_never_stops_is_stopped()
    {
        var message = Fails("""{"name": "forever", "inputs": [{"name": "n", "type": "number"}], "formula": "forever(n + 1)"}""",
            "forever(1)");
        Assert.StartsWith($"forever() called itself more than {Expression.DeepestCalls} times", message);
    }

    [Fact]
    public void Two_functions_that_call_each_other_for_ever_are_stopped_too()
    {
        var message = Fails("""
            {"name": "ping", "inputs": [{"name": "n", "type": "number"}], "formula": "pong(n + 1)"},
            {"name": "pong", "inputs": [{"name": "n", "type": "number"}], "formula": "ping(n + 1)"}
            """, "ping(1)");
        Assert.Contains("called itself more than", message);
    }

    [Theory]
    [InlineData("fact()", "fact(n) takes 1 value, and 0 were given.")]
    [InlineData("fact(1, 2)", "fact(n) takes 1 value, and 2 were given.")]
    [InlineData("isSet(5)", "isSet(cards): \"cards\" takes a list of cards, and it was given 5.")]
    [InlineData("high(game.Round)", "high(card): \"card\" takes a card, and it was given 3.")]
    [InlineData("scoreOf(Nobody)", "scoreOf(who): \"who\" takes a player, and it was given \"Nobody\".")]
    [InlineData("fact(cell(0).cards)", "fact(n): \"n\" takes a number, and it was given a list of cards.")]
    [InlineData("isSat(cell(0).cards)", "Unknown function isSat()")]
    public void A_wrong_call_says_what_the_function_takes(string formula, string expected) =>
        Assert.Contains(expected, Fails(All, formula));

    [Theory]
    // A function reads its inputs and the game, not the place that asks
    [InlineData("""{"name": "f", "inputs": [], "formula": "owner.Score"}""", "f()", "\"owner\" has no meaning inside a function")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "here"}""", "f()", "\"here\" has no meaning inside a function")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "this.Rank"}""", "f()", "\"this\" has no meaning inside a function")]
    // A problem inside names the function
    [InlineData("""{"name": "f", "inputs": [{"name": "n", "type": "number"}], "formula": "10 / n"}""", "f(0)", "f(): Division by zero.")]
    // Its answer must be what it says
    [InlineData("""{"name": "f", "inputs": [{"name": "n", "type": "numbr"}], "formula": "n"}""", "f(1)", "has the type \"numbr\", which is not one")]
    [InlineData("""{"name": "f", "inputs": [], "formula": "1 +"}""", "f()", "Function f(): formula \"1 +\"")]
    public void What_goes_wrong_inside_a_function_names_it(string function, string formula, string expected) =>
        Assert.Contains(expected, Fails(function, formula));

    [Fact]
    public void A_function_name_is_worked_out_only_when_read()
    {
        // "tenth" would divide by zero, and is never read when n is 0
        var game = TypedGame.With("""
            {"name": "safe", "inputs": [{"name": "n", "type": "number"}], "with": [{"name": "tenth", "formula": "10 / n"}, {"name": "twice", "formula": "tenth * 2"}],
             "formula": "if(n = 0, 0, twice)"}
            """);
        Assert.Equal(0, game.Eval("safe(0)").AsNumber());
        Assert.Equal(4, game.Eval("safe(5)").AsNumber());
    }

    [Fact]
    public void An_input_hides_nothing_outside_its_function()
    {
        // "card" is an input of high(); outside it, the word is just a word
        var game = Hand("7 of Hearts");
        Assert.Equal("card", game.Eval("card").ToString());
        Assert.Equal(7, game.Eval("cell(0).cards.sum(card => high(card))").AsNumber());
    }

    /// <summary>
    /// v0.61: answers are kept by the inputs they were asked with, small ones as one number: no two different askings may share one,
    /// also at the edges of what is small.
    /// </summary>
    [Fact]
    public void Every_asking_gets_its_own_answer()
    {
        const string asked = """
            {"id": 1, "name": "pair", "inputs": [{"name": "a", "type": "number"}, {"name": "b", "type": "number"}], "formula": "a * 10000 + b"},
            {"id": 2, "name": "less", "inputs": [{"name": "a", "type": "number"}, {"name": "b", "type": "number"}], "formula": "a * 10000 - b"},
            {"id": 3, "name": "mine", "inputs": [{"name": "who", "type": "player"}, {"name": "yes", "type": "yesNo"}, {"name": "at", "type": "cell"}],
             "formula": "if(who = South, 100, 200) + if(yes, 10, 20) + at.cards.count"}
            """;
        var game = TypedGame.With(asked, (2, new[] { "5 of Hearts" }), (3, new[] { "7 of Clubs", "7 of Hearts" }));
        using var look = Expression.Look(); // (one look: everything asked is kept)
        var numbers = new[] { -2, -1, 0, 1, 2, 31, 255, 256, 999, 1000, 1001, 1024, 2048, 4096 };
        for (var twice = 0; twice < 2; twice++)
        {
            foreach (var a in numbers)
            foreach (var b in numbers)
            {
                Assert.Equal(a * 10000 + b, game.Eval($"pair({a}, {b})").AsNumber());
                Assert.Equal(a * 10000 - b, game.Eval($"less({a}, {b})").AsNumber());
            }

            Assert.Equal(111, game.Eval("mine(South, yes, 2)").AsNumber());
            Assert.Equal(112, game.Eval("mine(South, yes, cell(3))").AsNumber());
            Assert.Equal(121, game.Eval("mine(me, no, 2)", -1).AsNumber());
            Assert.Equal(212, game.Eval("mine(West, yes, 3)").AsNumber());
            Assert.Equal(222, game.Eval("mine(game.Turn, no, cell(3))").AsNumber());
        }
    }
}

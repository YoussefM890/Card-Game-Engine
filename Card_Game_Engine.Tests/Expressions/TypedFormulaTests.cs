using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// Typed formulas (v0.47): what comes after a dot of a card, a cell, a player and a list; one list with the same
/// methods whatever it holds; a named item for going through a list; and everything written before still reads.
/// </summary>
public class TypedFormulaTests
{
    // South's hand (cell 0): 5, 6, 7 of Hearts (the 7 on top). West's (cell 1): 7 of Spades, 9 of Clubs, Joker on top.
    private static TestGame NewGame() => TypedGame.With("",
        (0, new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }),
        (1, new[] { "7 of Spades", "9 of Clubs", "Joker" }));

    private static double Number(string formula, int? me = -1) => NewGame().Eval(formula, me).AsNumber();
    private static bool YesNo(string formula, int? me = -1) => NewGame().Eval(formula, me).AsBool();
    private static string Text(string formula, int? me = -1) => NewGame().Eval(formula, me).ToString();

    private static string Fails(string formula) =>
        Assert.ThrowsAny<ExpressionException>(() => NewGame().Eval(formula, -1)).Message;

    // ---- a cell's cards, a card's values

    [Theory]
    [InlineData("cell(0).cards.count", 3)]
    [InlineData("cell(0).cards.first.rank", 7)]
    [InlineData("cell(0).cards.at(0).rank", 7)]
    [InlineData("cell(0).cards.at(1).rank", 6)]
    [InlineData("cell(0).cards.at(-1).rank", 5)]
    [InlineData("cell(0).cards.at(-1).rank", 5)]
    [InlineData("cell(0).cards.last.rank", 5)]
    [InlineData("cell(0).cards.first.Points", 5)]
    [InlineData("cell(0).cards.first.Trick_Points", 2)]
    [InlineData("cell(0).cards.first.cell", 0)]
    [InlineData("cell(5).cards.count", 0)]
    public void A_cell_has_cards_and_a_card_has_its_values(string formula, int expected) =>
        Assert.Equal(expected, Number(formula));

    [Fact]
    public void A_card_reads_its_suit_and_name()
    {
        Assert.True(YesNo("cell(0).cards.first.suit = Hearts"));
        Assert.False(YesNo("cell(0).cards.first.suit = Spades"));
        Assert.Equal("7 of Hearts", Text("cell(0).cards.first.name"));
        Assert.Equal("Hearts", Text("cell(0).cards.first.suit"));
    }

    [Fact]
    public void An_item_that_is_not_there_is_nothing_and_not_an_error()
    {
        Assert.False(YesNo("cell(5).cards.first.suit = Hearts"));
        Assert.Equal(0, Number("cell(5).cards.first.Points"));
        Assert.Equal(0, Number("cell(0).cards.at(9).Points"));
        Assert.Equal(0, Number("cell(5).cards.first.cell.cards.count"));
    }

    // ---- tables, players, variables

    [Theory]
    [InlineData("me.Hand.cards.count", 3)]
    [InlineData("me.Hand.cards.count", 3)]
    [InlineData("game.Turn.Hand.cards.first.rank", 14)]
    [InlineData("tables.Seats.Hand.count", 2)]              // every row's Hand: a list of cells
    [InlineData("tables.Seats.Hand.cards.count", 6)]        // the cards of all of them
    [InlineData("me.Melds.count", 2)]          // a list column is a list
    [InlineData("me.Melds.count", 2)]
    [InlineData("me.Melds.at(1)", 3)]
    [InlineData("game.Spot.cards.count", 3)]        // a Cell variable
    [InlineData("me.Score", 10)]
    [InlineData("game.Turn.Score + 1", 11)]
    [InlineData("game.Order.count", 2)]             // a Player list variable
    [InlineData("game.Order.at(0).Score", 10)]
    [InlineData("game.Order.sum(p => p.Score)", 20)]
    [InlineData("game.Order.where(p => p <> me).count", 1)]
    [InlineData("game.Taken.count", 0)]             // a Cards variable is a list of cards
    [InlineData("cards(game.Taken)", 0)]            // and still stands where a cell goes
    public void Tables_players_and_variables_are_typed(string formula, int expected) =>
        Assert.Equal(expected, Number(formula));

    [Fact]
    public void Players_compare_and_have_a_name()
    {
        Assert.True(YesNo("game.Order.has(me)"));
        Assert.True(YesNo("game.Order.first = game.Turn"));
        Assert.True(YesNo("game.Order.last = me"));
        Assert.True(YesNo("me = South"));
        Assert.Equal("West", Text("game.Turn.name"));
    }

    // ---- one list, the same methods for every type

    [Theory]
    [InlineData("cell(0).cards.where(c => c.rank > 5).count", 2)]
    [InlineData("cell(0).cards.count(c => c.rank > 5)", 2)]
    [InlineData("cell(0).cards.sum(c => c.rank)", 18)]
    [InlineData("cell(0).cards.max(c => c.rank)", 7)]
    [InlineData("cell(0).cards.min(c => c.rank)", 5)]
    [InlineData("cell(0).cards.map(c => c.rank).sum", 18)]
    [InlineData("cell(0).cards.map(c => c.rank).max", 7)]
    [InlineData("cell(0).cards.sort(c => c.rank).first.rank", 5)]
    [InlineData("cell(0).cards.sort(c => c.rank).reverse.first.rank", 7)]
    [InlineData("cell(1).cards.sort(c => 0 - c.rank).first.rank", 14)]
    [InlineData("cell(0).cards.take(2).last.rank", 6)]
    [InlineData("cell(0).cards.skip(2).first.rank", 5)]
    [InlineData("cell(0).cards.skip(5).count", 0)]
    [InlineData("cell(0).cards.plus(cell(1).cards).count", 6)]
    [InlineData("cell(0).cards.plus(cell(1).cards.first).count", 4)]
    [InlineData("cell(0).cards.without(cell(0).cards.first).count", 2)]
    [InlineData("cell(0).cards.without(cell(0).cards.take(2)).first.rank", 5)]
    [InlineData("tables.Seats.Hand.cards.distinct(c => c.rank).count", 5)]   // two 7s count once
    [InlineData("tables.Seats.Hand.cards.distinct(c => c.suit).count", 4)]
    [InlineData("tables.Seats.Hand.map(h => h.cards).flat.count", 6)]
    [InlineData("tables.Seats.Hand.map(h => h.cards).count", 2)]             // a list of lists
    [InlineData("range(1, 5).sum", 15)]
    [InlineData("range(1, 5).where(n => odd(n)).count", 3)]
    [InlineData("range(3, 1).count", 0)]
    [InlineData("list(4, 9, 2).sort.first", 2)]
    [InlineData("list(4, 9, 2).max", 9)]
    [InlineData("list(4, 9, 2).at(1)", 9)]
    [InlineData("list(4, 4, 2).distinct.count", 2)]
    [InlineData("max(list(4, 9, 2))", 9)]                         // the old functions go through a list
    [InlineData("count(range(1, 6))", 6)]
    public void Every_list_has_the_same_methods(string formula, int expected) =>
        Assert.Equal(expected, Number(formula));

    [Theory]
    [InlineData("cell(0).cards.any(c => c.rank = 6)", true)]
    [InlineData("cell(0).cards.any(c => c.rank = 9)", false)]
    [InlineData("cell(0).cards.all(c => c.suit = Hearts)", true)]
    [InlineData("cell(1).cards.all(c => c.suit = Hearts)", false)]
    [InlineData("cell(5).cards.all(c => c.rank = 2)", true)]      // nothing breaks the rule
    [InlineData("cell(0).cards.has(cell(0).cards.last)", true)]
    [InlineData("cell(0).cards.has(cell(1).cards.last)", false)]
    [InlineData("list(4, 9, 2).has(9)", true)]
    [InlineData("cell(0).cards.map(c => c.rank).has(6)", true)]
    [InlineData("cell(1).cards.map(c => c.rank).has(Joker)", true)]
    [InlineData("cell(0).cards.first = cell(0).cards.at(0)", true)]
    [InlineData("cell(0).cards.first <> cell(1).cards.first", true)]
    public void Lists_answer_yes_or_no(string formula, bool expected) =>
        Assert.Equal(expected, YesNo(formula));

    // ---- for each, without losing the outer item

    [Theory]
    // How many of my cards have a card of the same rank in West's hand: the 7
    [InlineData("cell(0).cards.count(mine => cell(1).cards.any(theirs => theirs.rank = mine.rank))", 1)]
    // Three levels deep, each item still in reach
    [InlineData("range(1, 2).sum(a => range(1, 2).sum(b => range(1, 2).sum(c => a * 100 + b * 10 + c)))", 1332)]
    // The functions written before v0.46 work inside, and see the named item
    [InlineData("cell(0).cards.count(c => total(d => d.Rank = c.rank, 1) > 0)", 1)]
    [InlineData("cell(0).cards.count(c => c.Rank > 5)", 2)]
    [InlineData("game.Order.sum(p => p.Score)", 20)]
    public void Going_through_a_list_inside_another_keeps_the_outer_item(string formula, int expected) =>
        Assert.Equal(expected, Number(formula));

    // ---- if, and the language as it was

    [Theory]
    [InlineData("if(1 > 2, 5, 6)", 6)]
    [InlineData("if(game.Round = 3, cell(0).cards.count, 0)", 3)]
    [InlineData("if(true, 1, 1 / 0)", 1)]                         // the other side is never worked out
    [InlineData("game.Round + 1", 4)]
    [InlineData("7 / 2", 3)]
    [InlineData("cards(0) + cards(1)", 6)]
    [InlineData("total(c => c.Points, 0)", 7)]
    [InlineData("cell(0).top.Rank", 7)]
    [InlineData("me.Score + West.Score", 20)]
    [InlineData("max(game.players.Score)", 10)]
    public void If_and_everything_written_before(string formula, double expected) =>
        Assert.Equal(expected, Number(formula));

    /// <summary>v0.54: an empty pile's top card has no rank; asked against a number it broke the condition ("" is not a number).</summary>
    [Theory]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.rank >= 9", false)]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.rank = 2", false)]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.rank + 1 = 1", true)]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.rank = Ace", false)]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.suit = Hearts", false)]
    [InlineData("cell(0).cards.where(c => c.rank > 99).first.suit <> Hearts", true)]
    // beside a card's own rank or suit: every one is above it (the list's first choice too) and none is the same
    [InlineData("cell(0).cards.all(c => c.suit > cell(0).cards.where(d => d.rank > 99).first.suit)", true)]
    [InlineData("cell(0).cards.all(c => c.rank > cell(0).cards.where(d => d.rank > 99).first.rank)", true)]
    [InlineData("cell(0).cards.any(c => c.rank = cell(0).cards.where(d => d.rank > 99).first.rank)", false)]
    [InlineData("cell(0).cards.any(c => c.suit = cell(0).cards.where(d => d.rank > 99).first.suit)", false)]
    [InlineData("cell(0).cards.where(d => d.rank > 99).first.rank < cell(0).cards.first.rank", true)]
    [InlineData("cell(0).cards.where(d => d.rank > 99).first.rank = cell(0).cards.where(d => d.rank > 98).first.rank", true)]
    public void A_card_that_is_not_there_has_no_rank_and_counts_nothing(string formula, bool expected) =>
        Assert.Equal(expected, YesNo(formula));

    [Fact]
    public void A_number_with_a_point_is_still_a_number() => Assert.Equal(4.5, Number("3.5 + 1"));

    // ---- plain words when it can't work

    [Theory]
    [InlineData("cell(0).cards.first.foo", "A card has no \".foo\"")]
    [InlineData("me.foo", "A player has no \".foo\"")]
    [InlineData("cell(0).foo", "A cell has no \".foo\"")]
    [InlineData("game.Round.count", "can't be asked of 3")]
    [InlineData("game.Round.cards", "cell(17).cards")]
    [InlineData("cell(0).cards.first + 1", "A card is not a number")]
    [InlineData("cell(0).cards + 1", "A list is not a number")]
    [InlineData("cell(0).cards.where(5)", "names each item")]
    [InlineData("max(c => c)", "names each item of a list")]
    [InlineData("cell(0).cards.sort.count", "needs to know by what")]
    [InlineData("cell(0).cards.sum", "say what of each item")]
    [InlineData("cell(0).cards.first.rank(2)", "takes nothing between brackets")]
    [InlineData("cell(0).", "A dot is followed by a name")]
    [InlineData("nothing(1)", "Unknown function nothing()")]
    public void What_cannot_work_says_why(string formula, string expected) =>
        Assert.Contains(expected, Fails(formula));

    [Fact]
    public void A_formula_that_goes_through_too_much_stops()
    {
        var message = Fails("range(1, 1000).sum(a => range(1, 1000).sum(b => a + b))");
        Assert.Contains("too much work", message);
    }

    // ---- telling the types without playing

    private static List<string> Problems(string formula)
    {
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(TypedGame.Json(TypedGame.RummyFunctions),
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        return Expression.TypeProblems(formula, FormulaSchema.Of(game));
    }

    [Theory]
    [InlineData("me.Hand.cards.where(c => c.rank > 5).count > 0")]
    [InlineData("me.Hand.cards.first.suit = Hearts")]
    [InlineData("game.Order.all(p => p.Score >= 0)")]
    [InlineData("isSet(me.Hand.cards) or me.Melds.any(m => fits(me.Hand.cards.first, m.cards))")]
    [InlineData("game.Taken.count + cards(game.Taken) + game.Round")]
    [InlineData("high(game.Taken.at(0)) > 10")]
    [InlineData("cell(0).top.Rank + 1 > me.Score")]
    public void Sound_formulas_have_no_type_problems(string formula) => Assert.Empty(Problems(formula));

    [Theory]
    [InlineData("me.Hand.cards.first.colour", "A card has no \".colour\". A card has: Rank, Suit, Color, Name, Points, Trick_Points, cell.")]
    [InlineData("me.Hand.cards.size", "A card has no \".size\"")]
    [InlineData("me.Points", "A player has no \".Points\". A player has: name, team, next, previous, Score, Hand, Melds.")]
    [InlineData("game.Round.count", "\".count\" is asked of a number")]
    // v0.53: cards(...) is how many already: the fix is named with the formula's own argument
    [InlineData("cards(cell(11)).count = 1", "cards(cell(11)) already is how many cards: write cards(cell(11)) = 1 or cell(11).count = 1.")]
    [InlineData("cards(cell(11)).top", "For the cards write cell(11).cards.")]
    [InlineData("me.Hand.cards.first + 1", "\"+\" needs a number, and it is given a card")]
    [InlineData("me.Hand.cards.first > 5", "compares a card with a number")]
    [InlineData("me.Hand.cards.where(c => c.rank).count(c => c)", "needs yes/no for each item, and it gives a card")]
    [InlineData("isSet(game.Round)", "isSet(cards): \"cards\" takes a list of cards, and it is given a number.")]
    [InlineData("isSet(me.Hand.cards.first)", "takes a list of cards, and it is given a card")]
    [InlineData("fits(me.Hand.cards)", "fits(card, meld) takes 2 values, and it is given 1.")]
    [InlineData("high(me)", "\"card\" takes a card, and it is given a player")]
    [InlineData("game.Order.sum(p => p)", "needs a number for each item")]
    [InlineData("me.Melds.map(m => m.cards).flat.first.rank.cards", "\".cards\" is asked of a choice of Rank")]
    public void Wrong_types_are_told_without_playing(string formula, string expected) =>
        Assert.Contains(Problems(formula), p => p.Contains(expected));
}

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// Choices (suits, ranks, phases) inside formulas: a choice's text is its option name and its number is its
/// position in its list. Cases from the Crown &amp; Sabotage hand build, where both rules once broke.
/// </summary>
public class ChoiceValueTests
{
    private const string Suits = """["None", "Spades", "Hearts", "Diamonds", "Clubs"]""";

    // A 3x1 board; the deck starts on cell 0. Lead Suit and Trump list the suits in a different order than the
    // card's built-in Suit (Hearts, Diamonds, Clubs, Spades), so ids differ and only names line up.
    private static TestGame NewGame() => new($$"""
        {
          "width": 3, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Strength", "type": 0, "scope": 3, "initialValue": "[Rank]",
             "exceptions": [{"when": "[Rank] = Ace", "value": "14"}]},
            {"id": 2, "name": "Lead Suit", "type": 2, "scope": 0, "initialValue": "None",
             "options": {{Options(Suits)}}},
            {"id": 3, "name": "Trump", "type": 2, "scope": 0, "initialValue": "Spades",
             "options": {{Options(Suits)}}},
            {"id": 4, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"},
            {"id": 5, "name": "Asked For", "type": 2, "scope": 0, "initialValue": "1",
             "options": {{Options("""["Nothing", "Ace", "7", "8", "9", "10", "Jack", "Queen"]""")}}}
          ],
          "startingDeck": [
            {"value": 12, "suit": 4}, {"value": 11, "suit": 1}, {"value": 1, "suit": 3}, {"value": 7, "suit": 2},
            {"value": 9, "suit": 4}
          ]
        }
        """);

    private static string Options(string names) =>
        "[" + string.Join(", ", System.Text.Json.JsonSerializer.Deserialize<string[]>(names)!
            .Select((n, i) => $$"""{"id": {{i + 1}}, "name": "{{n}}"}""")) + "]";

    [Theory]
    [InlineData("Jack of Hearts", 11)]
    [InlineData("Queen of Spades", 12)]
    [InlineData("Ace of Clubs", 14)]
    [InlineData("7 of Diamonds", 7)]
    public void A_number_card_variable_from_Rank_gets_the_rank_number(string card, int strength)
    {
        var game = NewGame();
        game.Place(card, 1);
        Assert.Equal(strength, game.Eval("[Strength:1]").AsNumber());
    }

    [Fact]
    public void Rank_works_as_a_number_in_arithmetic_and_functions()
    {
        var game = NewGame();
        game.Place("Jack of Hearts", 1);
        Assert.Equal(12, game.Eval("[Rank:1] + 1").AsNumber());
        Assert.Equal(10, game.Eval("min([Rank:1], 10)").AsNumber());
        Assert.True(game.Eval("[Rank:1] = Jack").AsBool());
    }

    [Fact]
    public void A_card_suit_copied_into_another_choice_keeps_its_name()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Set("Lead Suit", "[Suit:1]");
        Assert.Equal("Spades", game.Shown("Lead Suit"));
    }

    [Theory]
    [InlineData("Queen of Spades", true)]
    [InlineData("Jack of Hearts", false)]
    public void A_card_suit_compares_with_another_choice_by_name(string card, bool isTrump)
    {
        var game = NewGame(); // Trump = Spades
        game.Place(card, 1);
        Assert.Equal(isTrump, game.Eval("[Suit:1] = [Trump]").AsBool());
    }

    [Fact]
    public void Suit_counts_the_suit_a_choice_variable_names()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Place("9 of Spades", 2);
        game.Set("Lead Suit", "Spades");
        Assert.Equal(2, game.Eval("suit(1, 2, [Lead Suit])").AsNumber());
        game.Set("Lead Suit", "Hearts");
        Assert.Equal(0, game.Eval("suit(1, 2, [Lead Suit])").AsNumber());
    }

    [Fact]
    public void Or_stops_before_a_part_that_would_fail()
    {
        var game = NewGame(); // Lead Suit = None, which suit() can't count
        Assert.True(game.Eval("[Lead Suit] = None or suit(1, [Lead Suit]) > 0").AsBool());
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("2", false)]
    [InlineData("3", true)]
    public void Odd_rounds_with_whole_number_division(string round, bool odd)
    {
        var game = NewGame();
        game.Set("Round", round);
        Assert.Equal(odd, game.Eval("[Round] / 2 * 2 < [Round]").AsBool());
    }

    [Fact]
    public void Messages_show_choice_names()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Set("Lead Suit", "[Suit:1]");
        var context = new Card_Game_Engine.Engine.Expressions.ExpressionContext(game.Room,
            Card_Game_Engine.Engine.GameSnapshot.LiveOf(game.Room));
        Assert.Equal("Follow Spades with the Queen of Spades",
            Card_Game_Engine.Engine.Actions.ShowMessageAction.Fill("Follow {[Lead Suit]} with the {[Name:1]}", context));
    }

    [Fact]
    public void A_choice_named_like_a_number_is_set_by_its_name_not_by_the_id_with_that_number()
    {
        // "7" is option 3 and "Jack" option 7: setting [Rank] 7 must give "7", not option 7 (Jack). (Go Fish, v0.35)
        var game = NewGame();
        Assert.Equal("Nothing", game.Shown("Asked For")); // a stored id still works when no option has that name
        game.Place("7 of Diamonds", 1);
        game.Set("Asked For", "[Rank:1]");
        Assert.Equal("7", game.Shown("Asked For"));
        Assert.True(game.Eval("[Rank:1] = [Asked For]").AsBool());
    }
}

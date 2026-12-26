namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// Choices (suits, ranks, phases) inside formulas: a choice's text is its option name and its number is its
/// position in its list. Cases from the Crown &amp; Sabotage hand build, where both rules once broke.
/// </summary>
public class ChoiceValueTests
{
    private const string Suits = """["None", "Spades", "Hearts", "Diamonds", "Clubs"]""";

    // A 3x1 board; the deck starts on cell 0. Lead_Suit and Trump list the suits in a different order than the
    // card's built-in Suit (Hearts, Diamonds, Clubs, Spades), so ids differ and only names line up.
    private static TestGame NewGame() => new($$"""
        {
          "width": 3, "height": 1, "startingPosition": 0,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Strength", "type": 0, "scope": 3, "initialValue": "this.Rank",
             "exceptions": [{"when": "this.Rank = Ace", "value": "14"}]},
            {"id": 2, "name": "Lead_Suit", "type": 2, "scope": 0, "initialValue": "None",
             "options": {{Options(Suits)}}},
            {"id": 3, "name": "Trump", "type": 2, "scope": 0, "initialValue": "Spades",
             "options": {{Options(Suits)}}},
            {"id": 4, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"},
            {"id": 5, "name": "Asked_For", "type": 2, "scope": 0, "initialValue": "1",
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
        Assert.Equal(strength, game.Eval("cell(1).top.Strength").AsNumber());
    }

    [Fact]
    public void Rank_works_as_a_number_in_arithmetic_and_functions()
    {
        var game = NewGame();
        game.Place("Jack of Hearts", 1);
        Assert.Equal(12, game.Eval("cell(1).top.Rank + 1").AsNumber());
        Assert.Equal(10, game.Eval("min(cell(1).top.Rank, 10)").AsNumber());
        Assert.True(game.Eval("cell(1).top.Rank = Jack").AsBool());
    }

    [Fact]
    public void A_card_suit_copied_into_another_choice_keeps_its_name()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Set("Lead_Suit", "cell(1).top.Suit");
        Assert.Equal("Spades", game.Shown("Lead_Suit"));
    }

    [Theory]
    [InlineData("Queen of Spades", true)]
    [InlineData("Jack of Hearts", false)]
    public void A_card_suit_compares_with_another_choice_by_name(string card, bool isTrump)
    {
        var game = NewGame(); // Trump = Spades
        game.Place(card, 1);
        Assert.Equal(isTrump, game.Eval("cell(1).top.Suit = game.Trump").AsBool());
    }

    [Fact]
    public void Suit_counts_the_suit_a_choice_variable_names()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Place("9 of Spades", 2);
        game.Set("Lead_Suit", "Spades");
        Assert.Equal(2, game.Eval("suit(1, 2, game.Lead_Suit)").AsNumber());
        game.Set("Lead_Suit", "Hearts");
        Assert.Equal(0, game.Eval("suit(1, 2, game.Lead_Suit)").AsNumber());
    }

    [Fact]
    public void Or_stops_before_a_part_that_would_fail()
    {
        var game = NewGame(); // Lead_Suit = None, which suit() can't count
        Assert.True(game.Eval("game.Lead_Suit = None or suit(1, game.Lead_Suit) > 0").AsBool());
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("2", false)]
    [InlineData("3", true)]
    public void Odd_rounds_with_whole_number_division(string round, bool odd)
    {
        var game = NewGame();
        game.Set("Round", round);
        Assert.Equal(odd, game.Eval("game.Round / 2 * 2 < game.Round").AsBool());
    }

    [Fact]
    public void Messages_show_choice_names()
    {
        var game = NewGame();
        game.Place("Queen of Spades", 1);
        game.Set("Lead_Suit", "cell(1).top.Suit");
        var context = new Card_Game_Engine.Engine.Expressions.ExpressionContext(game.Room,
            Card_Game_Engine.Engine.GameSnapshot.LiveOf(game.Room));
        Assert.Equal("Follow Spades with the Queen of Spades",
            Card_Game_Engine.Engine.Actions.ShowMessageAction.Fill("Follow {game.Lead_Suit} with the {cell(1).top.Name}", context));
    }

    [Fact]
    public void A_choice_named_like_a_number_is_set_by_its_name_not_by_the_id_with_that_number()
    {
        // "7" is option 3 and "Jack" option 7: setting the rank 7 must give "7", not option 7 (Jack). (Go Fish, v0.35)
        var game = NewGame();
        Assert.Equal("Nothing", game.Shown("Asked_For")); // a stored id still works when no option has that name
        game.Place("7 of Diamonds", 1);
        game.Set("Asked_For", "cell(1).top.Rank");
        Assert.Equal("7", game.Shown("Asked_For"));
        Assert.True(game.Eval("cell(1).top.Rank = game.Asked_For").AsBool());
    }

    /// <summary>The builder keeps a choice's start as its number: "?" is number 1, and the bid began at the choice called "1".</summary>
    [Theory]
    [InlineData("1", "?")]
    [InlineData("3", "1")]
    [InlineData("Nil", "Nil")]
    public void A_choice_starts_at_the_one_the_builder_kept(string kept, string starts)
    {
        var bid = new Card_Game_Engine.Engine.Variables.VariableDefinition
        {
            Id = 1, Name = "Bid", Type = Card_Game_Engine.Engine.Variables.VariableTypeEnum.Enum, InitialValue = kept,
            Options = new() { new() { Id = 1, Name = "?" }, new() { Id = 2, Name = "Nil" }, new() { Id = 3, Name = "1" }, new() { Id = 4, Name = "2" } },
        };
        var players = new List<Card_Game_Engine.Models.Global.Classes.Player>();
        Assert.Equal(starts, Card_Game_Engine.Engine.Variables.VariableValues.Display(bid,
            Card_Game_Engine.Engine.Variables.VariableValues.Initial(bid, players), players));
    }

    /// <summary>Two winners read "-2, -3 win!": a list of players was written by their ids.</summary>
    [Fact]
    public void A_text_names_the_players_of_a_list()
    {
        var game = NewGame();
        var context = new Card_Game_Engine.Engine.Expressions.ExpressionContext(game.Room,
            Card_Game_Engine.Engine.GameSnapshot.LiveOf(game.Room));
        Assert.Equal($"{string.Join(", ", game.Room.Players.Select(p => p.Role))} win!",
            Card_Game_Engine.Engine.Actions.ShowMessageAction.Fill("{game.players} win!", context));
        Assert.Equal($"{game.Room.Players[0].Role} wins!",
            Card_Game_Engine.Engine.Actions.ShowMessageAction.Fill("{game.players.where(p => p = game.players.first)} wins!", context));
    }

    /// <summary>A text or a line of the game log said "Jack" for a 7: the choice's name was taken for another one's number.</summary>
    [Theory]
    [InlineData("7 of Diamonds", "7")]
    [InlineData("Jack of Hearts", "Jack")]
    public void A_choice_named_like_a_number_is_said_by_its_name(string card, string rank)
    {
        var game = NewGame();
        game.Place(card, 1);
        game.Set("Asked_For", "cell(1).top.Rank");
        var context = new Card_Game_Engine.Engine.Expressions.ExpressionContext(game.Room,
            Card_Game_Engine.Engine.GameSnapshot.LiveOf(game.Room));
        Assert.Equal($"Any {rank}s?", Card_Game_Engine.Engine.Actions.ShowMessageAction.Fill("Any {game.Asked_For}s?", context));

        var asked = game.Room.Variables.First(v => v.Name == "Asked_For");
        Assert.Equal(rank, Card_Game_Engine.Engine.Variables.VariableValues.DisplayWritten(asked, rank, game.Room.Players));
        Assert.Equal("Nothing", Card_Game_Engine.Engine.Variables.VariableValues.DisplayWritten(asked, "1", game.Room.Players));
    }
}

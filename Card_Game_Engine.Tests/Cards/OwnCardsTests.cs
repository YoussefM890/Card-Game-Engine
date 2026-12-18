using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Filter.Enums;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>
/// A game's own cards (v0.36): Rank, Suit and Color are default card variables a game may rename, give other
/// choices and numbers, or switch off (<c>cardColumns</c>); a card may carry its own name and picture. A game
/// without <c>cardColumns</c> plays exactly as before.
/// </summary>
public class OwnCardsTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // Rank is called Number: Ace counts 14, Jack and Queen both count 10, and the game adds 0, Skip, Turn Around
    // and a Wild without a number. Suit is called Colour with two colours of its own. Color is switched off.
    private const string Columns = """
        "cardColumns": {
          "rank": {"name": "Number", "options": [
            {"id": 1, "name": "Ace", "number": 14}, {"id": 7, "name": "7"}, {"id": 10, "name": "10"},
            {"id": 11, "name": "Jack", "number": 10}, {"id": 12, "name": "Queen", "number": 10},
            {"id": 101, "name": "0", "number": 0}, {"id": 102, "name": "Skip", "number": 20},
            {"id": 103, "name": "Turn Around", "number": 20}, {"id": 104, "name": "Wild"}]},
          "suit": {"name": "Colour", "options": [
            {"id": 101, "name": "Crimson"}, {"id": 102, "name": "Gold"}, {"id": 5, "name": "Other"}]},
          "color": {"off": true}
        }
        """;

    private const string Deck = """
        "startingDeck": [
          {"value": 7, "suit": 101}, {"value": 102, "suit": 101, "name": "Crimson Skip"},
          {"value": 104, "suit": 5}, {"value": 1, "suit": 102}, {"value": 101, "suit": 102},
          {"value": 11, "suit": 101}, {"value": 12, "suit": 102}, {"value": 10, "suit": 101},
          {"value": 103, "suit": 102, "face": "std:12:4"}
        ]
        """;

    private static string Game(string columns = Columns, string deck = Deck, string variables = """
        {"id": 1, "name": "Points", "type": 0, "scope": 3, "initialValue": "this.Number",
         "exceptions": [{"when": "this.Number = Wild", "value": "50"}, {"when": "this.Number = Turn Around", "value": "25"}]}
        """) => $$"""
        {
          "width": 4, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          {{columns}},
          "variables": [{{variables}}],
          {{deck}}
        }
        """;

    private static global::CreateGame Parse(string json) => JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;

    [Fact]
    public void A_card_is_named_from_the_games_own_choices_unless_it_has_a_name()
    {
        var names = new TestGame(Game()).Room.Grid[0].Cards.Select(c => c.Name).ToList();
        Assert.Contains("7 of Crimson", names);
        Assert.Contains("Crimson Skip", names); // its own name
        Assert.Contains("Wild", names); // suit Other: no "of ..."
        Assert.Contains("0 of Gold", names);
    }

    [Fact]
    public void Formulas_read_the_renamed_variables_by_their_new_and_their_standard_name()
    {
        var game = new TestGame(Game());
        game.Place("Crimson Skip", 1);
        Assert.True(game.Eval("cell(1).top.Number = Skip").AsBool());
        Assert.True(game.Eval("cell(1).top.Colour = Crimson").AsBool());
        Assert.True(game.Eval("cell(1).top.Rank = Skip and cell(1).top.Suit = Crimson").AsBool());
        Assert.Equal("Skip", game.Eval("cell(1).top.Number").ToString());
        Assert.Equal(1, game.Eval("rank(1, Skip)").AsNumber());
        Assert.Equal(1, game.Eval("suit(1, Crimson)").AsNumber());
        Assert.Equal(0, game.Eval("suit(1, Gold)").AsNumber());
    }

    [Fact]
    public void A_choice_of_several_words_needs_no_quotes()
    {
        var game = new TestGame(Game());
        game.Place("Turn Around of Gold", 1);
        Assert.True(game.Eval("cell(1).top.Number = Turn Around").AsBool());
        Assert.Equal(25, game.Eval("cell(1).top.Points").AsNumber());
    }

    [Fact]
    public void A_switched_off_variable_says_so()
    {
        var game = new TestGame(Game());
        game.Place("7 of Crimson", 1);
        var error = Assert.Throws<ExpressionException>(() => game.Eval("cell(1).top.Color = Red"));
        Assert.Contains("switched the card variable Color off", error.Message);
    }

    [Fact]
    public void A_choice_counts_as_its_number()
    {
        var game = new TestGame(Game());
        game.Place("Ace of Gold", 1);
        game.Place("7 of Crimson", 2);
        game.Place("Wild", 3);
        Assert.Equal(15, game.Eval("cell(1).top.Number + 1").AsNumber()); // Ace is 14 here
        Assert.True(game.Eval("cell(1).top.Number > cell(2).top.Number").AsBool());
        Assert.True(game.Eval("cell(1).top.Number = 14").AsBool()); // a plain number is compared with the choice's number
        Assert.False(game.Eval("cell(1).top.Number = 1").AsBool());
        Assert.True(game.Eval("cell(1).top.Number = Ace").AsBool());
        Assert.Equal(21, game.Eval("cell(3).top.Number + 0").AsNumber()); // no number given: the next after the highest (20)
        Assert.Equal(50, game.Eval("cell(3).top.Points").AsNumber());
        Assert.Equal(14, game.Eval("cell(1).top.Points").AsNumber());
    }

    [Fact]
    public void A_choice_against_a_number_variable_is_compared_by_its_number()
    {
        // this.Rank = game.Card_Played: the variable holds what a card counts as, not the name of a choice
        var game = new TestGame(Game(variables: """
            {"id": 1, "name": "Wanted", "type": 0, "scope": 0, "initialValue": "14"},
            {"id": 2, "name": "Points", "type": 0, "scope": 3, "initialValue": "this.Number"}
            """));
        game.Place("Ace of Gold", 1); // counts 14
        game.Place("Jack of Crimson", 2); // counts 10
        game.Place("10 of Crimson", 3);
        Assert.True(game.Eval("cell(1).top.Number = game.Wanted").AsBool());
        Assert.True(game.Eval("game.Wanted = cell(1).top.Number").AsBool());
        Assert.False(game.Eval("cell(2).top.Number = game.Wanted").AsBool());
        Assert.True(game.Eval("cell(2).top.Number < game.Wanted").AsBool());
        Assert.True(game.Eval("cell(2).top.Number = game.Wanted - 4").AsBool());
        Assert.True(game.Eval("cell(2).top.Number = cell(3).top.Points").AsBool()); // a Jack counts what the 10's Points say
        Assert.Equal(1, game.Eval("total(c => c.Number = game.Wanted, 1, 2, 3)").AsNumber());
    }

    [Fact]
    public void Two_choices_with_the_same_number_are_level_but_not_the_same()
    {
        var game = new TestGame(Game());
        game.Place("Jack of Crimson", 1);
        game.Place("Queen of Gold", 2);
        game.Place("10 of Crimson", 3);
        Assert.False(game.Eval("cell(1).top.Number = cell(2).top.Number").AsBool());
        Assert.True(game.Eval("cell(1).top.Number <> cell(2).top.Number").AsBool());
        Assert.True(game.Eval("cell(1).top.Number >= cell(2).top.Number").AsBool());
        Assert.True(game.Eval("cell(1).top.Number <= cell(2).top.Number").AsBool());
        Assert.False(game.Eval("cell(1).top.Number > cell(2).top.Number").AsBool());
        Assert.True(game.Eval("cell(1).top.Number = 10").AsBool()); // counts 10
        Assert.False(game.Eval("cell(1).top.Number = \"10\"").AsBool()); // but isn't the card called 10
        Assert.True(game.Eval("cell(3).top.Number = \"10\"").AsBool());
    }

    [Fact]
    public void A_card_filter_finds_cards_by_the_games_own_choices()
    {
        var game = new TestGame(Game());
        var cards = game.Room.Grid[0].Cards;
        var skips = cards.Where(c => game.Room.CardValues.Matches(c, -101, OperatorEnum.EqualTo, "102")).ToList();
        Assert.Equal("Crimson Skip", Assert.Single(skips).Name);
        var gold = cards.Where(c => game.Room.CardValues.Matches(c, -102, OperatorEnum.EqualTo, "Gold")).ToList();
        Assert.Equal(4, gold.Count);
        // Above the Queen (10): Ace 14, Skip 20, Turn Around 20, Wild 21. Not the Jack, which is level with her.
        var high = cards.Where(c => game.Room.CardValues.Matches(c, -101, OperatorEnum.GreaterThan, "Queen")).ToList();
        Assert.Equal(4, high.Count);
    }

    [Fact]
    public void A_picture_is_the_standard_one_only_when_value_and_suit_are_standard_and_a_given_one_is_kept()
    {
        var game = new TestGame(Game());
        var cards = game.Room.Grid[0].Cards;
        Assert.Equal("", cards.First(c => c.Name == "7 of Crimson").Face); // a suit of the game's own: no picture
        Assert.Equal("std:12:4", cards.First(c => c.Name == "Turn Around of Gold").Face);

        var standard = new TestGame("""
            {"width": 1, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
             "startingDeck": [{"value": 12, "suit": 4}, {"value": 1, "suit": 1, "face": "none"}]}
            """);
        Assert.Equal("std:12:4", standard.Room.Grid[0].Cards.First(c => c.Name == "Queen of Spades").Face);
        Assert.Equal("", standard.Room.Grid[0].Cards.First(c => c.Name == "Ace of Hearts").Face);
    }

    [Fact]
    public void A_card_carries_what_players_read_when_they_point_at_it()
    {
        var game = new TestGame(Game());
        var skip = game.Room.Grid[0].Cards.First(c => c.Name == "Crimson Skip");
        Assert.Equal("Number: Skip\nColour: Crimson\nPoints: 20", skip.Info);

        // "hidden" keeps a default variable out of it; a card variable only its creator's rules see stays out too
        var hidden = new TestGame(Game(Columns.Replace("\"suit\": {", "\"suit\": {\"hidden\": true, ")));
        Assert.Equal("Number: Skip\nPoints: 20", hidden.Room.Grid[0].Cards.First(c => c.Name == "Crimson Skip").Info);
    }

    [Fact]
    public void A_standard_game_is_untouched()
    {
        var game = new TestGame("""
            {"width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
             "startingDeck": [{"value": 12, "suit": 4}, {"value": 14, "suit": 5}, {"value": 1, "suit": 1}]}
            """);
        var queen = game.Room.Grid[0].Cards.First(c => c.Name == "Queen of Spades");
        Assert.Null(queen.Info); // the picture says it all
        Assert.Contains(game.Room.Grid[0].Cards, c => c.Name == "Joker");
        game.Place("Queen of Spades", 1);
        Assert.True(game.Eval("cell(1).top.Rank = Queen and cell(1).top.Suit = Spades and cell(1).top.Color = Black").AsBool());
        Assert.True(game.Eval("cell(1).top.Rank = 12 and cell(1).top.Rank > 10 and cell(1).top.Rank > Jack").AsBool());
        Assert.Equal(13, game.Eval("cell(1).top.Rank + 1").AsNumber());
    }

    [Fact]
    public void Color_with_the_games_own_choices_is_worked_out_per_card()
    {
        var game = new TestGame("""
            {"width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
             "cardColumns": {"color": {"name": "Side", "options": [{"id": 1, "name": "Light"}, {"id": 2, "name": "Dark"}],
                                       "initialValue": "Light",
                                       "exceptions": [{"when": "this.Suit = Spades or this.Rank = King", "value": "Dark"}]}},
             "startingDeck": [{"value": 12, "suit": 4}, {"value": 13, "suit": 1}, {"value": 2, "suit": 1}]}
            """);
        game.Place("King of Hearts", 1);
        Assert.True(game.Eval("cell(1).top.Side = Dark").AsBool());
        Assert.True(game.Eval("cell(1).top.Color = Dark").AsBool());
        game.Place("2 of Hearts", 1);
        Assert.True(game.Eval("cell(1).top.Side = Light").AsBool());
    }

    [Fact]
    public void Color_with_only_renamed_choices_is_still_worked_out_from_the_suit()
    {
        const string start = """
            {"width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
             "startingDeck": [{"value": 12, "suit": 4}, {"value": 2, "suit": 1}],
            """;
        var game = new TestGame(start + """
             "cardColumns": {"color": {"options": [{"id": 1, "name": "Rouge"}, {"id": 2, "name": "Noir"}, {"id": 3, "name": "Rien"}]}}}
            """);
        game.Place("Queen of Spades", 1);
        Assert.True(game.Eval("cell(1).top.Color = Noir").AsBool());
        game.Place("2 of Hearts", 1);
        Assert.True(game.Eval("cell(1).top.Color = Rouge").AsBool());

        // A standard choice taken away with nothing said about how Color is worked out now
        var room = new Card_Game_Engine.Models.Global.Classes.Room("test");
        var problems = room.LoadGame(Parse(start + """
             "cardColumns": {"color": {"options": [{"id": 1, "name": "Rouge"}, {"id": 101, "name": "Bleu"}]}}}
            """));
        Assert.Contains(problems, p => p.Contains("no longer has all of the standard choices"));
    }

    [Fact]
    public void A_deck_card_with_a_value_the_game_doesnt_list_is_reported()
    {
        var game = Parse(Game(deck: """ "startingDeck": [{"value": 7, "suit": 101}, {"value": 13, "suit": 101}] """));
        var room = new Card_Game_Engine.Models.Global.Classes.Room("test");
        Assert.Contains(room.LoadGame(game), p => p.Contains("has the value 13"));
        Assert.Contains(GameChecker.Check(game),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("cards with the value 13"));
    }

    [Fact]
    public void The_checker_reports_broken_choices_a_taken_name_and_choices_no_card_uses()
    {
        var doubled = Parse(Game(Columns.Replace("{\"id\": 102, \"name\": \"Skip\"", "{\"id\": 102, \"name\": \"0\"")));
        Assert.Contains(GameChecker.Check(doubled), c => c.Message.Contains("has the choice \"0\" 2 times"));

        var taken = Parse(Game(variables: """{"id": 1, "name": "Number", "type": 0, "scope": 3, "initialValue": "1"}"""));
        Assert.Contains(GameChecker.Check(taken), c => c.Message.Contains("the name is taken by the card variable"));

        // The standard name is free once the game calls its Rank something else
        var freed = Parse(Game(variables: """{"id": 1, "name": "Rank", "type": 0, "scope": 3, "initialValue": "this.Number * 2"}"""));
        Assert.DoesNotContain(GameChecker.Check(freed), c => c.Message.Contains("the name is taken"));
        var game = new TestGame(Game(variables: """{"id": 1, "name": "Rank", "type": 0, "scope": 3, "initialValue": "this.Number * 2"}"""));
        game.Place("7 of Crimson", 1);
        Assert.Equal(14, game.Eval("cell(1).top.Rank").AsNumber());

        var unused = Parse(Game(deck: """ "startingDeck": [{"value": 7, "suit": 101}] """));
        Assert.Contains(GameChecker.Check(unused),
            c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("no card in the deck is 0, Skip, Turn Around, Wild"));
        Assert.DoesNotContain(GameChecker.Check(Parse(Game())), c => c.Severity == CheckSeverityEnum.Error);
    }

    [Fact]
    public void The_standard_ranks_compare_with_any_number()
    {
        // v0.46: a game with the standard cards. "this.Rank <> 0" failed as "0 is not a choice of Rank", so a
        // pick with it let no card be picked
        var game = new TestGame("""
            {"width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
             "startingDeck": [{"value": 1, "suit": 1}, {"value": 12, "suit": 2}]}
            """);
        game.Place("Ace of Hearts", 0);
        game.Place("Queen of Diamonds", 1);
        Assert.True(game.Eval("cell(0).top.Rank <> 0").AsBool());
        Assert.False(game.Eval("cell(0).top.Rank = 0").AsBool());
        Assert.True(game.Eval("cell(0).top.Rank = 1").AsBool());
        Assert.True(game.Eval("cell(1).top.Rank = Queen").AsBool());
        Assert.True(game.Eval("cell(1).top.Rank = 12 and cell(1).top.Rank < 15").AsBool());
        Assert.True(game.Eval("cell(1).top.Rank > cell(0).top.Rank").AsBool());
    }
}

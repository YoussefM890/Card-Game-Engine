namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// Names with spaces work in formulas without quotes when they are a known player, team or choice option. Both
/// Opus and the hand build wrote game.Phase = Round over without quotes; the formula broke and the game froze.
/// </summary>
public class NamesWithSpacesTests
{
    private static TestGame NewGame() => new("""
        {
          "width": 1, "height": 1,
          "modules": ["variables", "teams"],
          "teams": [{"id": 1, "name": "Team Gold"}, {"id": 2, "name": "Team Shadow"}],
          "players": [{"id": -1, "role": "Seat 1", "teamId": 1}, {"id": -2, "role": "Seat 10", "teamId": 2}],
          "variables": [
            {"id": 1, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Round over",
             "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "Round over"}]},
            {"id": 2, "name": "Bidder", "type": 3, "scope": 0, "initialValue": "-2"},
            {"id": 3, "name": "Score", "type": 0, "scope": 2, "initialValue": "5"}
          ]
        }
        """);

    [Fact]
    public void A_choice_option_with_a_space_needs_no_quotes()
    {
        var game = NewGame();
        Assert.True(game.Eval("game.Phase = Round over").AsBool());
        Assert.False(game.Eval("game.Phase = Bidding or game.Phase <> Round over").AsBool());
    }

    [Fact]
    public void The_longest_known_name_wins()
    {
        var game = NewGame(); // Bidder = Seat 10
        Assert.True(game.Eval("game.Bidder = Seat 10").AsBool());
        Assert.False(game.Eval("game.Bidder = Seat 1").AsBool());
    }

    [Fact]
    public void Team_names_with_spaces_work_as_owners_and_values()
    {
        var game = NewGame();
        Assert.Equal(5, game.Eval("Team Gold.Score").AsNumber());
    }

    [Fact]
    public void Quotes_still_work_and_text_in_quotes_is_left_alone()
    {
        var game = NewGame();
        Assert.True(game.Eval("game.Phase = \"Round over\"").AsBool());
        Assert.Equal("say Round over", game.Eval("\"say Round over\"").ToString());
    }

    [Fact]
    public void Part_of_a_longer_word_is_not_a_name()
    {
        Assert.Equal("game.Phase = \"Round over\" and Round overtime",
            Card_Game_Engine.Engine.Expressions.Expression.QuoteKnownNames("game.Phase = Round over and Round overtime",
                new[] { "Round over" }));
    }
}

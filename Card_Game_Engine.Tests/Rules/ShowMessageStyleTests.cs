using Card_Game_Engine.Engine.Actions;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>The Show Message action's styles reach the players as chosen (v0.42 added the splash).</summary>
public class ShowMessageStyleTests
{
    private static string Game(string style) => $$"""
        {
          "width": 2, "height": 1, "startingPosition": 0,
          "players": [{"id": -1, "role": "Seat 1"}],
          "startingDeck": [{"value": 5, "suit": 1}],
          "rules": [{"description": "Say", "triggers": [{"id": 0, "parameters": []}], "actions": [
            {"id": 10, "parameters": [{"id": 9, "value": "Round 2"}, {"id": 19, "value": "{{style}}"}]}], "rules": []}]
        }
        """;

    private static GameMessage Sent(string style)
    {
        var game = new TestGame(Game(style));
        game.Room.RuleService.FireTriggerIfFound(0);
        return Assert.Single(game.Room.PendingMessages);
    }

    [Fact]
    public void A_splash_reaches_the_players_as_style_3() =>
        Assert.Equal(MessageStyleEnum.Splash, Sent("3").Style);

    [Fact]
    public void A_speech_bubble_names_the_player_who_says_it()
    {
        var game = new TestGame(Game("4").Replace("{\"id\": 19, \"value\": \"4\"}",
            "{\"id\": 19, \"value\": \"4\"}, {\"id\": 30, \"value\": \"Seat 1\"}"));
        game.Room.RuleService.FireTriggerIfFound(0);
        var message = Assert.Single(game.Room.PendingMessages);
        Assert.Equal(MessageStyleEnum.Bubble, message.Style);
        Assert.Equal(-1, message.SpeakerId);
        Assert.Null(message.PlayerIds); // everyone sees the bubble
    }

    [Fact]
    public void A_speech_bubble_nobody_says_is_sent_as_a_toast()
    {
        // The start rule runs by itself: nobody pressed or moved, and no speaker is given
        var message = Sent("4");
        Assert.Equal(MessageStyleEnum.Toast, message.Style);
        Assert.Null(message.SpeakerId);
    }

    [Fact]
    public void An_unknown_style_falls_back_to_a_toast() =>
        Assert.Equal(MessageStyleEnum.Toast, Sent("9").Style);

    [Fact]
    public void A_banner_may_be_empty_to_clear_the_banner()
    {
        var game = new TestGame(Game("1").Replace("Round 2", ""));
        game.Room.RuleService.FireTriggerIfFound(0);
        var message = Assert.Single(game.Room.PendingMessages);
        Assert.Equal(MessageStyleEnum.Banner, message.Style);
        Assert.Equal("", message.Text);
    }
}

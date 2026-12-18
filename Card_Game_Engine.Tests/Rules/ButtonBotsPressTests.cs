using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// A button can say that bots press it only when they have nothing else to do (v0.36): an optional "Draw" a player
/// may always press would otherwise be pressed all game long by bots, which play at random.
/// </summary>
public class ButtonBotsPressTests
{
    // One card on a 2 x 1 board anyone may move, a Play button (only while Open) and a Draw button for when stuck.
    private static TestGame Started(bool card, string open)
    {
        var game = new TestGame("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "variables": [{"id": 1, "name": "Open", "type": 1, "scope": 0, "initialValue": "OPEN"}],
              "startingDeck": [DECK],
              "manualTriggers": [
                {"id": -1, "name": "Play", "visibleTo": [-1], "availableWhen": "game.Open = Yes"},
                {"id": -2, "name": "Draw", "visibleTo": [-1], "botsPress": 1}],
              "rules": []
            }
            """.Replace("OPEN", open).Replace("DECK", card ? """{"value": 2, "suit": 1}""" : ""));
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    private static List<BotIntention> Picks(TestGame game) =>
        Enumerable.Range(0, 60).Select(_ => BotService.Pick(game.Room, -1)!).ToList();

    [Fact]
    public void Left_alone_while_the_bot_has_another_button()
    {
        Assert.All(Picks(Started(card: false, open: "Yes")), pick => Assert.Equal(-1, pick.ButtonId));
    }

    [Fact]
    public void Left_alone_while_the_bot_has_a_card_to_move()
    {
        Assert.All(Picks(Started(card: true, open: "No")),
            pick => Assert.Equal(BotIntentionKindEnum.Move, pick.Kind));
    }

    [Fact]
    public void Pressed_when_there_is_nothing_else_to_do()
    {
        var game = Started(card: false, open: "No");
        Assert.All(Picks(game), pick => Assert.Equal(-2, pick.ButtonId));
        // People are never held back by it: the button works for them whatever else they could do
        Assert.True(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers[1], -1));
    }
}

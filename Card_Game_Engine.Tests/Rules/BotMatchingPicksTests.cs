using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>A bot's selection backtracks: a first pick with no mate (the Queen of an Old Maid pair) is never kept.</summary>
public class BotMatchingPicksTests
{
    [Fact]
    public void Bot_always_finds_the_pair_when_the_first_pick_may_be_a_card_with_no_mate()
    {
        var game = new TestGame("""
            {
              "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "variables": [{"id": 2, "name": "First", "type": 5, "scope": 0}, {"id": 3, "name": "Second", "type": 5, "scope": 0}],
              "grid": {
                "0": {"id": 0, "visibility": 3, "label": "Deck"},
                "1": {"id": 1, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any", "label": "Hand"}
              },
              "startingDeck": [{"value": 12, "suit": 4}, {"value": 7, "suit": 4}, {"value": 7, "suit": 3}],
              "manualTriggers": [{"id": -1, "name": "Pair", "visibleTo": [-1], "startsWith": 1,
                "picks": [{"variable": 2, "from": [1]},
                          {"variable": 3, "from": [1], "which": "this.Rank = game.First.first.Rank"}]}],
              "rules": []
            }
            """);
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.RuleService.FireTriggerIfFound(0);
        foreach (var card in new[] { "Queen of Spades", "7 of Spades", "7 of Clubs" }) game.Place(card, 1);

        var action = game.Room.ManualTriggers[0];
        for (var i = 0; i < 300; i++)
        {
            var picks = PickEngine.RandomSelection(game.Room, -1, action, new Random(i));
            Assert.NotNull(picks);
            Assert.True(PickEngine.Valid(game.Room, -1, action, picks!));
            Assert.Equal(2, picks!.Total);
        }
    }
}

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// A player's id says whose variable it is, like the role name does: [Bid:-1]. Two AI-made games (Spades, Old
/// Maid) wrote it that way, since ids are what Player variables hold, and broke on "-1 is not a player".
/// </summary>
public class OwnerByIdTests
{
    private static TestGame NewGame() => new("""
        {
          "width": 1, "height": 1,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "variables": [{"id": 1, "name": "Bid", "type": 0, "scope": 1, "initialValue": "3"}]
        }
        """);

    [Fact]
    public void A_player_id_works_as_the_owner()
    {
        var game = NewGame();
        Assert.Equal(6, game.Eval("[Bid:-1] + [Bid:-2]").AsNumber());
        Assert.Equal(game.Eval("[Bid:North]").AsNumber(), game.Eval("[Bid:-1]").AsNumber());
    }

    [Fact]
    public void An_id_no_player_has_is_still_an_error()
    {
        var game = NewGame();
        Assert.ThrowsAny<Exception>(() => game.Eval("[Bid:-7]").AsNumber());
    }
}

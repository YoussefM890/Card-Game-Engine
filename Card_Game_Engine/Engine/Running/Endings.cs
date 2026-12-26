using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// v0.59: what fills a player's whole screen when the game ends, behind the end card: confetti or fireworks for those who
/// won, a calm light for the others. Only something to see.
/// </summary>
public static class Endings
{
    public const string Automatic = "automatic";
    public const string Confetti = "confetti";
    public const string Fireworks = "fireworks";
    public const string Calm = "calm";
    public const string None = "none";

    /// <summary>
    /// What this player sees (null: nothing). Without an own choice of the step, only a game that says who won has one; a
    /// chosen one is for everybody when it doesn't say. Whoever only watches sees the winners' ending.
    /// </summary>
    public static string? For(Room room, int? playerId)
    {
        if (!room.Ended || room.Ending == None) return null;
        var won = room.Won;
        var chosen = room.Ending is Confetti or Fireworks or Calm ? room.Ending : null;
        if (won.Kind == WhoWonEnum.NotSaid) return chosen;
        if (won.Kind is WhoWonEnum.Draw or WhoWonEnum.Nobody) return Calm;
        return playerId is { } player && !won.PlayerIds.Contains(player) ? Calm : chosen ?? Confetti;
    }
}

namespace Card_Game_Engine.Engine.Running;

/// <summary>How End Game said the game was decided (v0.58).</summary>
public enum WhoWonEnum
{
    /// <summary>End Game says nothing about it (every game before v0.58).</summary>
    NotSaid = 0,
    Players = 1,
    Teams = 2,
    Draw = 3,
    Nobody = 4,
}

/// <summary>Who won as the browser reads it: "players", "teams", "draw" or "nobody", with the winners.</summary>
public sealed record WhoWonView(string Kind, IReadOnlyList<int> PlayerIds, IReadOnlyList<int> TeamIds)
{
    public static WhoWonView? Of(Card_Game_Engine.Models.Global.Classes.Room room) => room.Won.Kind == WhoWonEnum.NotSaid
        ? null
        : new WhoWonView(room.Won.Kind.ToString().ToLowerInvariant(), room.Won.PlayerIds, room.Won.TeamIds);
}

/// <summary>
/// v0.58: who won, as End Game says it: some players, some sides, a draw or nobody. The end card shows it, Simulate
/// counts it and a bot that thinks ahead plays for it. Never changed once made.
/// </summary>
/// <param name="PlayerIds">Every player who won, the members of a winning side included.</param>
/// <param name="TeamIds">The sides that won, when the game named sides.</param>
public sealed record WhoWon(WhoWonEnum Kind, IReadOnlyList<int> PlayerIds, IReadOnlyList<int> TeamIds)
{
    public static readonly WhoWon NotSaid = new(WhoWonEnum.NotSaid, Array.Empty<int>(), Array.Empty<int>());
    public static readonly WhoWon Draw = new(WhoWonEnum.Draw, Array.Empty<int>(), Array.Empty<int>());
    public static readonly WhoWon Nobody = new(WhoWonEnum.Nobody, Array.Empty<int>(), Array.Empty<int>());

    /// <summary>What the end is worth to a player: 1 won, 0 lost, a half for a draw; null when the game didn't say.</summary>
    public double? WorthTo(int playerId) => Kind switch
    {
        WhoWonEnum.NotSaid => null,
        WhoWonEnum.Draw => 0.5,
        WhoWonEnum.Nobody => 0,
        _ => PlayerIds.Contains(playerId) ? 1 : 0,
    };
}

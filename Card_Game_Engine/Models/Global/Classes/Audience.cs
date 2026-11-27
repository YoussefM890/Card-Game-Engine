namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>One kind of viewer a piece of information can be shown to. Several can be combined.</summary>
public enum AudienceEnum
{
    /// <summary>Every player (and spectators).</summary>
    All = 0,

    /// <summary>The owner: the player itself (player values) or the team's members (team values).</summary>
    Owner = 1,

    /// <summary>Everyone on the owner's team.</summary>
    OwnersTeam = 2,

    /// <summary>The players listed in <see cref="Visibility.PlayerIds"/>.</summary>
    SpecificPlayers = 3,

    /// <summary>The members of the teams listed in <see cref="Visibility.TeamIds"/>.</summary>
    SpecificTeams = 4,
}

/// <summary>
/// Who may see something, as a set of audiences (an empty set means nobody). Built to be shared by
/// variables now and by cells and cards later.
/// </summary>
public class Visibility
{
    public List<AudienceEnum> Audiences { get; set; } = new() { AudienceEnum.All };
    public List<int> PlayerIds { get; set; } = new();
    public List<int> TeamIds { get; set; } = new();

    /// <summary>
    /// Whether a viewer may see a value owned by a player or team.
    /// </summary>
    /// <param name="viewer">The viewing player, or null for a spectator.</param>
    /// <param name="ownerPlayers">The players who own the value (one player, a team's members, or none for game values).</param>
    /// <param name="teamOf">Looks up a player's team id.</param>
    public bool CanSee(int? viewer, IReadOnlyCollection<int> ownerPlayers, Func<int, int?> teamOf)
    {
        if (Audiences.Contains(AudienceEnum.All)) return true;
        if (viewer is not { } v) return false;

        var viewerTeam = teamOf(v);
        foreach (var audience in Audiences)
        {
            var sees = audience switch
            {
                AudienceEnum.Owner => ownerPlayers.Contains(v),
                AudienceEnum.OwnersTeam => ownerPlayers.Any(p => teamOf(p) == viewerTeam && viewerTeam != null),
                AudienceEnum.SpecificPlayers => PlayerIds.Contains(v),
                AudienceEnum.SpecificTeams => viewerTeam is { } t && TeamIds.Contains(t),
                _ => false,
            };
            if (sees) return true;
        }

        return false;
    }
}

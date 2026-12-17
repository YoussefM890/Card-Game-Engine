namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// A group of players that plays as one side. Every player belongs to exactly one team: players the
/// creator did not put in a team get a solo team of their own (Solo = true, Id = the player's id).
/// Creator-made teams use positive ids, so they never clash with solo teams (player ids are negative).
/// </summary>
public class Team
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    /// <summary>True for the automatic one-player team of a player who is in no creator-made team.</summary>
    public bool Solo { get; set; }

    /// <summary>
    /// The teams a game really has: the creator's teams (only when the teams module is on) plus a solo team
    /// for every other player. Sets each player's TeamId to their team.
    /// </summary>
    public static List<Team> Resolve(bool teamsEnabled, IEnumerable<Team>? creatorTeams, List<Player> players)
    {
        var teams = teamsEnabled
            ? (creatorTeams ?? Enumerable.Empty<Team>())
            .Where(t => t.Id > 0)
            .GroupBy(t => t.Id).Select(g => g.First())
            .Select(t => new Team { Id = t.Id, Name = string.IsNullOrWhiteSpace(t.Name) ? $"Team {t.Id}" : t.Name })
            .ToList()
            : new List<Team>();

        var teamIds = teams.Select(t => t.Id).ToHashSet();
        foreach (var player in players)
        {
            if (player.TeamId is { } id && teamIds.Contains(id)) continue;

            player.TeamId = player.Id;
            teams.Add(new Team { Id = player.Id, Name = player.Role, Solo = true });
        }

        // Drop creator teams nobody plays in.
        var usedIds = players.Select(p => p.TeamId).ToHashSet();
        return teams.Where(t => usedIds.Contains(t.Id)).ToList();
    }
}

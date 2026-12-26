namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// Complete state of the room including all participants and available players
/// </summary>
public class RoomState
{
    public RoomState(string roomId, List<RoomParticipant> participants, List<Player> availablePlayers)
    {
        RoomId = roomId;
        Participants = participants;
        AvailablePlayers = availablePlayers;
    }

    public string RoomId { get; set; }
    public List<RoomParticipant> Participants { get; set; }
    public List<Player> AvailablePlayers { get; set; } // Players no person is assigned to

    /// <summary>Seats a bot plays (a seat may have a person and a bot).</summary>
    public List<int> BotPlayerIds { get; set; } = new();

    /// <summary>v0.58: how well each of those bots plays ("Medium"), for the lobby's seats.</summary>
    public Dictionary<int, string> BotLevels { get; set; } = new();

    /// <summary>v0.58: the seats of players who left during the game.</summary>
    public List<KeptSeatView> KeptSeats { get; set; } = new();

    /// <summary>v0.58: people who join choose their own seat, also one a bot plays.</summary>
    public bool SeatsOpen { get; set; }
}

/// <param name="ByBot">A bot plays on until they come back.</param>
public sealed record KeptSeatView(int PlayerId, string Name, bool ByBot);

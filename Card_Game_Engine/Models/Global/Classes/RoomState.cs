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
}
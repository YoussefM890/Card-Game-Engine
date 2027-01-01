using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class UserInfo
{
    public UserInfo(string roomId, RoleEnum role = RoleEnum.Spectator, bool isRoomOwner = false, Player? player = null)
    {
        RoomId = roomId;
        Role = role;
        IsRoomOwner = isRoomOwner;
        Player = player;
    }

    public string Name { get; set; }
    public string RoomId { get; set; }
    public RoleEnum Role { get; set; }
    public bool IsRoomOwner { get; set; }
    public Player? Player { get; set; }

    /// <summary>The room already has a game (Save &amp; play was pressed): a returning host goes to the table.</summary>
    public bool HasGame { get; set; }

    /// <summary>v0.63: a room to practise in (<see cref="Room.Practice"/>).</summary>
    public bool Practice { get; set; }
}
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class User
{
    public User(string id, bool isRoomOwner, string name, RoleEnum role = RoleEnum.Spectator)
    {
        Id = id;
        IsRoomOwner = isRoomOwner;
        Name = name;
        Role = role;
        JoinedAt = DateTime.Now;
    }

    public string Id { get; set; }
    public bool IsRoomOwner { get; set; }
    public string Name { get; set; }
    public RoleEnum Role { get; set; }
    public DateTime JoinedAt { get; set; }

    /// <summary>When the person's last connection dropped; null while connected. See RoomsService.</summary>
    public DateTime? DisconnectedAt { get; set; }

    /// <summary>v0.60: how fast cards move on this person's own screen, when they chose it (null: as the game says).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? MoveSpeed { get; set; }

    public User DeepCopy()
    {
        return new User(Id, IsRoomOwner, Name, Role)
        {
            JoinedAt = JoinedAt,
            DisconnectedAt = DisconnectedAt,
            MoveSpeed = MoveSpeed,
        };
    }
}
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class Player
{
    public Player(int id, string role, string description, PerspectiveEnum perspective = PerspectiveEnum.Bottom)
    {
        Id = id;
        Role = role;
        Description = description;
        Perspective = perspective;
    }

    public int Id { get; set; }
    public string Role { get; set; }
    public string Description { get; set; }
    public PerspectiveEnum Perspective { get; set; }
    /// <summary>The player's team (see <see cref="Team"/>). After a game is created it is always set.</summary>
    public int? TeamId { get; set; }

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    public Player DeepCopy()
    {
        return new Player(Id, Role, Description, Perspective) { TeamId = TeamId };
    }

    public override string ToString()
    {
        return $"Player {Id}: {Role} (Team: {TeamId}, Perspective: {Perspective})";
    }
}
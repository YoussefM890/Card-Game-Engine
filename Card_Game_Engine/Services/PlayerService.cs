using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services;

public class PlayerService
{
    // The room, not its list: a new game replaces Room.Players (Save & play), and copies must see the new one.
    private readonly Room _room;

    public PlayerService(Room room)
    {
        _room = room;
    }

    public List<Player> DeepCopy()
    {
        return _room.Players.Select(player => player.DeepCopy()).ToList();
    }
}
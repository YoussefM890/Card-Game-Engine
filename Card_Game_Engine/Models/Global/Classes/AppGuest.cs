namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// v0.63: somebody in the room whom the app plays (Sam, of the tutorial). In the room he is a person like any other: he
/// waits without a seat until the host seats him, and does there what he is told. He has no connection and is none of the
/// room's <see cref="Room.Users"/>, so he counts nowhere: not among the people online, not in a list of rooms, not for the
/// room's limit, and a room with only him in it closes.
/// </summary>
public sealed record AppGuest(string Id, string Name)
{
    private const string Prefix = "guest:";

    /// <summary>More than this is no table of friends.</summary>
    public const int Most = 8;

    public static AppGuest Called(string name) => new(Prefix + Guid.NewGuid().ToString("N"), name);
}

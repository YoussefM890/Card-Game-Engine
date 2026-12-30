using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services.Stats;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: what the owner switches while the app runs.</summary>
public class SwitchTests
{
    [Fact]
    public async Task No_new_rooms_stops_only_new_ones()
    {
        using var at = new StatsBench();
        await at.Playing();
        at.Switches.SwitchRooms(false);
        await at.As("another").CreateRoom("Ada");
        Assert.Null(at.Rooms.GetRoomByUserId("another"));
        Assert.Contains(at.Hub.All, s => s.What is Alert { Message: AppSwitches.NoRooms });
        Assert.Equal(1, at.Counts.Moment().Playing);
        // Who only knows a room's address still gets in
        await at.As("another").JoinRoom(at.Rooms.GetRoomByUserId("host")!.Id, "Ada");
        Assert.NotNull(at.Rooms.GetRoomByUserId("another"));

        at.Switches.SwitchRooms(true);
        await at.As("late").CreateRoom("Lena");
        Assert.NotNull(at.Rooms.GetRoomByUserId("late"));
        at.Rooms.RemoveUserIfInRoom("late");
    }

    [Fact]
    public async Task A_room_the_owner_closes_is_gone_and_its_people_are_told()
    {
        using var at = new StatsBench();
        await at.Playing();
        var number = Assert.Single(at.Counts.Rooms()).Number;
        Assert.Equal(new[] { "host", "guest" }, at.Rooms.Close(at.Counts.IdOf(number)!));
        Assert.Null(at.Rooms.GetRoomByUserId("guest"));
        Assert.Null(at.Counts.IdOf(number));
        Assert.Null(at.Rooms.Close("no such room"));
        Assert.Equal((1, 1), (at.Played().Started, at.Played().Left));
    }

    /// <summary>The message and the rooms are for a moment; the AI stays off after a new start, and when a damaged file is replaced.</summary>
    [Fact]
    public void What_stays_after_a_new_start()
    {
        using var at = new StatsBench();
        at.Stats.Read(_ => 0); // (the file is open and has said how the switches stood)
        at.Hub.All.Clear();
        at.Switches.Say("  A new version\n\n comes   in 5 minutes. ");
        at.Switches.SwitchRooms(false);
        at.Switches.SwitchAi(false);
        at.Switches.SwitchNotes(true);
        Assert.Equal("A new version comes in 5 minutes.", at.Switches.Now.Message);
        Assert.Equal(4, at.Hub.All.Count(s => s.Method == "ReceiveAppState"));
        at.Stats.Dispose();

        using var again = new StatsStore(at.Folder, NullLogger<StatsStore>.Instance, at.Clock);
        var switches = new AppSwitches(again);
        again.Read(_ => 0);
        Assert.Equal((null, false, true, true), (switches.Now.Message, switches.Now.Ai, switches.Now.Rooms, switches.Now.Notes));
        switches.SwitchAi(true);
        Assert.True(switches.Now.Ai);
        Assert.Equal("on", again.Read(d => d.Setting("ai")));
    }

    [Fact]
    public void A_message_has_an_end_and_an_empty_one_takes_it_away()
    {
        using var at = new StatsBench();
        at.Switches.Say(new string('x', 5000));
        Assert.Equal(AppSwitches.LongestMessage, at.Switches.Now.Message!.Length);
        at.Switches.Say(" \n ");
        Assert.Null(at.Switches.Now.Message);
    }
}

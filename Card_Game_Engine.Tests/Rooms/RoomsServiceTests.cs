using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Rooms;

/// <summary>Who stays in a room through dropped connections, and when rooms close.</summary>
public class RoomsServiceTests
{
    private static RoomsService Service(int maxRooms = 30, int? maxPractice = null) => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Rooms:Max"] = maxRooms.ToString(), ["Rooms:MaxPractice"] = maxPractice?.ToString() })
        .Build());

    [Fact]
    public void A_dropped_person_keeps_their_place_and_gets_it_back_on_reconnect()
    {
        var rooms = Service();
        rooms.Connected("host");
        var roomId = rooms.CreateRoom("host", "Ana");
        rooms.Connected("friend");
        rooms.JoinRoom(roomId, "friend", "Bo");

        Assert.NotNull(rooms.Disconnected("friend"));
        Assert.NotNull(rooms.GetRoomById(roomId)!.GetUser("friend")!.DisconnectedAt);

        var back = rooms.Connected("friend");
        Assert.Equal(roomId, back!.Id);
        Assert.Null(back.GetUser("friend")!.DisconnectedAt);
        Assert.Empty(rooms.RemoveDroppedPlayers(DateTime.UtcNow + TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void A_second_tab_closing_does_not_count_as_a_drop()
    {
        var rooms = Service();
        rooms.Connected("host");
        rooms.Connected("host");
        var roomId = rooms.CreateRoom("host", null);

        Assert.Null(rooms.Disconnected("host"));
        Assert.Null(rooms.GetRoomById(roomId)!.GetUser("host")!.DisconnectedAt);
    }

    [Fact]
    public void Someone_who_stays_away_past_the_wait_is_removed_and_the_room_stays_open()
    {
        var rooms = Service();
        rooms.Connected("host");
        var roomId = rooms.CreateRoom("host", "Ana");
        rooms.Connected("friend");
        rooms.JoinRoom(roomId, "friend", "Bo");
        rooms.Disconnected("friend");

        Assert.Empty(rooms.RemoveDroppedPlayers(DateTime.UtcNow + TimeSpan.FromSeconds(30)));
        var changes = rooms.RemoveDroppedPlayers(DateTime.UtcNow + RoomsService.SeatKeptFor + TimeSpan.FromSeconds(1));

        var (room, removed, closed) = Assert.Single(changes);
        Assert.Equal("friend", Assert.Single(removed).Id);
        Assert.False(closed);
        Assert.Null(room.GetUser("friend"));
        Assert.NotNull(rooms.GetRoomById(roomId));
    }

    [Fact]
    public void The_room_closes_when_the_host_stays_away_past_the_wait()
    {
        var rooms = Service();
        rooms.Connected("host");
        var roomId = rooms.CreateRoom("host", "Ana");
        rooms.Disconnected("host");

        var (_, _, closed) = Assert.Single(rooms.RemoveDroppedPlayers(DateTime.UtcNow + TimeSpan.FromMinutes(3)));
        Assert.True(closed);
        Assert.Null(rooms.GetRoomById(roomId));
    }

    [Fact]
    public void The_room_closes_when_the_last_person_leaves()
    {
        var rooms = Service();
        var roomId = rooms.CreateRoom("host", "Ana");
        rooms.RemoveUserIfInRoom("host");
        Assert.Null(rooms.GetRoomById(roomId));
    }

    [Fact]
    public void Rejoining_a_room_you_are_in_does_not_add_you_twice()
    {
        var rooms = Service();
        var roomId = rooms.CreateRoom("host", "Ana");
        rooms.JoinRoom(roomId, "friend", "Bo");
        rooms.JoinRoom(roomId, "friend", "Bo");
        Assert.Equal(2, rooms.GetRoomById(roomId)!.Users.Count);
    }

    [Fact]
    public void Names_are_cleaned_and_default_to_Player_N()
    {
        var rooms = Service();
        var roomId = rooms.CreateRoom("host", "   ");
        rooms.JoinRoom(roomId, "friend", "  A very long name that keeps going on  ");
        var users = rooms.GetRoomById(roomId)!.Users;
        Assert.Equal("Player 1", users[0].Name);
        Assert.True(users[1].Name.Length <= 24);
        Assert.StartsWith("A very long name", users[1].Name);
    }

    [Fact]
    public void Renaming_changes_the_name_and_an_empty_name_changes_nothing()
    {
        var rooms = Service();
        var roomId = rooms.CreateRoom("host", "Ana");
        Assert.NotNull(rooms.Rename("host", "  Anabelle "));
        Assert.Equal("Anabelle", rooms.GetRoomById(roomId)!.GetUser("host")!.Name);
        rooms.Rename("host", "   ");
        Assert.Equal("Anabelle", rooms.GetRoomById(roomId)!.GetUser("host")!.Name);
        Assert.Null(rooms.Rename("nobody", "Bo"));
    }

    [Fact]
    public void The_room_limit_comes_from_settings()
    {
        var rooms = Service(maxRooms: 2);
        rooms.CreateRoom("a", null);
        rooms.CreateRoom("b", null);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("c", null));
    }

    [Fact]
    public void Rooms_to_practise_in_have_a_limit_of_their_own()
    {
        var rooms = Service(maxRooms: 2, maxPractice: 3);
        foreach (var learner in new[] { "l1", "l2", "l3" }) rooms.CreateRoom(learner, null, practice: true);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("l4", null, practice: true));
        rooms.CreateRoom("a", null);
        rooms.CreateRoom("b", null);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("c", null));

        rooms.RemoveUserIfInRoom("l1");
        rooms.CreateRoom("l4", null, practice: true);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("c", null));
    }

    [Fact]
    public void There_are_sixty_of_them_unless_it_is_set()
    {
        var rooms = Service(maxRooms: 1);
        for (var i = 0; i < 60; i++) rooms.CreateRoom("l" + i, null, practice: true);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("one more", null, practice: true));
    }

    [Fact]
    public void Who_finds_no_place_keeps_the_room_they_have()
    {
        var rooms = Service(maxRooms: 1, maxPractice: 1);
        var practice = rooms.CreateRoom("learner", null, practice: true);
        var played = rooms.CreateRoom("a", null);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("learner", null));
        Assert.Equal(practice, rooms.GetRoomByUserId("learner")!.Id);

        // Their own room closes as they leave it, so it is no reason to refuse another one; a guest's stays open
        var again = rooms.CreateRoom("a", null);
        Assert.NotEqual(played, again);
        Assert.Null(rooms.GetRoomById(played));
        rooms.JoinRoom(again, "guest", null);
        Assert.Throws<Card_Game_Engine.Exceptions.MaxRoomsReachedException>(() => rooms.CreateRoom("guest", null));
        Assert.Equal(again, rooms.GetRoomByUserId("guest")!.Id);
    }

    [Fact]
    public void Player_ids_come_from_the_secret_and_reject_malformed_ones()
    {
        var a = PlayerIdentity.FromSecret("0123456789abcdef0123456789abcdef");
        Assert.NotNull(a);
        Assert.Equal(a, PlayerIdentity.FromSecret("0123456789abcdef0123456789abcdef"));
        Assert.NotEqual(a, PlayerIdentity.FromSecret("0123456789abcdef0123456789abcdee"));
        Assert.DoesNotContain("0123456789abcdef", a);
        Assert.Null(PlayerIdentity.FromSecret("short"));
        Assert.Null(PlayerIdentity.FromSecret("bad id with spaces and more chars"));
        Assert.Null(PlayerIdentity.FromSecret(null));
    }
}

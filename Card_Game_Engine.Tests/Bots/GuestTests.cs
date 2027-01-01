using System.Text.Json;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.63: a guest the app plays: a person among people to the room, and nobody to everybody outside of it.</summary>
public class GuestTests
{
    // Each player has a button of their own, which brings the top card to their place
    private const string Game = """
        {
          "name": "High Card", "width": 3, "height": 1, "startingPosition": 0, "modules": [],
          "players": [{"id": -1, "role": "Player 1"}, {"id": -2, "role": "Player 2"}],
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Mine", "visibleTo": [-1]}, {"id": -2, "name": "His", "visibleTo": [-2]}],
          "rules": [{"description": "His", "triggers": [{"id": -2, "parameters": []}], "rules": [],
                     "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "2"}]}]}]
        }
        """;

    private readonly RoomsService _rooms = new(new ConfigurationBuilder().Build());
    private readonly Room _room;
    private readonly AppGuest _sam;

    public GuestTests()
    {
        _room = _rooms.GetRoomById(_rooms.CreateRoom("host", "Hanna", practice: true))!;
        _room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(Game, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.Null(_room.LetGuestIn("Sam"));
        _sam = Assert.Single(_room.Guests);
    }

    [Fact]
    public void He_stands_until_the_host_seats_him_and_is_no_bot_to_anybody()
    {
        Assert.Null(_room.SeatOf(_sam));
        Assert.Contains(_room.GetRoomState().Participants, p => p.UserName == "Sam" && p.AssignedPlayer == null);

        Assert.True(_room.SeatGuest(_sam.Id, -2));

        Assert.Equal(-2, _room.SeatOf(_sam)!.Id);
        var state = _room.GetRoomState();
        Assert.Empty(state.BotPlayerIds);
        Assert.DoesNotContain(state.AvailablePlayers, p => p.Id == -2);
        Assert.Single(_room.Users); // (what lists of rooms, counts and limits go by)
        Assert.False(_room.SeatGuest("guest:nobody", -1));
    }

    [Fact]
    public void A_person_may_play_from_his_seat_and_he_has_it_again_after()
    {
        _room.SeatGuest(_sam.Id, -2);
        _room.AssignPlayerToUser("host", -2);
        Assert.Null(_room.SeatOf(_sam));

        _room.AssignPlayerToUser("host", -1);
        Assert.Equal(-2, _room.SeatOf(_sam)?.Id);
    }

    [Fact]
    public void He_does_what_he_is_told_and_only_with_buttons_of_his_own()
    {
        _room.SeatGuest(_sam.Id, -2);
        _room.Started = true;

        Assert.NotNull(BotService.DoAction(_room, -2, -1));
        Assert.Null(BotService.DoAction(_room, -2, -2));
        Assert.Single(_room.Grid[2].Cards);
    }

    [Fact]
    public void He_moves_a_card_by_hand_the_one_that_was_said_or_another()
    {
        _room.SeatGuest(_sam.Id, -2);
        Assert.NotNull(BotService.DoMove(_room, -2, 0, 1, null));
        _room.Started = true;
        _room.Grid[0].Take = CellTakeEnum.Any;

        Assert.Null(BotService.DoMove(_room, -2, 0, 1, new(2, 1)));
        Assert.Equal(2, Assert.Single(_room.Grid[1].Cards).FaceValue);
        Assert.Null(BotService.DoMove(_room, -2, 0, 1, new(13, 4)));
        Assert.Equal(1, _room.Grid[1].Cards[0].FaceValue);
        Assert.NotNull(BotService.DoMove(_room, -2, 0, 1, null));
        Assert.NotNull(BotService.DoMove(_room, -2, 0, 99, null));
    }

    [Fact]
    public void With_only_him_in_it_a_room_closes()
    {
        var id = _room.Id;
        _rooms.RemoveUserIfInRoom("host");
        Assert.True(_rooms.GetRoomById(id) is null or { Users.Count: 0 });
    }
}

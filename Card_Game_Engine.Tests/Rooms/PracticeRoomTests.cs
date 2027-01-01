using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Exceptions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services.Stats;
using Card_Game_Engine.Tests.Stats;

namespace Card_Game_Engine.Tests.Rooms;

/// <summary>v0.63: the tutorial's room: nobody but its owner comes in, and only there the app knows the cards.</summary>
public sealed class PracticeRoomTests : IDisposable
{
    // "Play" brings the top card to the player's place. The deck: ace to king of hearts, unless a rule shuffles it.
    private static string Game(string rules = "") => $$"""
        {
          "name": "High Card", "width": 3, "height": 1, "startingPosition": 0, "modules": [],
          "players": [{"id": -1, "role": "Player 1"}, {"id": -2, "role": "Player 2"}],
          "startingDeck": [{{string.Join(",", Enumerable.Range(1, 13).Select(n => $$"""{"value": {{n}}, "suit": 1}"""))}}],
          "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1]}, {"id": -2, "name": "Mix", "visibleTo": [-1]}],
          "rules": [{{rules}} {"description": "Play", "triggers": [{"id": -1, "parameters": []}], "rules": [],
                     "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}]}]
        }
        """;

    private static string Shuffles(int trigger) =>
        $$"""{"triggers": [{"id": {{trigger}}, "parameters": []}], "rules": [], "actions": [{"id": 3, "parameters": [{"id": 5, "value": "0"}]}]},""";

    private static readonly List<List<KnownCard>> Story = [[new(2, 1), new(3, 1)]];

    private readonly StatsBench _bench = new();

    public void Dispose() => _bench.Dispose();

    private async Task<Room> Practice(string rules = "")
    {
        await _bench.As("host").CreatePracticeRoom("Hanna");
        await _bench.As("host").CreateGame(StatsBench.Game(Game(rules)));
        return _bench.Rooms.GetRoomByUserId("host")!;
    }

    private Task Start() => _bench.As("host").InvokeExplicitTrigger((int)TriggerEnum.GameStart);

    private static int[] Top(Room room, int count) => room.Grid[0].Cards.Take(count).Select(c => c.FaceValue).ToArray();

    [Fact]
    public async Task Nobody_else_comes_in_and_a_friend_reads_why()
    {
        var room = await Practice();
        await _bench.As("host").LetGuestIn("Sam"); // (his place is no door for others)

        await _bench.As("friend").JoinRoom(room.Id, "Fred");

        Assert.Null(_bench.Rooms.GetRoomByUserId("friend"));
        Assert.Equal("host", Assert.Single(room.Users).Id);
        var alert = Assert.IsType<Alert>(_bench.Hub.All.Last(s => s.What is Alert).What);
        Assert.Contains("practice table with Sam", alert.Message);
        Assert.Equal(AlertTypeEnum.Info, alert.Type);
        Assert.Contains(_bench.Hub.All, s => s.What is "practice");
        Assert.Throws<PracticeRoomException>(() => _bench.Rooms.JoinRoom(room.Id, "friend", "Fred"));
    }

    [Fact]
    public async Task Its_owner_comes_back_and_a_friend_keeps_the_room_he_has()
    {
        var room = await Practice();
        _bench.Rooms.Connected("host");
        _bench.Rooms.Disconnected("host");
        Assert.Same(room, _bench.Rooms.Connected("host"));
        await _bench.As("host").JoinRoom(room.Id, "Hanna");
        Assert.Same(room, _bench.Rooms.GetRoomByUserId("host"));

        var own = _bench.Rooms.CreateRoom("friend", "Fred");
        await _bench.As("friend").JoinRoom(room.Id, "Fred");
        await _bench.As("friend").JoinRoom("no such room", "Fred");
        Assert.Equal(own, _bench.Rooms.GetRoomByUserId("friend")!.Id);
        _bench.Rooms.RemoveUserIfInRoom("friend");
        _bench.Rooms.RemoveUserIfInRoom("host");
    }

    [Fact]
    public async Task When_there_is_no_place_the_tutorial_is_told_why_and_says_it_itself()
    {
        for (var i = 0; i < 60; i++) Assert.Null(await _bench.As("learner " + i).CreatePracticeRoom(null));
        Assert.Equal("full", await _bench.As("host").CreatePracticeRoom("Hanna"));
        _bench.Switches.SwitchRooms(false);
        Assert.Equal("closed", await _bench.As("host").CreatePracticeRoom("Hanna"));
        Assert.Null(_bench.Rooms.GetRoomByUserId("host"));
        Assert.DoesNotContain(_bench.Hub.All, s => s.What is Alert);
    }

    [Fact]
    public async Task Who_learns_is_counted_apart_from_the_rooms_where_people_play()
    {
        await _bench.As("host").CreatePracticeRoom("Hanna");
        _bench.As("host").GameFrom(new GameOrigin("tutorial", null));
        await _bench.As("host").CreateGame(StatsBench.Game(Game()));
        await Start();
        Assert.Equal((0, 0, 1), (_bench.Counts.Moment().Rooms, _bench.Counts.Moment().Playing, _bench.Counts.Learning()));
        Assert.Empty(_bench.Counts.Rooms());

        await _bench.Table("other host");
        await _bench.As("other host").InvokeExplicitTrigger((int)TriggerEnum.GameStart);
        Assert.Equal((1, 1, 1), (_bench.Counts.Moment().Rooms, _bench.Counts.Moment().Playing, _bench.Counts.Learning()));
        Assert.Single(_bench.Counts.Rooms());
        await _bench.As("host").LeaveRoom();
        Assert.Equal((1, 0), (_bench.Counts.Moment().Rooms, _bench.Counts.Learning()));
        Assert.Equal(1, _bench.Stats.Read(d => d.RoomsMade(0, long.MaxValue)));
    }

    [Fact]
    public async Task Any_other_room_knows_no_cards_and_has_no_guests()
    {
        var room = await _bench.Table(game: Game());
        await _bench.As("host").KnowCards(Story);
        await _bench.As("host").LetGuestIn("Sam");
        await _bench.As("guest").KnowCards(Story);

        Assert.Equal([1, 2, 3], Top(room, 3));
        Assert.Empty(room.Guests);
        Assert.Contains(_bench.Hub.All, s => s.What is Alert { Message: "Only a practice table has known cards." });
    }

    [Fact]
    public async Task The_known_cards_lie_on_top_of_a_deck_nobody_shuffles_in_every_game()
    {
        var room = await Practice();
        await _bench.As("host").KnowCards(Story);
        Assert.Equal([2, 3, 1, 4], Top(room, 4));
        Assert.Equal(13, room.Grid[0].Cards.Count);

        await Start();
        await _bench.As("host").RestartGame();
        Assert.Equal([2, 3], Top(room, 2));

        await _bench.As("host").KnowCards([]); // the story is over: the deck as it comes
        await _bench.As("host").RestartGame();
        Assert.Equal([1, 2, 3, 4], Top(room, 4));
    }

    [Fact]
    public async Task They_lie_on_top_after_the_first_shuffle_and_the_next_one_is_real()
    {
        var room = await Practice(Shuffles((int)TriggerEnum.GameStart) + Shuffles(-2));
        await _bench.As("host").KnowCards(Story);
        for (var game = 0; game < 5; game++)
        {
            await _bench.As("host").RestartGame();
            Assert.Equal([2, 3], Top(room, 2));
        }

        var tops = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            room.RuleService.FireTriggerIfFound(-2);
            tops.Add(string.Join(",", Top(room, 3)));
        }

        Assert.True(tops.Count > 3, "the same cards again");
        Assert.Equal(13, room.Grid[0].Cards.Select(c => c.FaceValue).Distinct().Count());
    }

    [Fact]
    public async Task Each_shuffle_brings_the_next_round_until_they_are_all_played()
    {
        var room = await Practice(Shuffles((int)TriggerEnum.GameStart) + Shuffles(-2));
        await _bench.As("host").KnowCards([[new(5, 1), new(9, 1)], [new(13, 1), new(4, 1)], [new(7, 1)]]);
        for (var game = 0; game < 3; game++)
        {
            await _bench.As("host").RestartGame();
            Assert.Equal([5, 9], Top(room, 2));
            room.RuleService.FireTriggerIfFound(-2);
            Assert.Equal([13, 4], Top(room, 2));
            await _bench.As("host").KnowCards([[new(5, 1), new(9, 1)], [new(13, 1), new(4, 1)], [new(7, 1)]]); // (said again after a reload)
            room.RuleService.FireTriggerIfFound(-2);
            Assert.Equal([7], Top(room, 1));
        }

        var tops = new HashSet<int>();
        for (var i = 0; i < 20; i++)
        {
            room.RuleService.FireTriggerIfFound(-2);
            tops.Add(Top(room, 1)[0]);
        }

        Assert.True(tops.Count > 3, "the story is over, and the shuffles are still not real");
    }

    [Fact]
    public async Task A_deck_without_such_a_card_stays_as_it_is()
    {
        var room = await Practice();
        await _bench.As("host").KnowCards([[new(2, 4), new(99, 1), new(5, 1)]]);
        Assert.Equal([5, 1, 2], Top(room, 3));
    }
}

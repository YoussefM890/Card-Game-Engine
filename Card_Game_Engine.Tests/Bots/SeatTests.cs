using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Microsoft.Extensions.Configuration;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: seats: who may sit where, a player who leaves and comes back, a bot that plays on, and what rules hear of it.</summary>
public class SeatTests
{
    // Ready is each player's; when a seat changes hands everyone is "no" again, and Notes counts what happened
    // (left +1, back +10, bot +100) for the player of that seat. "Ask" asks both players.
    private const string InSync = """
        {
          "name": "Ready", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}, {"id": -3, "role": "West"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Ready", "type": 1, "scope": 1, "initialValue": "true"},
                        {"id": 2, "name": "Notes", "type": 0, "scope": 1, "initialValue": "0"},
                        {"id": 3, "name": "Bid", "type": 0, "scope": 1, "initialValue": "0", "min": 0, "max": 5}],
          "manualTriggers": [{"id": -1, "name": "Ask", "visibleTo": [-1, -2]}, {"id": -2, "name": "Stop", "visibleTo": [-1, -2]},
                             {"id": -3, "name": "Bid alone", "visibleTo": [-1, -2]}],
          "rules": [
            {"description": "Anything", "triggers": [{"id": 9, "parameters": []}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "false"}, {"id": 10, "value": "-1,-2,-3"}]}]},
            {"description": "Left", "triggers": [{"id": 9, "parameters": [{"id": 48, "value": "left"}]}], "rules": [],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}, {"id": 10, "value": "me"}]}]},
            {"description": "Back", "triggers": [{"id": 9, "parameters": [{"id": 48, "value": "back"}]}], "rules": [],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "10"}, {"id": 10, "value": "me"}]}]},
            {"description": "Bot", "triggers": [{"id": 9, "parameters": [{"id": 48, "value": "bot"}]}], "rules": [],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "100"}, {"id": 10, "value": "me"}]}]},
            {"description": "Ask", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 15, "parameters": [{"id": 12, "value": "3"}, {"id": 27, "value": "How many?"}, {"id": 29, "value": "every"}]}]},
            {"description": "Stop", "triggers": [{"id": -2, "parameters": []}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 47, "value": "nobody"}]}]},
            {"description": "Bid alone", "triggers": [{"id": -3, "parameters": []}], "rules": [],
             "actions": [{"id": 15, "parameters": [{"id": 12, "value": "3"}, {"id": 27, "value": "How many?"}, {"id": 16, "value": "me"}]},
                         {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1000"}, {"id": 10, "value": "me"}]}]}
          ]
        }
        """;

    private sealed class Table
    {
        public Table(string json = InSync, bool start = true)
        {
            Rooms = new RoomsService(new ConfigurationBuilder().Build());
            var id = Rooms.CreateRoom("host", "Hanna");
            Rooms.JoinRoom(id, "ann", "Ann");
            Rooms.JoinRoom(id, "bob", "Bob");
            Room = Rooms.GetRoomById(id)!;
            Room.LoadGame(System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
            Room.AssignPlayerToUser("host", -1);
            Room.AssignPlayerToUser("ann", -2);
            if (start) Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        }

        public RoomsService Rooms { get; }
        public Room Room { get; }

        public string Value(int variable, int player)
        {
            Room.RuleService.TellSeatChanges();
            return Room.VariableValues.Get(variable, player)!;
        }
    }

    [Fact]
    public void A_player_who_leaves_finds_the_seat_again_and_the_rules_hear_of_it()
    {
        var table = new Table();
        table.Rooms.RemoveUserIfInRoom("ann");
        Assert.Equal((-2, "Ann", false), Kept(table.Room));
        Assert.Equal("1", table.Value(2, -2));
        Assert.Equal("false", table.Value(1, -1)); // everyone is not ready again

        Assert.Null(table.Room.LetBotPlay(-2));
        Assert.Equal((-2, "Ann", true), Kept(table.Room));
        Assert.Equal("101", table.Value(2, -2));

        table.Rooms.JoinRoom(table.Room.Id, "ann", "Ann");
        Assert.Equal("South", table.Room.ComeBack("ann")!.Role);
        Assert.Null(table.Room.GetBot(-2));
        Assert.Equal(-2, table.Room.GetPlayerIdForUser("ann"));
        Assert.Empty(table.Room.Seats.All);
        Assert.Equal("111", table.Value(2, -2));
        Assert.Equal("0", table.Value(2, -1)); // me is the seat's player, nobody else
        Assert.Null(table.Room.ComeBack("ann"));

        static (int, string, bool) Kept(Room room) { var seat = Assert.Single(room.Seats.All); return (seat.PlayerId, seat.Name, seat.ByBot); }
    }

    [Fact]
    public void A_bot_can_play_on_for_someone_whose_connection_is_gone()
    {
        var table = new Table();
        table.Rooms.Connected("ann");
        Assert.NotNull(table.Room.GetUserIdForPlayer(-2));
        table.Rooms.Disconnected("ann");
        Assert.Null(table.Room.LetBotPlay(-2));
        Assert.Null(table.Room.GetUserIdForPlayer(-2));
        Assert.Equal("101", table.Value(2, -2));
        table.Rooms.Connected("ann");
        Assert.NotNull(table.Room.ComeBack("ann"));
        Assert.Null(table.Room.GetBot(-2));
    }

    [Fact]
    public void While_the_rules_wait_for_an_answer_the_news_waits_too_and_a_bot_answers_for_who_left()
    {
        var table = new Table();
        table.Room.BotLevel = "easy"; // answers at once (one that thinks takes its moment: BotThinkingTests)
        table.Room.RuleService.FireTriggerIfFound(-1, "host");
        Assert.NotNull(table.Room.RuleService.Asking);
        table.Room.LetBotPlay(-3);
        Assert.Null(table.Room.RuleService.Answer(-1, "2"));
        table.Rooms.RemoveUserIfInRoom("ann");
        Assert.Equal("0", table.Value(2, -2));
        table.Room.LetBotPlay(-2);
        table.Room.RuleService.AnswerBots();
        Assert.Null(table.Room.RuleService.Asking);
        Assert.Equal("101", table.Value(2, -2));
    }

    /// <summary>The rules wait for an answer while the seat changes hands: what comes after it still means the same player.</summary>
    [Fact]
    public void Me_stays_the_same_player_when_the_seat_changes_hands_in_the_middle_of_a_move()
    {
        var table = new Table();
        table.Room.RuleService.FireTriggerIfFound(-3, "ann");
        table.Rooms.RemoveUserIfInRoom("ann");
        table.Room.LetBotPlay(-2);
        Assert.Null(table.Room.RuleService.Answer(-2, "3"));
        Assert.Equal("1101", table.Value(2, -2)); // left, a bot plays on, and the thousand of the move

        table.Room.RuleService.FireTriggerIfFound(-3, table.Room.GetBot(-2)!.UserId);
        table.Rooms.JoinRoom(table.Room.Id, "ann", "Ann");
        Assert.NotNull(table.Room.ComeBack("ann"));
        Assert.Null(table.Room.RuleService.Answer(-2, "2"));
        Assert.Equal("2111", table.Value(2, -2));
        Assert.Equal("0", table.Value(2, -1));
    }

    [Fact]
    public void The_app_itself_tells_the_others_who_plays_a_seat_now()
    {
        var table = new Table();
        var room = table.Room;
        Assert.Null(room.Seats.NextNews()); // sitting down in the lobby is no news

        table.Rooms.RemoveUserIfInRoom("ann"); // (the table shows whom it waits for by itself)
        Assert.Null(room.Seats.NextNews());
        room.LetBotPlay(-2);
        Assert.Equal("A bot plays South until Ann is back.", News());
        table.Rooms.JoinRoom(room.Id, "ann", "Ann");
        room.ComeBack("ann");
        Assert.Equal("Ann is back and plays South again.", News());

        room.LetBotPlay(-3); // a seat that was free: nobody is waited for
        Assert.Null(room.Seats.NextNews());
        room.SeatsOpenByHost = true;
        Assert.Null(room.SitDown("bob", -3));
        Assert.Equal("Bob plays West now.", News());

        table.Rooms.RemoveUserIfInRoom("ann");
        room.LetBotPlay(-2);
        room.Restart(); // a new game: nothing old is told
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Null(room.Seats.NextNews());

        string News()
        {
            var news = room.Seats.NextNews()!;
            Assert.Null(room.Seats.NextNews());
            Assert.Equal(news.PlayerId == -2 ? "ann" : "bob", news.UserId); // they aren't told themselves
            return news.Text(room.GetPlayer(news.PlayerId)!.Role);
        }
    }

    /// <summary>What the trigger is for, in the sample game: who is back is asked, and gets as many new cards as they held.</summary>
    [Fact]
    public void In_Three_Crowns_who_is_back_may_take_new_cards()
    {
        var table = new Table(Simulation.SampleGameTests.Sample("v0.58-three-crowns.json"));
        var room = table.Room;
        var hand = room.Grid.Single(c => c.Label == "West hand");
        room.RuleService.TellSeatChanges();
        Assert.Equal(8, hand.Cards.Count);
        var before = hand.Cards.Select(c => c.Id).ToList();
        for (var time = 0; time < 2; time++)
        {
            table.Rooms.RemoveUserIfInRoom("ann");
            room.LetBotPlay(-2);
            table.Rooms.JoinRoom(room.Id, "ann", "Ann");
            Assert.NotNull(room.ComeBack("ann"));
            room.RuleService.TellSeatChanges();
            Assert.NotNull(room.RuleService.Asking);
            Assert.Null(room.RuleService.Answer(-2, time == 0 ? "false" : "true"));
            Assert.Null(room.RuleService.Asking);
            Assert.Equal(8, hand.Cards.Count);
            Assert.Equal(time == 0, before.SequenceEqual(hand.Cards.Select(c => c.Id)));
            Assert.Equal(52, room.Grid.Sum(c => c.Cards.Count));
        }
    }

    [Fact]
    public void Leaving_the_lobby_or_a_game_that_is_over_keeps_no_seat()
    {
        var lobby = new Table(start: false);
        lobby.Rooms.RemoveUserIfInRoom("ann");
        Assert.Empty(lobby.Room.Seats.All);

        var over = new Table();
        over.Room.RuleService.FireTriggerIfFound(-2, "host");
        over.Rooms.RemoveUserIfInRoom("ann");
        Assert.Empty(over.Room.Seats.All);
    }

    [Fact]
    public void People_choose_their_seat_only_when_the_game_or_the_host_says_so()
    {
        var room = new Table(start: false).Room;
        Assert.Contains("host seats", room.SitDown("bob", -3));
        room.SeatsOpenByHost = true;
        Assert.Contains("Ann is playing South", room.SitDown("bob", -2));
        Assert.Null(room.SitDown("bob", -3));
        Assert.Equal(-3, room.GetPlayerIdForUser("bob"));

        var open = new Table(InSync.Replace("\"width\"", "\"playersChooseSeats\": true, \"width\""), start: false).Room;
        Assert.True(open.SeatsOpen);
        open.LetBotPlay(-3);
        Assert.Null(open.SitDown("bob", -3)); // a bot's seat: the bot goes
        Assert.Null(open.GetBot(-3));
        open.SeatsOpenByHost = false; // the host has the last word
        Assert.NotNull(open.SitDown("ann", -3));
    }

    [Fact]
    public void During_a_game_a_newcomer_takes_a_bots_seat_but_nobody_changes_seats()
    {
        var room = new Table().Room;
        room.SeatsOpenByHost = true;
        room.LetBotPlay(-3);
        Assert.Contains("can't be changed", room.SitDown("ann", -3));
        Assert.Null(room.SitDown("bob", -3));
        Assert.Null(room.GetBot(-3));
    }

    [Fact]
    public void A_new_game_forgets_empty_seats_and_keeps_the_ones_a_bot_plays_on()
    {
        var table = new Table();
        table.Rooms.RemoveUserIfInRoom("ann");
        table.Room.Restart();
        Assert.Empty(table.Room.Seats.All);
        Assert.Equal("0", table.Value(2, -2));

        var other = new Table();
        other.Rooms.RemoveUserIfInRoom("ann");
        other.Room.LetBotPlay(-2);
        other.Room.Restart();
        other.Rooms.JoinRoom(other.Room.Id, "ann", "Ann");
        Assert.NotNull(other.Room.ComeBack("ann"));
    }
}

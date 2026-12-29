using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Running;

/// <summary>
/// v0.61: what the game said is taken back with the move that said it. The banner at the top of the table is what it was
/// before, for every player and everyone who joins or reloads later; a message of a moment never comes again.
/// </summary>
public class UndoMessagesTests
{
    private static string Say(string style, string text, string more = "") =>
        $$"""{"id": 10, "parameters": [{"id": 9, "value": "{{text}}"}, {"id": 19, "value": "{{style}}"}{{more}}]}""";

    private static string Button(int id, params string[] actions) =>
        $$"""{"description": "Button {{-id}}", "triggers": [{"id": {{id}}, "parameters": []}], "actions": [{{string.Join(", ", actions)}}], "rules": []}""";

    private const string Add = """{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "3"}]}""";
    private const string OnlyNorth = """, {"id": 10, "value": "-2"}""";

    private static readonly string Game = $$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"], "allowUndo": true,
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Heap", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 2, "name": "Colour", "type": 2, "scope": 0, "initialValue": "1", "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}]}],
          "startingDeck": [{"value": 5, "suit": 1}],
          "manualTriggers": [{{string.Join(", ", new[] { "Throw", "Whisper", "Clear", "Toast", "Ask", "Twice", "Forever" }.Select((name, i) => $$"""{"id": {{-1 - i}}, "name": "{{name}}", "visibleTo": [-1, -2]}"""))}}],
          "rules": [
            {{Button(-1, Add, Say("1", "Heap {game.Heap}"))}},
            {{Button(-2, Say("1", "Only you, North", OnlyNorth))}},
            {{Button(-3, Say("1", ""))}},
            {{Button(-4, Add, Say("0", "Plus 3"))}},
            {{Button(-5, Say("1", "South picks"), """{"id": 15, "parameters": [{"id": 12, "value": "2"}, {"id": 16, "value": "South"}, {"id": 27, "value": "Which colour?"}]}""", Say("1", "It is {game.Colour}"))}},
            {{Button(-6, Say("1", "First"), Add, Say("1", "Then"))}},
            {"description": "Loop", "triggers": [{"id": -7, "parameters": []}], "actions": [{{Add}}], "rules": []},
            {"description": "Goes on", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Heap > 0 and game.Heap % 3 = 1"}]}], "actions": [{{Add}}], "rules": []}
          ]
        }
        """;

    private static Room Started()
    {
        var game = new TestGame(Game);
        game.Room.RuleService.FireTriggerIfFound(0);
        return game.Room;
    }

    private static void Press(Room room, int button, string user = "host") => room.RuleService.FireTriggerIfFound(button, user);

    /// <summary>What stands at the top for South, North and somebody who only watches ("": it was cleared, "-": nothing ever did).</summary>
    private static (string, string, string) Top(Room room)
    {
        string For(int? viewer) => room.Said.StandsFor(viewer)?.Text ?? "-";
        return (For(-1), For(-2), For(null));
    }

    private static void Undo(Room room) => Assert.Null(room.Undo("host"));

    [Fact]
    public void The_banner_of_the_move_before_stands_again()
    {
        var room = Started();
        Assert.Equal(("-", "-", "-"), Top(room));
        Press(room, -1);
        Press(room, -1);
        Assert.Equal(("Heap 6", "Heap 6", "Heap 6"), Top(room));
        Undo(room);
        Assert.Equal(("Heap 3", "Heap 3", "Heap 3"), Top(room));
        Undo(room);
        Assert.Equal(("-", "-", "-"), Top(room));
        Press(room, -1);
        Assert.Equal(("Heap 3", "Heap 3", "Heap 3"), Top(room));
    }

    [Fact]
    public void A_banner_that_was_cleared_stands_again()
    {
        var room = Started();
        Press(room, -1);
        Press(room, -3);
        Assert.Equal(("", "", ""), Top(room));
        Undo(room);
        Assert.Equal(("Heap 3", "Heap 3", "Heap 3"), Top(room));
    }

    [Fact]
    public void A_banner_for_one_player_goes_and_comes_back_for_that_player_only()
    {
        var room = Started();
        Press(room, -1);
        Press(room, -2);
        Assert.Equal(("Heap 3", "Only you, North", "Heap 3"), Top(room));
        Press(room, -1);
        Assert.Equal(("Heap 6", "Heap 6", "Heap 6"), Top(room));
        Undo(room);
        Assert.Equal(("Heap 3", "Only you, North", "Heap 3"), Top(room));
        Undo(room);
        Assert.Equal(("Heap 3", "Heap 3", "Heap 3"), Top(room));
    }

    /// <summary>Everybody's table says it, so also the one sent to somebody who joins, reloads or takes another seat.</summary>
    [Fact]
    public void The_table_that_is_sent_says_what_stands_there()
    {
        var room = Started();
        Press(room, -1);
        Press(room, -2);
        Assert.Equal("Only you, North", GameBroadcaster.Build(room, SeatUser.IdFor(-2)).Banner!.Text);
        Assert.Equal("Heap 3", GameBroadcaster.Build(room, SeatUser.IdFor(-1)).Banner!.Text);
        Assert.Equal("Heap 3", GameBroadcaster.Build(room, "nobody").Banner!.Text);
        Undo(room);
        Assert.Equal("Heap 3", GameBroadcaster.Build(room, SeatUser.IdFor(-2)).Banner!.Text);
        Undo(room);
        Assert.Null(GameBroadcaster.Build(room, SeatUser.IdFor(-2)).Banner);
        Assert.Equal(0, GameBroadcaster.Build(room, "nobody").Said);
    }

    /// <summary>The page drops what has a higher number than the last message that counts; a number is never given twice.</summary>
    [Fact]
    public void A_message_of_a_moment_is_taken_back_and_never_sent_again()
    {
        var room = Started();
        Press(room, -4);
        var toast = Assert.Single(room.PendingMessages);
        room.PendingMessages.Clear(); // (it was sent)
        Press(room, -1);
        room.PendingMessages.Clear();
        Undo(room);
        Assert.Equal((toast.Number, 0), (room.Said.Last, room.PendingMessages.Count));
        Undo(room);
        Assert.True(toast.Number > room.Said.Last);
        Assert.Empty(room.PendingMessages);
        Press(room, -4);
        Assert.True(Assert.Single(room.PendingMessages).Number > toast.Number + 1);
        Assert.Equal(room.PendingMessages[0].Number, room.Said.Last);
    }

    [Fact]
    public void What_was_not_sent_yet_is_never_sent()
    {
        var room = Started();
        Press(room, -4);
        Press(room, -1);
        Undo(room);
        Assert.Equal("Plus 3", Assert.Single(room.PendingMessages).Text);
    }

    [Fact]
    public void Undo_while_a_question_is_open_takes_the_question_and_its_banner_back()
    {
        var room = Started();
        Press(room, -1);
        Press(room, -5);
        Assert.Equal((true, ("South picks", "South picks", "South picks")), (room.IsAsking, Top(room)));
        Undo(room);
        Assert.Equal((false, ("Heap 3", "Heap 3", "Heap 3")), (room.IsAsking, Top(room)));

        Press(room, -5);
        Assert.Null(room.RuleService.Answer(-1, "Blue"));
        Assert.Equal(("It is Blue", "It is Blue", "It is Blue"), Top(room));
        Undo(room);
        Assert.Equal((false, ("Heap 3", "Heap 3", "Heap 3")), (room.IsAsking, Top(room)));
    }

    [Fact]
    public void The_debugger_goes_back_banner_by_banner()
    {
        var room = Started();
        room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
        Press(room, -6);
        for (var i = 0; i < 3; i++) room.RuleService.Step();
        Assert.Equal("Then", Top(room).Item1);
        room.Debugger.TakeLast()!.Restore(room);
        Assert.Equal("First", Top(room).Item1);
    }

    /// <summary>A message of the app itself (a chain of rules was stopped) goes back like the game's own.</summary>
    [Fact]
    public void The_message_that_the_rules_were_stopped_goes_with_the_move()
    {
        var game = new TestGame(Game.Replace("game.Heap > 0 and game.Heap % 3 = 1", "game.Heap > 0").Replace("\"id\": 8, \"parameters\": [", "\"id\": 8, \"parameters\": [{\"id\": 11, \"value\": \"1\"}, "));
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game.Room, -7);
        Assert.StartsWith("The rules ran more than", Top(game.Room).Item1);
        Undo(game.Room);
        Assert.Equal(("-", "0"), (Top(game.Room).Item1, game.Shown("Heap")));
    }

    [Fact]
    public void Another_game_starts_with_nothing_said()
    {
        var room = Started();
        Press(room, -1);
        room.Restart();
        Assert.Equal(("-", "-", "-"), Top(room));
        Press(room, -1);
        Assert.Equal("Heap 3", Top(room).Item2);
    }

    [Fact]
    public void Pretend_games_say_nothing_and_leave_the_table_alone()
    {
        var room = Started();
        Press(room, -1);
        var pretend = room.Pretend(new Random(1));
        GameState.Capture(room).Restore(pretend);
        Press(pretend, -1);
        Assert.Equal(("Heap 3", 1, 0), (Top(room).Item1, room.PendingMessages.Count, pretend.PendingMessages.Count));
    }
}

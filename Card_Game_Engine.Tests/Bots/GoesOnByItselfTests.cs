using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>
/// v0.61: Hard, where nothing is hidden, in a game that goes on by itself (a short timer that starts itself again): the timer
/// ends in its pretend games too, also while somebody could still do something, and what a timer can take away is never sure.
/// </summary>
public class GoesOnByItselfTests
{
    private static string If(string when, string steps) =>
        $$"""{"rule": {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "{{when}}"}, {"id": 11, "value": "1"}]}], "actions": [{{steps}}]} }""";

    private static string Set(int variable, string value) => $$"""{"id": 6, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}]}""";

    private static string Wins(string who) => $$"""{"id": 12, "parameters": [{"id": 45, "value": "{{who}}"}]}""";

    private const string StartStep = """{"id": 30, "parameters": [{"id": 70, "value": "1"}]}""";

    /// <summary>North has the buttons One, Two and Three; every 0.3 seconds a step of the game runs.</summary>
    private static Room Game(string step, params (string When, string Does)[] buttons)
    {
        var json = $$"""
            {
              "name": "Beat", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"], "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
              "startingDeck": [{"value": 1, "suit": 1}],
              "variables": [{"id": 1, "name": "Steps", "type": 0, "scope": 0, "initialValue": "0"},
                            {"id": 2, "name": "Way", "type": 0, "scope": 0, "initialValue": "0"}],
              "timers": [{"id": 1, "name": "Step", "time": "0.3", "place": "hidden"}],
              "manualTriggers": [{{string.Join(", ", buttons.Select((b, i) => $$"""{"id": {{-1 - i}}, "name": "Button {{i + 1}}", "visibleTo": [-1], "availableWhen": "{{b.When}}"}"""))}}],
              "rules": [
                {"description": "Start", "triggers": [{"id": 0, "parameters": []}], "rules": [], "actions": [{{StartStep}}]},
                {"description": "Step", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [], "actions": [{{Set(1, "game.Steps + 1")}}, {{step}}, {{StartStep}}]},
                {{string.Join(", ", buttons.Select((b, i) => $$"""{"description": "Button {{i + 1}}", "triggers": [{"id": {{-1 - i}}, "parameters": []}], "rules": [], "actions": [{{b.Does}}]}"""))}}
              ]
            }
            """;
        var room = new TestGame(json).Room;
        room.Random = new Random(1);
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return room;
    }

    private static string Chosen(Room room, int seed)
    {
        var judge = Judge.Practise(room, null, null, TimeSpan.Zero, new Random(1), default);
        var thought = Thinker.Think(room, GameState.Capture(room), -1, judge, new ThinkingBudget(TimeSpan.FromMinutes(5), 60, 1), new Random(seed), default);
        Assert.Equal(2, thought.Options.Count);
        return room.ManualTriggers.First(b => b.Id == thought.Choice!.Intention!.ButtonId).Name;
    }

    /// <summary>North could go on choosing for ever; what was chosen shows only when the steps have run.</summary>
    [Fact]
    public void The_game_goes_on_while_somebody_could_still_act()
    {
        var step = If("game.Steps >= 3 and game.Way = 1", Wins("North")) + ", " + If("game.Steps >= 3 and game.Way = 2", Wins("South"));
        for (var seed = 0; seed < 8; seed++)
        {
            Assert.Equal("Button 1", Chosen(Game(step, ("yes", Set(2, "1")), ("yes", Set(2, "2"))), seed));
            Assert.Equal("Button 2", Chosen(Game(step, ("yes", Set(2, "2")), ("yes", Set(2, "1"))), seed));
        }
    }

    /// <summary>
    /// The first button opens a win with the next press, and the step that nearly always comes before it loses the game. The second
    /// wins every other time. Only without the step would the first be a sure win.
    /// </summary>
    [Fact]
    public void What_a_timer_can_take_away_is_never_sure()
    {
        var step = If("game.Way = 1", Wins("South")) + ", " + If("game.Way = 2", If("game.Steps = 1", Wins("North")) + ", " + If("game.Steps = 2", Wins("South")));
        for (var seed = 0; seed < 8; seed++)
            Assert.Equal("Button 2", Chosen(Game(step, ("game.Way = 0", Set(2, "1")), ("game.Way = 0", Set(2, "2") + ", " + Set(1, "random(0, 1)")), ("game.Way = 1", Wins("North"))), seed));
    }
}

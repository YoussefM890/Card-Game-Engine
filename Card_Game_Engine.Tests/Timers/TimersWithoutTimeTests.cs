using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: Simulate and pretend games, where no time passes by itself.</summary>
public class TimersWithoutTimeTests
{
    // Each player has 10 seconds to press Play (a point); too slow: the turn passes without one. After 20 turns it ends.
    internal const string Game = """
        {
          "name": "Quick", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "North"},
                        {"id": 2, "name": "Turns", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 3, "name": "Slow", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 4, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "timers": [{"id": 1, "name": "Turn_Clock", "time": 10}, {"id": 2, "name": "Night", "time": 3}],
          "manualTriggers": [{"id": -1, "name": "Play", "visibleTo": [-1, -2], "availableWhen": "game.Turn = me"}],
          "rules": [
            {"description": "Start", "triggers": [{"id": 0, "parameters": []}], "rules": [],
             "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 16, "value": "game.Turn"}]}]},
            {"description": "Play", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "me.Score + 1"}, {"id": 16, "value": "me"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "game.Turn.next"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Turns + 1"}]},
                         {"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 16, "value": "game.Turn"}]}]},
            {"description": "Too slow", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "me.next"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "game.Slow + 1"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Turns + 1"}]},
                         {"id": 30, "parameters": [{"id": 70, "value": "1"}, {"id": 16, "value": "game.Turn"}]}]},
            {"description": "Over", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Turns >= 20"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 45, "value": "game.players.where(p => p.Score = game.players.Score.max)"}]}]}
          ],
          "tests": [{"name": "Slow", "kind": 4, "formula": "game.Slow"}, {"name": "All counted", "kind": 0, "formula": "game.players.Score.sum + game.Slow = game.Turns"}]
        }
        """;

    private static CreateGame Read(string json) => JsonSerializer.Deserialize<CreateGame>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static bool Slow(RuleStat rule) => rule.Description == "Too slow" && rule.Fired > 0;

    [Fact]
    public void Simulate_plays_being_too_slow_too()
    {
        var report = Simulator.Run(Read(Game), new SimulationOptions(60, 200, 60, Seed: 3));
        Assert.Equal(60, report.Finished);
        Assert.Contains(report.Rules, r => Slow(r));
        Assert.Contains(report.Rules, r => r.Description == "Play" && r.Fired > 500);
        var quick = Simulator.Run(Read(Game), new SimulationOptions(60, 200, 60, Seed: 3, TimeRunsOut: false));
        Assert.Equal(60, quick.Finished);
        Assert.DoesNotContain(quick.Rules, r => Slow(r));
    }

    /// <summary>
    /// Bots that think leave a question open between two moves: a clock that ends meanwhile is told after the answer. Here only
    /// its rule lets the game go on (no button until then).
    /// </summary>
    [Fact]
    public void A_clock_that_ends_during_a_question_is_told_after_the_answer()
    {
        var json = JsonNode.Parse(Game)!.AsObject();
        json["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 5, "name": "Pick", "type": 0, "scope": 0, "initialValue": "1", "min": 1, "max": 3}"""));
        json["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 6, "name": "Locked", "type": 0, "scope": 0, "initialValue": "0"}"""));
        json["manualTriggers"]![0]!["availableWhen"] = "game.Turn = me and game.Locked = 0";
        JsonNode Lock(int value) => JsonNode.Parse($$"""{"id": 6, "parameters": [{"id": 12, "value": "6"}, {"id": 9, "value": "{{value}}"}]}""")!;
        json["rules"]![2]!["actions"]!.AsArray().Add(Lock(0));
        var play = json["rules"]![1]!["actions"]!.AsArray();
        play.Add(Lock(1));
        play.Add(JsonNode.Parse("""{"id": 15, "parameters": [{"id": 12, "value": "5"}, {"id": 27, "value": "Which?"}, {"id": 16, "value": "game.Turn"}]}"""));
        var report = Simulator.Run(Read(json.ToJsonString()), new SimulationOptions(12, 200, 60, Seed: 3, Bots: "medium"));
        Assert.Equal(12, report.Finished);
        Assert.Contains(report.Rules, r => Slow(r));
    }

    /// <summary>The same, step by step: what is over and not told comes before the next end.</summary>
    [Fact]
    public void An_end_that_waited_is_told_before_the_next_one()
    {
        var wall = new TimerTests.Wall();
        var game = new TestGame(Game, () => wall.Now);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Room.Timers.Time.Go(wall.Now);
        wall.Pass(11);
        game.Room.Timers.MarkOver(0);
        Assert.Null(game.Room.Timers.Next);
        Assert.True(game.Room.RuleService.EndNextTimer());
        Assert.Equal(("South", "1"), (game.Shown("Turn"), game.Shown("Slow")));
    }

    [Fact]
    public void A_seed_plays_the_same_games_with_timers()
    {
        string Once() => JsonSerializer.Serialize(Simulator.Run(Read(Game), new SimulationOptions(30, 200, 60, Seed: 7)) is var report ? new { report.Moves, report.Actions, report.Variables, report.Endings } : null);
        Assert.Equal(Once(), Once());
    }

    [Fact]
    public void Nobody_can_do_anything_until_the_timer_ends()
    {
        // Night falls: no button for anybody until the timer Night ends
        var json = JsonNode.Parse(Game)!.AsObject();
        json["manualTriggers"]![0]!["availableWhen"] = "game.Turn = me and not game.Night.running";
        var start = json["rules"]![1]!["actions"]!.AsArray();
        start.Add(JsonNode.Parse("""{"id": 30, "parameters": [{"id": 70, "value": "2"}]}"""));
        var report = Simulator.Run(Read(json.ToJsonString()), new SimulationOptions(20, 200, 60, Seed: 3, TimeRunsOut: false));
        Assert.Equal(20, report.Finished);
    }

    [Fact]
    public void A_pretend_game_goes_on_past_a_timer_and_leaves_the_real_one_alone()
    {
        var json = JsonNode.Parse(Game)!.AsObject();
        json["manualTriggers"]![0]!["availableWhen"] = "game.Turn = me and not game.Night.running";
        json["rules"]![1]!["actions"]!.AsArray().Add(JsonNode.Parse("""{"id": 30, "parameters": [{"id": 70, "value": "2"}]}"""));
        var wall = new TimerTests.Wall();
        var game = new TestGame(json.ToJsonString(), () => wall.Now);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Room.Timers.Time.Go(wall.Now);
        wall.Pass(4);
        var pretend = new PretendGame(game.Room, new Random(1));
        Card_Game_Engine.Engine.Running.GameState.Capture(game.Room).Restore(pretend.Room);
        pretend.Play(-2, 200, CancellationToken.None);
        Assert.True(pretend.Room.Ended);
        Assert.False(game.Room.Ended);
        Assert.Equal(6000, game.Room.Timers.Of(1, null)!.LeftAt(game.Room.Timers.Time.Now));
    }
}

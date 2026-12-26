using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Tests.Effects;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>"Choose one of these cards" (v0.59) with a time limit (v0.60).</summary>
public class TimedCardChoiceTests
{
    // The button asks seat 1 for a card of cell 1 (two cards), lays it on the table (2) and counts that the rule went on.
    private static string Game(string cards = "1", params (P, string)[] more)
    {
        var game = (JsonObject)JsonNode.Parse(EffectTests.Small)!;
        game["timers"] = JsonNode.Parse("""[{"id": 1, "name": "Think", "time": 10}, {"id": 2, "name": "Own", "time": 10, "each": true}]""");
        game["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 9, "name": "After", "scope": 0, "type": 0, "initialValue": "0"}"""));
        game["manualTriggers"] = JsonNode.Parse("""[{"id": -1, "name": "Choose"}]""");
        game["startingPosition"] = 1;
        JsonObject Do(ActionEnum action, params (P Id, string Value)[] settings) => new()
        {
            ["id"] = (int)action, ["parameters"] = new JsonArray(settings.Select(s => (JsonNode)new JsonObject { ["id"] = (int)s.Id, ["value"] = s.Value }).ToArray()),
        };
        var limit = more.Any(m => m.Item1 == P.TimeLimit) ? more : more.Append((P.TimeLimit, "1"));
        game["rules"] = new JsonArray(new JsonObject
        {
            ["name"] = "choose", ["description"] = "Choose", ["triggers"] = new JsonArray(new JsonObject { ["id"] = -1, ["parameters"] = new JsonArray() }), ["rules"] = new JsonArray(),
            ["actions"] = new JsonArray(
                Do(ActionEnum.Ask, new[] { (P.Variable, "4"), (P.Cards, cards), (P.Player, "Seat 1") }.Concat(limit).ToArray()),
                Do(ActionEnum.MoveCard, (P.FromPosition, "game.Attacker"), (P.ToPosition, "2")),
                Do(ActionEnum.ChangeVariable, (P.Variable, "9"), (P.Value, "1"))),
        });
        return game.ToJsonString();
    }

    private static (TestGame Game, TimerTests.Wall Wall, List<int> Cards) Asked(params (P, string)[] more)
    {
        var (game, wall) = TimerTests.Started(Game("1", more));
        var cards = game.Room.Grid[1].Cards.Select(c => c.Id).ToList();
        TimerTests.Press(game, -1);
        Assert.True(game.Room.IsAsking);
        return (game, wall, cards);
    }

    private static List<int> OnTable(TestGame game) => game.Room.Grid[2].Cards.Select(c => c.Id).ToList();

    [Fact]
    public void When_the_time_is_over_the_default_card_counts_and_the_rule_goes_on()
    {
        var (game, wall, cards) = Asked();
        TimerTests.Pass(game, wall, 9);
        Assert.True(game.Room.IsAsking);
        TimerTests.Pass(game, wall, 1);
        Assert.Equal((false, "1"), (game.Room.IsAsking, game.Shown("After")));
        Assert.Equal(new[] { cards[0] }, OnTable(game));
        Assert.Empty(game.Room.Timers.All);

        // (the default is a formula: here the card the variable held before)
        (game, wall) = TimerTests.Started(Game("1", (P.Default, "game.Attacker")));
        cards = game.Room.Grid[1].Cards.Select(c => c.Id).ToList();
        game.Room.VariableValues.Set(4, VariableStore.GameOwner, CardLists.Store(new[] { new Card_Game_Engine.Engine.Picks.PickedCard(cards[^1], 1) }));
        TimerTests.Press(game, -1);
        TimerTests.Pass(game, wall, 10);
        Assert.Equal(new[] { cards[^1] }, OnTable(game));

        // a time of their own, which only the asked player has
        (game, wall, cards) = Asked((P.TimeLimit, "Own"));
        Assert.Equal(-1, Assert.Single(game.Room.Timers.All).Owner);
        TimerTests.Pass(game, wall, 10);
        Assert.Equal(new[] { cards[0] }, OnTable(game));
    }

    [Fact]
    public void A_tap_just_before_the_end_counts_and_one_for_the_question_before_does_not()
    {
        var (game, wall, cards) = Asked();
        var number = game.Room.RuleService.Asking!.Number;
        wall.Pass(10.5);
        game.Room.RuleService.EndTimers(750); // the tap may still be on its way
        Assert.True(game.Room.IsAsking);
        Assert.Null(game.Room.RuleService.Answer(-1, "2", number));
        Assert.Equal(new[] { cards[1] }, OnTable(game));
        Assert.Empty(game.Room.Timers.All);

        TimerTests.Press(game, -1);
        Assert.Null(game.Room.RuleService.Answer(-1, "2", number));
        Assert.True(game.Room.IsAsking);
    }

    [Fact]
    public void Without_its_default_card_the_first_that_still_lies_there_counts()
    {
        var (game, wall, cards) = Asked();
        game.Room.Grid[1].Cards.RemoveAt(0);
        TimerTests.Pass(game, wall, 10);
        Assert.Equal(new[] { cards[1] }, OnTable(game));

        (game, wall, _) = Asked();
        game.Room.Grid[1].Cards.Clear();
        TimerTests.Pass(game, wall, 10);
        Assert.Equal((false, "1", ""), (game.Room.IsAsking, game.Shown("After"), game.Room.VariableValues.Get(4, VariableStore.GameOwner)));
        Assert.Empty(OnTable(game));
    }

    [Fact]
    public void Its_time_stands_while_nobody_plays_the_seat_and_a_bot_that_takes_it_answers()
    {
        var (game, wall, cards) = Asked();
        game.Room.AddUser(new User("host", true, "Host"));
        Card_Game_Engine.Services.RoomClocks.Pace(game.Room, new[] { -1 });
        TimerTests.Pass(game, wall, 60);
        Assert.True(game.Room.IsAsking);

        // it answers, and the limit is gone with the question
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.RuleService.AnswerBots();
        Assert.Equal(new[] { cards[0] }, OnTable(game));
        Assert.Empty(game.Room.Timers.All);
    }

    [Fact]
    public void A_pretend_game_lets_the_time_end_and_leaves_the_real_question_open()
    {
        var (game, wall, cards) = Asked();
        wall.Pass(4);
        var pretend = new PretendGame(game.Room, new Random(1));
        GameState.Capture(game.Room).Restore(pretend.Room);
        Assert.True(pretend.Room.RuleService.EndNextTimer());
        Assert.False(pretend.Room.IsAsking);
        Assert.Equal(new[] { cards[0] }, pretend.Room.Grid[2].Cards.Select(c => c.Id));
        Assert.True(game.Room.IsAsking);
        Assert.Equal(6000, game.Room.Timers.Of(1, null)!.LeftAt(game.Room.Timers.Time.Now));
        Assert.Empty(OnTable(game));
    }

    [Fact]
    public void Simulate_plays_it_with_and_without_the_time_running_out()
    {
        var json = (JsonObject)JsonNode.Parse(Game())!;
        json["rules"]!.AsArray().Add(JsonNode.Parse("""
            {"name": "over", "description": "Over", "triggers": [{"id": 1, "parameters": [{"id": 1, "value": "count(from(1)) = 0"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 18, "value": "Done"}]}]}
            """));
        var game = json.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var runsOut in new[] { true, false })
        {
            var report = Simulator.Run(game, new SimulationOptions(30, 200, 60, VaryOptions: true, Seed: 5, TimeRunsOut: runsOut));
            Assert.Empty(report.Problems);
            Assert.Equal(30, report.Finished);
        }
    }

    [Fact]
    public void The_code_form_keeps_its_time_limit()
    {
        var code = CodeWriter.Write(Game("1, 0"));
        Assert.Contains("timer=game.Think", code);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems) + code);
        var back = read.Game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray().ToDictionary(p => (int)p!["id"]!, p => $"{p!["value"]}");
        Assert.Equal(("1,0", "1"), (back[(int)P.Cards].Replace(" ", ""), back[(int)P.TimeLimit]));
        Assert.Equal(code, CodeWriter.Write(read.Game));
    }
}

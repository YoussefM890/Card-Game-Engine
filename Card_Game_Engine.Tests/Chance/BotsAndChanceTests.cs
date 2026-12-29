using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using static Card_Game_Engine.Tests.Chance.ChanceGame;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Chance;

/// <summary>
/// v0.61: bots and random(1, 6). A bot doesn't know what will come: it tries each thing many times, each time with chance of its
/// own, and takes what is best on average, never what one lucky throw made look best.
/// </summary>
public class BotsAndChanceTests
{
    /// <summary>
    /// Two buttons that change my Luck: a sure number and what a formula gives. A turn game (Turn goes to the other one) or
    /// one in which everybody plays at once; after two presses whoever has 4 or more wins.
    /// </summary>
    private static string Choice(string one, string other, bool turns)
    {
        string Rule(int button, string value) => $$"""
            {"description": "Take {{button}}", "triggers": [{"id": {{button}}, "parameters": []}], "rules": [], "actions": [
              {{Step(ActionEnum.ChangeVariable, (P.Variable, "2"), (P.Players, "me"), (P.Value, value))}},
              {{Step(ActionEnum.ChangeVariable, (P.Variable, "1"), (P.Value, "1"))}}
              {{(turns ? "," + Set(3, "me.next") : "")}}]}
            """;
        const string over = """
            {"description": "Over", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Roll = 2"}]}], "rules": [], "actions": [
              {"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 45, "value": "game.players.where(p => p.Luck >= 4)"}]}]}
            """;
        return Json(rules: string.Join(", ", Rule(-3, one), Rule(-4, other), over), more: "\"botGoal\": \"me.Luck\"")
            .Replace("""{"id": 3, "name": "Who", "type": 3, "scope": 0}""", """{"id": 3, "name": "Who", "type": 3, "scope": 0, "initialValue": "-1"}""")
            .Replace("""{"id": -1, "name": "Go", "visibleTo": [-1, -2]}, {"id": -2, "name": "Other", "visibleTo": [-1, -2]}""",
                string.Join(", ", new[] { (-3, "One"), (-4, "Other") }.Select(b =>
                    $$"""{"id": {{b.Item1}}, "name": "{{b.Item2}}", "visibleTo": [-1, -2]{{(turns ? ", \"availableWhen\": \"game.Who = me\"" : "")}}}""")));
    }

    private static string Chosen(string json, BotLevel level, bool turns, Random real, int seed)
    {
        var room = new TestGame(json).Room;
        room.Random = real;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        var judge = Judge.Practise(room, room.Opening, room.BotGoal, TimeSpan.FromSeconds(20), new Random(seed), default, games: 10);
        var thought = (turns ? level.Turns : level.AtOnce).InSimulate.Choose(room, GameState.Capture(room), -1, judge, 1, new Random(seed), default);
        Assert.Equal(2, thought.Options.Count);
        return room.ManualTriggers.First(b => b.Id == thought.Choice!.Intention!.ButtonId).Name;
    }

    public static IEnumerable<object[]> Ways() =>
        from level in new[] { "medium", "hard" } from turns in new[] { true, false } select new object[] { level, turns };

    private static BotLevel Level(string key) => BotLevels.All.First(l => l.Key == key);

    /// <summary>What the bots know a thing by: in a turn game how often it wins (4 or more), at once how good it stands after it.</summary>
    [Theory]
    [MemberData(nameof(Ways))]
    public void A_bot_takes_what_is_best_on_average_and_not_what_one_lucky_throw_shows(string level, bool turns)
    {
        // At once: a die gives 3.5, so a sure 5 is better though it may show 6, and a sure 2 worse though it may show 1.
        // In turns: the one wins 9 times in 10, the other 2 times in 10
        foreach (var (better, worse) in turns ? new[] { ("random(3, 12)", "random(0, 4)") } : new[] { ("5", "random(1, 6)"), ("random(1, 6)", "2") })
            for (var seed = 1; seed <= 8; seed++)
            {
                Assert.Equal("One", Chosen(Choice(better, worse, turns), Level(level), turns, new Random(seed), seed));
                Assert.Equal("Other", Chosen(Choice(worse, better, turns), Level(level), turns, new Random(seed), seed));
            }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void A_bot_doesn_t_know_what_the_real_chance_will_give(string level, bool turns)
    {
        // The room's own chance would give only the highest, or only the lowest: the bot chooses as if it could be anything
        var (better, worse) = turns ? ("random(3, 12)", "random(0, 4)") : ("5", "random(1, 6)");
        foreach (var chance in new[] { 0, 0.9999 })
            Assert.Equal("One", Chosen(Choice(better, worse, turns), Level(level), turns, new Always(chance), 1));
    }

    private sealed class Always(double chance) : Random(1)
    {
        public override double NextDouble() => chance;
    }

    [Fact]
    public void What_the_page_tells_before_a_move_never_tells_what_chance_will_give()
    {
        // The button moves the top card to a spot by chance. Tried beforehand (so the card starts on the tap) it must not tell which.
        List<EarlyMove> Told(string to)
        {
            var room = Started(Json(Step(ActionEnum.MoveCard, (P.FromPosition, "0"), (P.ToPosition, to)))).Room;
            room.AddUser(new User("one", true, "One"));
            room.AssignPlayerToUser("one", -1);
            return room.Rehearsal.For(Rehearsal.Of(room, "one")!, -1, null, () => false, int.MaxValue);
        }

        Assert.Contains(Told("tables.Spots.Cell.first"), m => m.ActionId == -1 && m.Cards is [{ To: 1 }]);
        Assert.DoesNotContain(Told("tables.Spots.Cell.random"), m => m.ActionId == -1);
    }

    /// <summary>Every bot level plays a whole dice game to its end, the same one with the same seed.</summary>
    [Theory]
    [InlineData("easy")]
    [InlineData("medium")]
    public void Bots_finish_a_dice_game(string level)
    {
        var json = Choice("3", "random(1, 6)", turns: true);
        var game = JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        SimulationReport Run() => Simulator.Run(game, new SimulationOptions { Games = 12, Seed = 5, Bots = level });
        var result = Run();
        Assert.Empty(result.Problems);
        Assert.Equal(12, result.Finished);
        Assert.Equal(JsonSerializer.Serialize(result.Endings), JsonSerializer.Serialize(Run().Endings));
    }
}

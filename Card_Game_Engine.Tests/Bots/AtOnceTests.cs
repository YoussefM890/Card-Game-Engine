using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: games in which several players act at the same time: Medium and Hard do what stands best right after it.</summary>
public class AtOnceTests
{
    // Both players may press any button at any time; the first with 10 points wins. "Less" costs a point, "Same" does nothing.
    private static string Race(string goal, string buttons = "One,Three,Less,Same") => $$"""
        {
          "name": "Race", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"], "botGoal": "{{goal}}",
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
                        {"id": 2, "name": "Lives", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{{string.Join(", ", buttons.Split(',').Select((b, i) => $$"""{"id": {{-1 - i}}, "name": "{{b}}", "visibleTo": [-1, -2]}"""))}}],
          "rules": [{{string.Join(", ", buttons.Split(',').Select((b, i) => Adds(-1 - i, b)))}},
            {"description": "Ten", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.players.Score.max >= 10"}, {"id": 11, "value": "1"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 45, "value": "game.players.where(p => p.Score >= 10)"}]}]}]
        }
        """;

    private static string Adds(int button, string name)
    {
        var points = name switch { "One" => 1, "Three" => 3, "Less" => -1, _ => 0 };
        return $$"""
            {"description": "{{name}}", "triggers": [{"id": {{button}}, "parameters": []}], "rules": [],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "{{points}}"}, {"id": 10, "value": "me"}]}]}
            """;
    }

    private static global::CreateGame Game(string json) =>
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    private static (Room Room, Judge Judge) Started(string json)
    {
        var room = new TestGame(json).Room;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return (room, Judge.Practise(room, room.Opening, room.BotGoal, TimeSpan.FromSeconds(20), new Random(1), default, games: 20));
    }

    private static Thought Choose((Room Room, Judge Judge) table, BotLevel level, int seat = -1) =>
        level.For(table.Judge).InSimulate.Choose(table.Room, GameState.Capture(table.Room), seat, table.Judge, 1, new Random(1), default);

    private static string Button(Room room, Thought thought) => room.ManualTriggers.First(b => b.Id == thought.Choice!.Intention!.ButtonId).Name;

    [Fact]
    public void Medium_and_Hard_take_what_stands_best_right_after_it()
    {
        var table = Started(Race("me.Score"));
        Assert.True(table.Judge.NoTurns);
        foreach (var level in new[] { BotLevels.Medium, BotLevels.Hard })
        {
            var thought = Choose(table, level);
            Assert.Equal(("Three", 0.0), (Button(table.Room, thought), thought.Wait));
        }

        // Behind or ahead: the others' numbers count too, and a move that wins comes before all
        table.Room.VariableValues.Set(1, -1, "9");
        Assert.All(Enumerable.Range(0, 5), _ => Assert.Contains(Button(table.Room, Choose(table, BotLevels.Medium)), new[] { "One", "Three" }));
    }

    [Fact]
    public void Things_that_come_to_the_same_are_left_to_chance_and_harm_makes_it_wait()
    {
        var same = Started(Race("me.Score", "One,One"));
        var pressed = Enumerable.Range(0, 30).Select(i => BotLevels.Medium.For(same.Judge).InSimulate
            .Choose(same.Room, GameState.Capture(same.Room), -1, same.Judge, 1, new Random(i), default).Choice!.Intention!.ButtonId).Distinct();
        Assert.Equal(2, pressed.Count());

        var harm = Choose(Started(Race("me.Score", "Less,Less")), BotLevels.Medium);
        Assert.Equal(1, harm.Wait);
        Assert.NotNull(harm.Choice);
    }

    [Fact]
    public void Without_what_counts_or_with_a_formula_that_does_not_work_they_stay_random()
    {
        var silent = Started(Race(""));
        Assert.True(silent.Judge.NoTurns);
        Assert.False(BotLevels.Hard.For(silent.Judge).InRoom.TakesTime);
        var broken = Started(Race("me.Nothing"));
        Assert.NotNull(broken.Judge.CountsProblem);
        Assert.NotNull(Choose(broken, BotLevels.Medium).Choice);
    }

    [Fact]
    public void Who_would_rather_wait_lets_the_others_go_first_but_not_forever()
    {
        BotSeat Bot(int id, double wait) => new(id) { Wait = wait };
        var (a, b, c) = (Bot(-1, 0.4), Bot(-2, 0.1), Bot(-3, 0));
        Assert.Equal(c, BotSeat.WhoGoes(new[] { a, b, c }));
        Assert.Equal(b, BotSeat.WhoGoes(new[] { a, b }));
        for (var i = 0; i < 30 && BotSeat.WhoGoes(new[] { a, b }) != a; i++) Assert.True(i < 25);
        Assert.Equal(0, a.Passed);
    }

    [Fact]
    public void Simulate_plays_it_and_says_how_the_bots_decided()
    {
        SimulationReport Run(string goal, string bots) => Simulator.Run(Game(Race(goal)), new SimulationOptions(40, 400, 60, Seed: 3, Bots: bots));
        var report = Run("me.Score", "medium,easy");
        Assert.Equal(40, report.Finished);
        Assert.True(report.Wins.Seats[0].Won >= 36, $"Medium won {report.Wins.Seats[0].Won} of 40.");
        Assert.Contains("what counts", report.BotsNote);
        Assert.Contains("at random", Run("", "medium").BotsNote);
        Assert.Null(Run("me.Score", "easy").BotsNote);
    }

    [Fact]
    public void A_game_all_win_or_lose_together_has_no_seats_to_compare()
    {
        Fairness Wins(string winners) => Simulator.Run(Game(Race("").Replace("game.players.where(p => p.Score >= 10)", winners)),
            new SimulationOptions(20, 400, 60, Seed: 3)).Wins;
        var all = Wins("game.players");
        Assert.Equal((true, "Everyone wins or loses together: 100% of the games were won."), (all.Together, all.Verdict));
        Assert.False(Wins("me").Together);
    }

    [Fact]
    public void One_number_for_everybody_is_right_when_all_win_or_lose_together()
    {
        string Won(string winners) => Race("game.Lives").Replace("game.players.where(p => p.Score >= 10)", winners);
        List<GameCheck> Checks(string json) => GameChecker.Check(Game(json)).Where(c => c.Message.Contains("What counts")).ToList();
        Assert.Contains("everyone wins or loses together", Assert.Single(Checks(Won("me"))).Message);
        Assert.Empty(Checks(Won("game.players")));
        Assert.Empty(Checks(Won("-1,-2")));
    }
}

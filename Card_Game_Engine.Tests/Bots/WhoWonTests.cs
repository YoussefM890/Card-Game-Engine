using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: who won and what counts, where a maker, Simulate and the browser meet them.</summary>
public class WhoWonTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static global::CreateGame Library(string id, Action<global::CreateGame>? change = null)
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), id + ".json")), Json)!;
        change?.Invoke(game);
        return game;
    }

    /// <summary>The first seat may press Win or Draw; the second one nothing.</summary>
    private static string Race(string settings, string more = "") => $$"""
        {
          "name": "Race", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"]{{more}},
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Win", "visibleTo": [-1]}],
          "rules": [{"description": "Win", "triggers": [{"id": -1, "parameters": []}], "rules": [],
                     "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}{{settings}}]}]}]
        }
        """;

    private static global::CreateGame Game(string json) => JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;

    [Fact]
    public void The_checker_gives_a_tip_when_no_step_says_who_won()
    {
        List<GameCheck> Tips(string settings) => GameChecker.Check(Game(Race(settings))).Where(c => c.Message.Contains("who won")).ToList();
        Assert.Equal(CheckSeverityEnum.Tip, Assert.Single(Tips("")).Severity);
        Assert.Empty(Tips(""", {"id": 45, "value": "me"}"""));
        Assert.Empty(Tips(""", {"id": 47, "value": "nobody"}"""));
    }

    [Theory]
    // "Who won: no one" could be picked in the settings box without draw or nobody, or over an earlier pick (its value stayed)
    [InlineData("""{"id": 47, "value": ""}""", WhoWonEnum.Nobody, "counts as nobody")]
    [InlineData("""{"id": 47, "value": "-1"}""", WhoWonEnum.Nobody, "counts as nobody")]
    [InlineData("""{"id": 47, "value": "a draw"}""", WhoWonEnum.Draw, "counts as a draw")]
    [InlineData("""{"id": 47, "value": "draw"}""", WhoWonEnum.Draw, null)]
    [InlineData("""{"id": 47, "value": "nobody"}""", WhoWonEnum.Nobody, null)]
    [InlineData("""{"id": 45, "value": ""}""", WhoWonEnum.NotSaid, "not which players")]
    [InlineData("""{"id": 45, "value": "me"}, {"id": 47, "value": "draw"}""", WhoWonEnum.Draw, "more than once")]
    public void A_step_that_says_half_who_won_reads_right_and_the_checker_tells(string settings, WhoWonEnum won, string? told)
    {
        var json = Race(", " + settings);
        var checks = GameChecker.Check(Game(json)).Where(c => c.Message.Contains("End Game")).ToList();
        if (told == null) Assert.Empty(checks);
        else Assert.Contains(told, Assert.Single(checks).Message);

        var room = new TestGame(json).Room;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound(0);
        room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        Assert.Equal((true, won), (room.Ended, room.Won.Kind));
    }

    [Fact]
    public void The_checker_reads_what_counts()
    {
        List<GameCheck> Checks(string goal) => GameChecker.Check(Game(Race(""", {"id": 45, "value": "me"}""", $""", "botGoal": "{goal}" """)))
            .Where(c => c.Message.Contains("What counts")).ToList();
        Assert.Empty(Checks("me.Score"));
        Assert.Empty(Checks("0 - cards(0) + me.Score"));
        Assert.Equal(CheckSeverityEnum.Error, Assert.Single(Checks("me.Scor")).Severity);
        Assert.Equal(CheckSeverityEnum.Error, Assert.Single(Checks("me")).Severity);
        Assert.Equal(CheckSeverityEnum.Warning, Assert.Single(Checks("cards(0)")).Severity);
    }

    [Fact]
    public void Code_says_who_won_what_counts_and_who_chooses_seats_both_ways()
    {
        var code = CodeWriter.Write(Race(""", {"id": 45, "value": "me"}""", """, "botGoal": "me.Score", "playersChooseSeats": true"""));
        Assert.Contains("winners=", code);
        Assert.Contains("bot_goal=\"me.Score\"", code);
        Assert.Contains("players_choose_seats=True", code);
        var back = Game(CodeReader.Read(code).Game!.ToJsonString());
        Assert.Equal(new[] { "me.Score" }, back.BotGoal);
        Assert.True(back.PlayersChooseSeats);
        Assert.Contains(back.Rules[0].Actions[0].Parameters, p => p.Id == 45);
    }

    [Fact]
    public void Simulate_counts_how_often_each_seat_wins()
    {
        var report = Simulator.Run(Game(Race(""", {"id": 45, "value": "me"}""")), new SimulationOptions(40));
        Assert.Equal((40, 0), (report.Wins.Games, report.Wins.NotSaid));
        Assert.Equal(new[] { 100.0, 0.0 }, report.Wins.Seats.Select(s => s.Percent));
        Assert.Equal(50, report.Wins.Seats[0].Fair);
        Assert.Contains("North wins more often", report.Wins.Verdict);

        var silent = Simulator.Run(Game(Race("")), new SimulationOptions(5));
        Assert.Equal(5, silent.Wins.NotSaid);
        Assert.Contains("doesn't say who won", silent.Wins.Verdict);
    }

    [Fact]
    public void Simulate_with_thinking_bots_shows_that_they_play_better_and_a_seed_gives_the_same_games()
    {
        SimulationReport Run() => Simulator.Run(Library("crazy-eights"), new SimulationOptions(16, 3000, 600, Seed: 5, Bots: "medium,easy,easy,easy"));
        var (first, second) = (Run(), Run());
        Assert.Equal(16, first.Finished);
        Assert.True(first.Wins.Seats[0].Won >= 8, $"Medium won {first.Wins.Seats[0].Won} of 16 against three Easy bots.");
        Assert.Equal(first.Moves, second.Moves);
        Assert.Equal(first.Wins.Seats.Select(s => s.Won), second.Wins.Seats.Select(s => s.Won));
    }

    /// <summary>A bot that thinks is asked like a person, so the rule waits half done: Mau's tests don't hold in there.</summary>
    [Fact]
    public void Simulate_checks_the_games_tests_when_no_question_waits()
    {
        var report = Simulator.Run(Library("mau"), new SimulationOptions(6, 3000, 600, Seed: 5, Bots: "medium"));
        Assert.Equal(6, report.Finished);
        Assert.All(report.Tests, test => Assert.True(test.Passed, test.Name));
    }

    [Fact]
    public void Everyone_reads_who_won_when_the_game_is_over()
    {
        var room = new TestGame(Race(""", {"id": 45, "value": "me"}""")).Room;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound(0);
        Assert.Null(GameBroadcaster.Build(room, "someone").Won);
        room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        var won = GameBroadcaster.Build(room, "someone").Won!;
        Assert.Equal("players", won.Kind);
        Assert.Equal(new[] { -1 }, won.PlayerIds);
    }
}

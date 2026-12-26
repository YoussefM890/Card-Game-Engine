using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: Call a Vote: everybody says yes or no, and a variable holds what came out.</summary>
public class VoteTests
{
    // Button -1 calls a vote (its settings are put in per test); the next step counts that the rules went on.
    internal const string Game = """
        {
          "name": "Votes", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}, {"id": -3, "role": "West"}, {"id": -4, "role": "East"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Vote", "type": 2, "scope": 0, "options": [{"id": 1, "name": "Open"}, {"id": 2, "name": "Passed"}, {"id": 3, "name": "Declined"}, {"id": 4, "name": "Tie"}], "initialValue": "Open"},
                        {"id": 2, "name": "New_Round", "type": 1, "scope": 0, "initialValue": "false"},
                        {"id": 3, "name": "After", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 4, "name": "Score", "type": 0, "scope": 0, "initialValue": "0"}],
          "timers": [{"id": 1, "name": "Limit", "time": 20}],
          "manualTriggers": [{"id": -1, "name": "Vote"}],
          "rules": [
            {"description": "Vote", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 32, "parameters": [{"id": 27, "value": "New round?"}, SETTINGS]},
                         {"id": 7, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "1"}]}]}
          ]
        }
        """;

    private static (TestGame Game, TimerTests.Wall Wall) Called(params (int Id, string Value)[] settings)
    {
        var all = settings.Any(s => s.Id == 12) ? settings : settings.Append((Id: 12, Value: "1"));
        var (game, wall) = TimerTests.Started(Game.Replace("SETTINGS", string.Join(", ", all.Select(s => $$"""{"id": {{s.Id}}, "value": "{{s.Value}}"}"""))));
        TimerTests.Press(game, -1);
        return (game, wall);
    }

    private static void Vote(TestGame game, params (int Player, bool Yes)[] votes)
    {
        foreach (var (player, yes) in votes) Assert.Null(game.Room.RuleService.Answer(player, yes ? "true" : "false"));
    }

    /// <summary>A vote finds the choices for its result by their names: renamed, the game would lose them.</summary>
    [Fact]
    public void A_choice_that_a_vote_writes_keeps_its_name()
    {
        var game = System.Text.Json.Nodes.JsonNode.Parse(Game.Replace("SETTINGS", """{"id": 12, "value": "1"}"""))!.AsObject();
        Card_Game_Engine.Engine.Names.NameChangeResult To(string from, string to) => Card_Game_Engine.Engine.Names.NameChanges.Rename(game, Card_Game_Engine.Engine.Names.NameKinds.Choice, from, to, "Vote");
        Assert.Equal("A vote puts its result into Vote as the choice \"Tie\", so this choice must keep its name.", Assert.Single(To("Tie", "Draw").Problems));
        Assert.Empty(To("Open", "Not yet").Problems);
        Assert.Empty(To("Tie", "tie").Problems);

        foreach (var rule in game["rules"]!.AsArray()) rule!["actions"]!.AsArray().RemoveAt(0); // no vote any more
        Assert.Empty(To("Tie", "Draw").Problems);
    }

    private static string? Told(TestGame game) => game.Room.PendingMessages.LastOrDefault()?.Text;

    [Fact]
    public void More_yes_than_no_passes_and_who_called_it_is_a_yes()
    {
        var (game, _) = Called();
        Assert.Equal(new[] { -2, -3, -4 }, game.Room.RuleService.Asking!.Waiting);
        Vote(game, (-2, false), (-3, true));
        Assert.Equal(("Open", "0"), (game.Shown("Vote"), game.Shown("After"))); // 2 yes, 1 no: a no makes it a tie
        Vote(game, (-4, true));
        Assert.Equal(("Passed", "1"), (game.Shown("Vote"), game.Shown("After")));
        Assert.Equal("New round? Passed (3 yes, 1 no)", Told(game));
        Assert.DoesNotContain(game.Room.Log.Entries, e => e.Text(game.Room).Contains("South voted no"));
    }

    [Fact]
    public void It_is_over_as_soon_as_nobody_can_change_it()
    {
        var (game, _) = Called();
        Vote(game, (-2, true), (-3, true));
        Assert.Equal(("Passed", "1", false), (game.Shown("Vote"), game.Shown("After"), game.Room.IsAsking));
        Assert.Equal("New round? Passed (3 yes, 0 no)", Told(game));

        (game, _) = Called((73, "all"));
        Vote(game, (-3, false));
        Assert.Equal(("Declined", false), (game.Shown("Vote"), game.Room.IsAsking));

        (game, _) = Called((73, "all"));
        Vote(game, (-2, true), (-3, true));
        Assert.True(game.Room.IsAsking);
        Vote(game, (-4, true));
        Assert.Equal("Passed", game.Shown("Vote"));
    }

    [Fact]
    public void As_many_yes_as_no_is_a_tie_which_a_yes_no_variable_reads_as_no()
    {
        var (game, _) = Called();
        Vote(game, (-2, false), (-3, true), (-4, false));
        Assert.Equal("Tie", game.Shown("Vote"));
        Assert.Contains("A tie (2 yes, 2 no)", Told(game));

        (game, _) = Called((12, "2"));
        Vote(game, (-2, false), (-3, true), (-4, false));
        Assert.Equal("No", game.Shown("New_Round"));
        (game, _) = Called((12, "2"));
        Vote(game, (-2, true), (-3, true));
        Assert.Equal("Yes", game.Shown("New_Round"));
    }

    /// <summary>What a tie is can be said: declined, passed, or its own result (which a variable without that choice can't hold).</summary>
    [Theory]
    [InlineData("declined", "1", "Declined", "Declined (2 yes, 2 no)")]
    [InlineData("passed", "1", "Passed", "Passed (2 yes, 2 no)")]
    [InlineData("tie", "1", "Tie", "A tie (2 yes, 2 no)")]
    [InlineData("passed", "2", "Yes", "Passed (2 yes, 2 no)")]
    [InlineData("declined", "2", "No", "Declined (2 yes, 2 no)")]
    [InlineData("tie", "2", "No", "Declined (2 yes, 2 no)")]
    public void A_tie_is_what_the_step_says(string tie, string variable, string result, string said)
    {
        var (game, _) = Called((12, variable), (78, tie), (74, "no"));
        // (in this order nothing is clear before the last one)
        if (tie == "passed") Vote(game, (-2, false), (-4, false), (-1, true), (-3, true));
        else Vote(game, (-1, true), (-2, false), (-3, true), (-4, false));
        Assert.Equal((result, "1"), (game.Shown(variable == "1" ? "Vote" : "New_Round"), game.Shown("After")));
        Assert.Contains(said, Told(game));
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void A_tie_that_is_declined_needs_no_last_vote()
    {
        var (game, _) = Called((78, "declined"));
        Vote(game, (-2, false), (-3, false)); // 1 yes, 2 no: with one more yes it would be a tie
        Assert.Equal(("Declined", false), (game.Shown("Vote"), game.Room.IsAsking));
    }

    [Fact]
    public void Nobody_reads_who_voted_what_unless_the_step_says_so()
    {
        var (game, _) = Called();
        Vote(game, (-2, false));
        Assert.Null(Asked(game, -3).Votes);
        Vote(game, (-3, true), (-4, true));
        Assert.Null(game.Room.PendingMessages.Single().Vote);

        (game, _) = Called((77, "after"));
        Vote(game, (-2, false));
        Assert.Null(Asked(game, -3).Votes);
        Vote(game, (-3, true), (-4, true));
        var told = game.Room.PendingMessages.Single();
        Assert.Equal("New round? Passed (3 yes, 1 no)", told.Text);
        Assert.Equal((VoteResultEnum.Passed, 3, 1), (told.Vote!.Result, told.Vote.Yes, told.Vote.No));
        Assert.Equal(new (int, bool?)[] { (-1, true), (-2, false), (-3, true), (-4, true) }, told.Vote.Votes.Select(v => (v.Player, v.Yes)));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("Yes: North, West, East. No: South"));
    }

    [Fact]
    public void Each_vote_can_be_seen_as_it_is_given()
    {
        var (game, _) = Called((77, "live"), (76, "no"));
        Vote(game, (-2, false));
        foreach (var viewer in new int?[] { -1, -3, null }) // (who only watches reads it too)
            Assert.Equal(new (int, bool?)[] { (-1, true), (-2, false), (-3, null), (-4, null) }, Asked(game, viewer).Votes!.Select(v => (v.Player, v.Yes)));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("South voted no"));
        Vote(game, (-3, false), (-4, false));
        // My own rules say the result; the last vote is still shown
        var told = game.Room.PendingMessages.Single();
        Assert.Equal(("New round?", (VoteResultEnum?)null, 4), (told.Text, told.Vote!.Result, told.Vote.Votes.Count));
    }

    /// <summary>It is over before everybody voted, and somebody left: those have no vote to show.</summary>
    [Fact]
    public void Who_did_not_vote_is_shown_without_a_vote()
    {
        var (game, _) = Called((77, "after"), (73, "all"));
        Vote(game, (-3, false));
        Assert.Equal(new (int, bool?)[] { (-1, true), (-2, null), (-3, false), (-4, null) }, game.Room.PendingMessages.Single().Vote!.Votes.Select(v => (v.Player, v.Yes)));
    }

    private static QuestionView Asked(TestGame game, int? viewer) =>
        Card_Game_Engine.Services.GameBroadcaster.Build(game.Room, viewer is { } player ? SeatUser.IdFor(player) : "watcher").Question!;

    [Fact]
    public void Who_called_it_can_vote_like_the_others_and_only_some_can_be_asked()
    {
        var (game, _) = Called((74, "no"), (10, "North, South"), (76, "no"));
        Assert.Equal(new[] { -1, -2 }, game.Room.RuleService.Asking!.Waiting);
        Vote(game, (-1, false), (-2, false));
        Assert.Equal(("Declined", "1"), (game.Shown("Vote"), game.Shown("After")));
        Assert.Null(Told(game)); // my own rules say it
    }

    [Theory]
    [InlineData("nothing", "Tie")]   // 1 yes (the caller), 1 no
    [InlineData("no", "Declined")]   // 1 yes, 3 no
    [InlineData("yes", "Passed")]    // 3 yes, 1 no
    public void At_the_end_of_its_time_the_votes_given_decide(string noAnswer, string result)
    {
        var (game, wall) = Called((75, noAnswer), (72, "1"));
        Vote(game, (-2, false));
        wall.Pass(20);
        game.Room.RuleService.EndTimers();
        Assert.Equal((result, "1", false), (game.Shown("Vote"), game.Shown("After"), game.Room.IsAsking));
        Assert.Empty(game.Room.Timers.All);
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void A_vote_nobody_is_asked_in_is_decided_at_once()
    {
        var (game, _) = Called((10, "me"));
        Assert.Equal(("Passed", "1", false), (game.Shown("Vote"), game.Shown("After"), game.Room.IsAsking));
    }

    [Fact]
    public void Undo_in_the_middle_of_a_vote_brings_the_votes_back()
    {
        var (game, _) = Called();
        Vote(game, (-2, false));
        var before = GameState.Capture(game.Room);
        Vote(game, (-3, true), (-4, true));
        Assert.Equal("Passed", game.Shown("Vote"));
        before.Restore(game.Room);
        Assert.Equal(("Open", "0"), (game.Shown("Vote"), game.Shown("After")));
        Vote(game, (-3, false), (-4, false));
        Assert.Equal(("Declined", "1"), (game.Shown("Vote"), game.Shown("After")));
    }

    [Fact]
    public void A_variable_that_cannot_hold_the_result_is_said_and_the_rules_go_on()
    {
        var (game, _) = Called((12, "4"));
        Assert.False(game.Room.IsAsking);
        Assert.Contains(game.Room.Notes, n => n.Text.Contains("Score can't hold it"));
        Assert.Contains("needs the choice Declined", Engine.Running.Vote.Problem(new VariableDefinition
            { Name = "Result", Type = VariableTypeEnum.Enum, Options = new() { new() { Id = 1, Name = "Passed" } } }, VoteOnEnum.YesOrNo));
    }

    [Fact]
    public void An_Easy_bot_says_yes_and_in_Simulate_by_chance_so_both_ends_are_tried()
    {
        string End(int? seed)
        {
            var (game, _) = TimerTests.Started(Game.Replace("SETTINGS", """{"id": 12, "value": "1"}"""));
            if (seed is { } s) (game.Room.Observer, game.Room.Random) = (new Watching(), new Random(s));
            foreach (var seat in new[] { -2, -3, -4 }) game.Room.Bots.Add(new BotSeat(seat));
            TimerTests.Press(game, -1);
            Assert.False(game.Room.IsAsking);
            return game.Shown("Vote");
        }

        Assert.Equal("Passed", End(null)); // who plays with bots gets on with the game
        Assert.Equal(new[] { "Declined", "Passed", "Tie" }, Enumerable.Range(0, 30).Select(i => End(i)).Distinct().Order());
    }

    /// <summary>As in Simulate, where somebody looks on.</summary>
    private sealed class Watching : IGameObserver
    {
    }

    /// <summary>A player action (one with cards or a value to pick) is a button too.</summary>
    [Fact]
    public void Who_called_it_with_a_player_action_is_a_yes_as_well()
    {
        var (game, _) = TimerTests.Started(Game.Replace("SETTINGS", """{"id": 12, "value": "1"}"""));
        game.Room.RuleService.FireAction(game.Room.ManualTriggers[0], SeatUser.IdFor(-1), new(new()));
        Assert.Equal(new[] { -2, -3, -4 }, game.Room.RuleService.Asking!.Waiting);
    }

    /// <summary>Started with a seat nobody sits on: there is nobody to wait for.</summary>
    [Fact]
    public void A_seat_nobody_plays_is_not_waited_for()
    {
        var (game, _) = TimerTests.Started(Game.Replace("SETTINGS", """{"id": 12, "value": "1"}, {"id": 75, "value": "no"}"""));
        foreach (var seat in new[] { -1, -2, -3 }) game.Room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = $"u{seat}", PlayerId = seat });
        game.Room.RuleService.FireTriggerIfFound(-1, "u-1");
        Assert.Equal(new[] { -2, -3 }, game.Room.RuleService.Asking!.Waiting);
        Vote(game, (-2, true), (-3, true));
        Assert.Equal("New round? Passed (3 yes, 1 no)", Told(game));
    }

    /// <summary>Nobody pressed anything (a card was played, a time ended): nobody called it, so everybody is asked.</summary>
    [Fact]
    public void A_vote_that_no_button_called_asks_everybody()
    {
        var (game, wall) = TimerTests.Started(Game.Replace("SETTINGS", """{"id": 12, "value": "1"}""")
            .Replace("[{\"id\": -1, \"parameters\": []}], \"rules\"", "[{\"id\": 12, \"parameters\": [{\"id\": 70, \"value\": \"1\"}]}], \"rules\""));
        game.Room.RuleService.ProcessActions(new() { new() { Id = 30, Parameters = new() { new() { Id = 70, Value = "1" }, new() { Id = 16, Value = "South" } } } });
        TimerTests.Pass(game, wall, 21);
        Assert.Equal(new[] { -1, -2, -3, -4 }, game.Room.RuleService.Asking!.Waiting);
    }

    [Theory]
    [InlineData("no", 2)]
    [InlineData("after", 2)]
    [InlineData("live", 1)] // (each vote is shown at once)
    public void What_the_others_voted_no_bot_knows(string shown, int guesses)
    {
        var (game, _) = Called((77, shown));
        Vote(game, (-2, false));
        var now = GameState.Capture(game.Room);
        var guessed = new HashSet<string>();
        for (var seed = 0; seed < 40; seed++)
        {
            var pretend = game.Room.Pretend(new Random(seed));
            now.Restore(pretend);
            Engine.Bots.Guess.Deal(pretend, -3, null, new Random(seed));
            guessed.Add(pretend.RuleService.Asking!.Vote!.Given[-2]);
        }

        Assert.Equal(guesses, guessed.Count);
        Assert.Equal("false", game.Room.RuleService.Asking!.Vote!.Given[-2]);
    }
}

using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: Call a Vote on own choices (Attack, Hide, Trade) or on a player: the most votes win, and the variable holds what won.</summary>
public class VoteChoiceTests
{
    // Button -1 calls a vote (its settings are put in per test); the next step counts that the rules went on.
    internal const string Game = """
        {
          "name": "Votes", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}, {"id": -3, "role": "West"}, {"id": -4, "role": "East"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Plan", "type": 2, "scope": 0, "options": [{"id": 1, "name": "Open"}, {"id": 2, "name": "Attack"}, {"id": 3, "name": "Hide"}, {"id": 4, "name": "Trade"}, {"id": 5, "name": "Tie"}], "initialValue": "Open"},
                        {"id": 2, "name": "Thief", "type": 3, "scope": 0, "initialValue": "North"},
                        {"id": 3, "name": "After", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 4, "name": "Out", "type": 1, "scope": 1, "initialValue": "false"},
                        {"id": 5, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"}],
          "timers": [{"id": 1, "name": "Limit", "time": 20}],
          "manualTriggers": [{"id": -1, "name": "Vote"}],
          "rules": [
            {"description": "Vote", "triggers": [{"id": -1, "parameters": []}],
             "actions": [{"id": 32, "parameters": [{"id": 27, "value": "What do we do?"}, SETTINGS]},
                         {"id": 7, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "1"}]},
                         {"rule": {"description": "A tie", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "CONDITION"}]}],
                                   "actions": [{"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}]}}]}
          ]
        }
        """;

    private const string Plan = "1", Thief = "2";

    private static string With(string variable, string condition, params (int Id, string Value)[] settings) =>
        Game.Replace("SETTINGS", string.Join(", ", settings.Append((Id: 12, Value: variable)).Select(s => $$"""{"id": {{s.Id}}, "value": "{{s.Value}}"}""")))
            .Replace("CONDITION", condition);

    private static (TestGame Game, TimerTests.Wall Wall) Called(string variable, params (int Id, string Value)[] settings)
    {
        var (game, wall) = TimerTests.Started(With(variable, variable == Plan ? "game.Plan = Tie" : "game.Thief = \\\"\\\"", settings));
        TimerTests.Press(game, -1);
        return (game, wall);
    }

    private static void Vote(TestGame game, params (int Player, string What)[] votes)
    {
        foreach (var (player, what) in votes) Assert.Null(game.Room.RuleService.Answer(player, what));
    }

    private static string? Told(TestGame game) => game.Room.PendingMessages.LastOrDefault()?.Text;

    private static (string, string, string, bool) End(TestGame game, string variable) => (game.Shown(variable), game.Shown("After"), game.Shown("Seen"), game.Room.IsAsking);

    [Fact]
    public void The_choice_with_the_most_votes_wins_and_the_variable_holds_it()
    {
        var (game, _) = Called(Plan, (80, "Open"));
        Assert.Equal(new[] { -1, -2, -3, -4 }, game.Room.RuleService.Asking!.Waiting); // (who called it votes like the others)
        var asked = Asked(game, -2);
        Assert.Equal(("choices", "choice", ""), (asked.VoteOn, asked.Field!.Kind, asked.Field.Value)); // (nothing is proposed)
        Assert.Equal(new[] { "Attack", "Hide", "Trade" }, asked.Field.Choices.Select(c => c.Label)); // (nobody votes for Tie, nor for what is left out)
        Assert.NotNull(game.Room.RuleService.Answer(-1, "Open"));
        Assert.NotNull(game.Room.RuleService.Answer(-1, "5"));

        Vote(game, (-1, "Hide"), (-2, "Attack"), (-3, "Hide"));
        Assert.True(game.Room.IsAsking); // Attack can still draw level
        Vote(game, (-4, "Trade"));
        Assert.Equal(("Hide", "1", "0", false), End(game, "Plan"));
        Assert.Equal("What do we do? Hide (2 of 4)", Told(game));
        Assert.DoesNotContain(game.Room.Log.Entries, e => e.Text(game.Room).Contains("South voted for"));
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void It_is_over_as_soon_as_nobody_can_change_it()
    {
        var (game, _) = Called(Plan);
        Vote(game, (-1, "Hide"), (-2, "Hide"), (-3, "Hide"));
        Assert.Equal(("Hide", "1", "0", false), End(game, "Plan"));
        Assert.Equal("What do we do? Hide (3 of 4)", Told(game));

        // South is the only one left, and can't vote for themselves: nobody can draw level with North any more
        (game, _) = Called(Thief, (80, "me, West, East"));
        Vote(game, (-2, "North"), (-3, "North"));
        Assert.True(game.Room.IsAsking); // North and East may still vote for South
        Vote(game, (-4, "North"));
        Assert.Equal(("North", false), (game.Shown("Thief"), game.Room.IsAsking));
    }

    [Fact]
    public void As_many_votes_for_another_one_is_a_tie_which_no_win_looks_like()
    {
        var (game, _) = Called(Plan);
        Vote(game, (-1, "Hide"), (-2, "Attack"), (-3, "Hide"), (-4, "Attack"));
        Assert.Equal(("Tie", "1", "1", false), End(game, "Plan"));
        Assert.Equal("What do we do? A tie (Attack 2, Hide 2)", Told(game));

        (game, _) = Called(Thief); // (it held North before)
        Vote(game, (-1, "South"), (-2, "West"), (-3, "South"), (-4, "West"));
        Assert.Equal(("-", "1", "1", false), End(game, "Thief"));
        Assert.Equal("What do we do? A tie (South 2, West 2)", Told(game));
    }

    [Fact]
    public void A_player_is_voted_for_and_some_can_be_left_out()
    {
        var (game, _) = Called(Thief, (80, "me, game.players.where(p => p.Out)"));
        Assert.Equal(new[] { "South", "West", "East" }, Asked(game, -1).Field!.Choices.Select(c => c.Label));
        Assert.Equal("player", Asked(game, -1).VoteOn);
        Assert.NotNull(game.Room.RuleService.Answer(-1, "North"));
        Vote(game, (-1, "West"), (-2, "East"), (-4, "West"), (-3, "North"));
        Assert.Equal(("West", "1", "0", false), End(game, "Thief"));
        Assert.Equal("What do we do? West (2 of 4)", Told(game));

        game.Room.VariableValues.Set(4, -4, "true"); // East is out
        TimerTests.Press(game, -1);
        Assert.Equal(new[] { "North", "West" }, Asked(game, -2).Field!.Choices.Select(c => c.Label));
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void Every_vote_means_that_all_choose_the_same()
    {
        var (game, _) = Called(Plan, (73, "all"));
        Vote(game, (-1, "Hide"), (-2, "Attack"));
        Assert.Equal(("Tie", "1", "1", false), End(game, "Plan")); // (nobody waits for the rest)
        Assert.Equal("What do we do? Not everybody agrees (Attack 1, Hide 1)", Told(game));

        (game, _) = Called(Plan, (73, "all"));
        Vote(game, (-1, "Hide"), (-2, "Hide"), (-3, "Hide"));
        Assert.True(game.Room.IsAsking);
        Vote(game, (-4, "Hide"));
        Assert.Equal("Hide", game.Shown("Plan"));
    }

    [Fact]
    public void Who_chose_what_is_shown_as_the_step_says()
    {
        var (game, _) = Called(Plan);
        Vote(game, (-1, "Hide"), (-2, "Hide"), (-3, "Hide"));
        Assert.Null(game.Room.PendingMessages.Single().Vote);

        (game, _) = Called(Plan, (77, "after"));
        Vote(game, (-1, "Hide"), (-2, "Attack"), (-3, "Hide"));
        Assert.Null(Asked(game, -4).Votes);
        Vote(game, (-4, "Trade"));
        var told = game.Room.PendingMessages.Single().Vote!;
        Assert.Equal(("Hide", (VoteResultEnum?)null), (told.Outcome, told.Result));
        Assert.Equal(new[] { (-1, "Hide", true), (-2, "Attack", false), (-3, "Hide", true), (-4, "Trade", false) }, told.Votes.Select(v => (v.Player, v.Choice!, v.Won)));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("Hide (2 of 4). Hide: North, West. Attack: South. Trade: East"));

        (game, _) = Called(Thief, (77, "live"), (76, "no"));
        Vote(game, (-2, "West"));
        Assert.Equal(new (int, string?, int?, bool)[] { (-1, null, null, false), (-2, "West", -3, false), (-3, null, null, false), (-4, null, null, false) },
            Asked(game, null).Votes!.Select(v => (v.Player, v.Choice, v.Chosen, v.Won)));
        Assert.Contains(game.Room.Log.Entries, e => e.Text(game.Room).Contains("South voted for West"));
        Vote(game, (-1, "West"), (-3, "East"), (-4, "West"));
        Assert.Null(game.Room.PendingMessages.Single().Vote!.Outcome); // (my own rules say it)
    }

    /// <summary>Who sits at the table is called by their name, as everywhere on it.</summary>
    [Fact]
    public void A_player_who_won_is_called_as_the_table_calls_them()
    {
        var (game, _) = Called(Thief);
        game.Room.AddUser(new User("u", true, "Hanna"));
        game.Room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = "u", PlayerId = -3 });
        Vote(game, (-1, "West"), (-2, "West"), (-4, "West"));
        Assert.Equal("What do we do? Hanna (3 of 4)", Told(game));
    }

    [Fact]
    public void Who_gives_no_vote_never_counts_and_nobody_voting_is_no_win()
    {
        var (game, wall) = Called(Plan, (72, "1"), (75, "yes"));
        Vote(game, (-2, "Trade"));
        wall.Pass(20);
        game.Room.RuleService.EndTimers();
        Assert.Equal(("Trade", "1", "0", false), End(game, "Plan"));
        Assert.Equal("What do we do? Trade (1 of 4)", Told(game));

        (game, wall) = Called(Plan, (72, "1"));
        wall.Pass(20);
        game.Room.RuleService.EndTimers();
        Assert.Equal(("Tie", "1", "1", false), End(game, "Plan"));
        Assert.Equal("What do we do? Nobody voted", Told(game));
        Assert.Empty(game.Room.Notes);
    }

    /// <summary>Somebody leaves in the middle: nobody waits for that vote, and the others decide.</summary>
    [Theory]
    [InlineData(Plan, "Hide", "Trade", "Hide")]
    [InlineData(Thief, "West", "East", "West")]
    public void Who_leaves_is_waited_for_no_more(string variable, string most, string other, string won)
    {
        var (game, _) = Called(variable, (77, "after"));
        foreach (var seat in new[] { -1, -2, -3, -4 })
        {
            game.Room.AddUser(new User($"u{seat}", true, $"User {seat}"));
            game.Room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = $"u{seat}", PlayerId = seat });
        }

        Vote(game, (-1, most), (-2, other));
        game.Room.UserPlayerAssociations.RemoveAll(a => a.PlayerId == -4);
        game.Room.RuleService.VoteWithoutWhoLeft();
        Assert.Equal(new[] { -3 }, game.Room.RuleService.Asking!.Waiting); // (the last vote decides)
        Vote(game, (-3, most));
        Assert.Equal((won, false), (game.Shown(variable == Plan ? "Plan" : "Thief"), game.Room.IsAsking));
        Assert.Null(game.Room.PendingMessages.Single().Vote!.Votes.Single(v => v.Player == -4).Choice);
        Assert.Empty(game.Room.Notes);
    }

    [Fact]
    public void Undo_in_the_middle_of_a_vote_brings_the_votes_back()
    {
        var (game, _) = Called(Plan);
        Vote(game, (-2, "Hide"));
        var before = GameState.Capture(game.Room);
        Vote(game, (-1, "Hide"), (-3, "Hide"));
        Assert.Equal("Hide", game.Shown("Plan"));
        before.Restore(game.Room);
        Assert.Equal(("Open", "0", "0", true), End(game, "Plan"));
        Vote(game, (-1, "Trade"), (-3, "Trade"), (-4, "Trade"));
        Assert.Equal("Trade", game.Shown("Plan"));
    }

    /// <summary>A bot has no favourite among choices or players; in Simulate as well, so each of them is tried.</summary>
    [Theory]
    [InlineData(Plan, "Attack, Hide, Open, Tie, Trade")]
    [InlineData(Thief, "-, East, North, South, West")]
    public void Easy_bots_vote_by_chance_for_what_they_may(string variable, string ends)
    {
        string End(int seed)
        {
            var (game, _) = TimerTests.Started(With(variable, "yes", (80, variable == Plan ? "Tie" : "me")));
            game.Room.Random = new Random(seed);
            foreach (var seat in new[] { -1, -2, -3, -4 }) game.Room.Bots.Add(new BotSeat(seat));
            TimerTests.Press(game, -1);
            Assert.False(game.Room.IsAsking);
            Assert.Empty(game.Room.Notes);
            return game.Shown(variable == Plan ? "Plan" : "Thief");
        }

        Assert.Equal(ends, string.Join(", ", Enumerable.Range(0, 60).Select(End).Distinct().Order(StringComparer.Ordinal)));
    }

    [Fact]
    public void A_bot_that_thinks_compares_what_it_may_vote_for_and_knows_no_other_vote()
    {
        var (game, _) = Called(Thief, (80, "me"));
        Vote(game, (-2, "West"));
        Assert.Equal(new[] { "-1", "-2", "-4" }, SeatOptions.Of(game.Room, -3, new Random(1)).Select(o => o.Answer));
        var now = GameState.Capture(game.Room);
        var guessed = Enumerable.Range(0, 60).Select(seed =>
        {
            var pretend = game.Room.Pretend(new Random(seed));
            now.Restore(pretend);
            Guess.Deal(pretend, -3, null, new Random(seed));
            return pretend.RuleService.Asking!.Vote!.Given[-2];
        }).Distinct().Order();
        Assert.Equal(new[] { "-1", "-3", "-4" }, guessed); // (South can't have voted for South)
        Assert.Equal("-3", game.Room.RuleService.Asking!.Vote!.Given[-2]);
    }

    /// <summary>What won is kept by its id, so its choices can be renamed; only Tie is found by its name.</summary>
    [Fact]
    public void A_renamed_choice_stays_a_choice_of_the_vote()
    {
        var game = JsonNode.Parse(With(Plan, "game.Plan = Hide", (80, "Open")))!.AsObject();
        var renamed = NameChanges.Rename(game, NameKinds.Choice, "Open", "Not yet", "Plan");
        Assert.Empty(renamed.Problems);
        renamed = NameChanges.Rename(renamed.Game!, NameKinds.Choice, "Hide", "Stay low", "Plan");
        Assert.Empty(renamed.Problems);
        Assert.Contains("\"value\":\"Not yet\"", renamed.Game!.ToJsonString());
        Assert.Contains("must keep its name", Assert.Single(NameChanges.Rename(renamed.Game!, NameKinds.Choice, "Tie", "Draw", "Plan").Problems));

        var (played, _) = TimerTests.Started(renamed.Game!.ToJsonString());
        TimerTests.Press(played, -1);
        Assert.Equal(new[] { "Attack", "Stay low", "Trade" }, Asked(played, -2).Field!.Choices.Select(c => c.Label));
        Vote(played, (-1, "3"), (-2, "3"), (-3, "3"));
        Assert.Equal(("Stay low", "1"), (played.Shown("Plan"), played.Shown("Seen")));
    }

    [Theory]
    [InlineData(Plan, "Open", null)]
    [InlineData(Thief, "me", null)]
    [InlineData(Thief, "me, game.players.where(p => p.Out)", null)]
    [InlineData(Plan, "if(game.After = 1, Trade, Open)", null)]
    [InlineData(Plan, "Opne", "has \"Opne\", which is no choice of Plan. Did you mean Open?")]
    [InlineData(Plan, "Open, Attack, Hide", "leaves fewer than two choices to vote for")]
    [InlineData(Thief, "Norht", "which is not a player")]
    [InlineData(Thief, "North, South, West, East", "leaves nobody to vote for")]
    [InlineData(Thief, "me, South, West", "leaves everybody only one player to vote for")]
    public void The_checker_reads_what_is_left_out(string variable, string left, string? problem)
    {
        var checks = Checks(With(variable, "yes", (80, left)));
        if (problem == null) Assert.DoesNotContain(checks, c => c.Message.Contains("Vote"));
        else Assert.Contains(checks, c => c.Message.Contains(problem));
    }

    [Theory]
    [InlineData("3", "choices", "has no choices to vote on")]
    [InlineData("3", "player", "can't hold a player")]
    [InlineData(Thief, "yesno", "can't hold it")]
    [InlineData(Plan, "player", "can't hold a player")]
    [InlineData(Plan, "yesno", "needs the choices Passed and Declined")]
    public void The_checker_says_what_cannot_hold_the_result(string variable, string on, string problem) =>
        Assert.Contains(Checks(With(variable, "yes", (79, on))), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains(problem));

    [Fact]
    public void The_checker_wants_the_choice_Tie_and_says_which_settings_do_nothing()
    {
        Assert.Contains(Checks(With(Plan, "yes").Replace(", {\"id\": 5, \"name\": \"Tie\"}", "")), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("needs the choice Tie as well"));
        Assert.Contains(Checks(With(Plan, "yes", (78, "passed"), (74, "no"))), c => c.Severity == CheckSeverityEnum.Tip &&
            c.Message.Contains("is on own choices, so \"As many yes as no\" and \"Who called it\" do nothing here"));
        Assert.Contains(Checks(With(Plan, "yes", (80, "Open")).Replace("Attack", "Passed").Replace("Hide", "Declined")), c => c.Message.Contains("asks for yes or no, so \"Nobody can vote for\" does nothing"));
        Assert.Empty(Checks(With(Plan, "game.Plan = Tie", (80, "Open"), (72, "1"))).Select(c => c.Message).Where(m => m.Contains("Call a Vote") || m.Contains("Plan")));
    }

    private static List<GameCheck> Checks(string game) => GameChecker.Check(
        System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    private static QuestionView Asked(TestGame game, int? viewer) =>
        Card_Game_Engine.Services.GameBroadcaster.Build(game.Room, viewer is { } player ? SeatUser.IdFor(player) : "watcher").Question!;
}

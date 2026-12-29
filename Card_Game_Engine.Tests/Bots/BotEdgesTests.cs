using System.Diagnostics;
using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: thinking bots where it is easy to go wrong: questions in the middle of a move, rooms that load another game, stopping.</summary>
public class BotEdgesTests
{
    private static readonly ThinkingBudget Enough = new(TimeSpan.FromMinutes(5), 60);

    private static Room Started(string json, bool start = true)
    {
        var room = new TestGame(json).Room;
        room.KeepsMemory = true;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id) { Level = "medium" });
        if (start) room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return room;
    }

    private static Judge OnlyEndings(Room room) => Judge.Practise(room, null, new[] { "0" }, TimeSpan.Zero, new Random(1), default);

    // North lays a card of the hand face down, then South is asked whether it is the King; who is right wins.
    private const string Bluff = """
        {
          "name": "Bluff", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"}, "1": {"id": 1, "visibility": 3}},
          "startingDeck": [{"value": 13, "suit": 1}, {"value": 2, "suit": 1}],
          "variables": [{"id": 1, "name": "Played", "type": 5, "scope": 0}, {"id": 2, "name": "King", "type": 1, "scope": 0, "initialValue": "false"}],
          "manualTriggers": [{"id": -1, "name": "Lay", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0]}]}],
          "rules": [{"description": "Lay", "triggers": [{"id": -1, "parameters": []}], "rules": [], "actions": [
            {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "1"}]},
            {"id": 15, "parameters": [{"id": 12, "value": "2"}, {"id": 27, "value": "Is it the King?"}, {"id": 16, "value": "South"}]},
            {"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 45, "value": "if((game.Played.first.Rank = 13) = game.King, South, North)"}]}]}]
        }
        """;

    [Fact]
    public void Asked_in_the_middle_of_a_move_it_does_not_know_which_cards_were_picked()
    {
        var thoughts = new[] { 13, 2 }.Select(rank =>
        {
            var room = Started(Bluff);
            var card = room.Grid[0].Cards.First(c => c.FaceValue == rank);
            var picks = new Card_Game_Engine.Engine.Picks.PickSet(new() { new() { Variable = 1, Cards = { new(card.Id, 0) } } });
            room.RuleService.FireAction(room.ManualTriggers[0], BotSeat.UserIdFor(-1), picks, "");
            Assert.True(room.RuleService.Asking?.Waiting.Contains(-2));
            return Thinker.Think(room, GameState.Capture(room), -2, OnlyEndings(room), Enough, new Random(4), default);
        }).ToList();
        Assert.All(thoughts, t => Assert.All(t.Options, o => Assert.InRange(o.Worth, 0.2, 0.8)));
        Assert.Equal(thoughts[0].Options.Select(o => o.Worth), thoughts[1].Options.Select(o => o.Worth));
        Assert.Equal(thoughts[0].Choice!.Answer, thoughts[1].Choice!.Answer);
    }

    [Fact]
    public void Asked_in_the_middle_of_its_own_move_it_knows_what_it_laid()
    {
        // (two cards lie there face down already, so the place alone doesn't tell)
        var json = Bluff.Replace("{\"id\": 16, \"value\": \"South\"}", "{\"id\": 16, \"value\": \"North\"}").Replace("game.King, South, North", "game.King, North, South")
            .Replace("\"startingDeck\": [", "\"startingDeck\": [{\"value\": 5, \"suit\": 2}, {\"value\": 6, \"suit\": 2}, ");
        foreach (var rank in new[] { 13, 2 })
        {
            var room = Started(json);
            foreach (var card in room.Grid[0].Cards.Where(c => c.Suit == 2).ToList())
                BotService.Perform(room, -1, new BotIntention(BotIntentionKindEnum.Move, "", 0, 1, (int)Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions.VisibilityOptionEnum.Cell, CardId: card.Id));
            var laid = room.Grid[0].Cards.First(c => c.FaceValue == rank);
            room.RuleService.FireAction(room.ManualTriggers[0], BotSeat.UserIdFor(-1), new(new() { new() { Variable = 1, Cards = { new(laid.Id, 0) } } }), "");
            var thought = Thinker.Think(room, GameState.Capture(room), -1, OnlyEndings(room), Enough, new Random(4), default);
            Assert.Equal((rank == 13 ? "true" : "false", 1.0), (thought.Choice!.Answer, thought.Options.Max(o => o.Worth)));
        }
    }

    // Both are asked at once for a number nobody may see; South wins when it is the same as North's.
    private const string Guessing = """
        {
          "name": "Guessing", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Pick", "type": 0, "scope": 1, "initialValue": "0", "min": 0, "max": 3, "visibility": {"audiences": [], "playerIds": [], "teamIds": []}}],
          "manualTriggers": [{"id": -1, "name": "Go", "visibleTo": [-1]}],
          "rules": [{"description": "Go", "triggers": [{"id": -1, "parameters": []}], "rules": [], "actions": [
            {"id": 15, "parameters": [{"id": 12, "value": "1"}, {"id": 27, "value": "Which one?"}, {"id": 29, "value": "every"}]},
            {"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 45, "value": "if(North.Pick = South.Pick, South, North)"}]}]}]
        }
        """;

    [Fact]
    public void All_asked_at_once_it_does_not_know_what_the_others_answered()
    {
        var thoughts = new[] { "1", "3" }.Select(answer =>
        {
            var room = Started(Guessing);
            room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
            Assert.Null(room.RuleService.Answer(-1, answer));
            return Thinker.Think(room, GameState.Capture(room), -2, OnlyEndings(room), Enough, new Random(4), default);
        }).ToList();
        Assert.Equal(4, thoughts[0].Options.Count);
        Assert.All(thoughts[0].Options, o => Assert.InRange(o.Worth, 0, 0.7));
        Assert.Equal(thoughts[0].Options.Select(o => o.Worth), thoughts[1].Options.Select(o => o.Worth));
    }

    [Theory]
    [InlineData(0, 1000, 500)]
    [InlineData(-20, 700, 3)]
    public void Asked_for_a_number_it_looks_at_the_whole_range_and_what_is_proposed(int low, int high, int proposed)
    {
        var room = Started(Guessing.Replace("\"initialValue\": \"0\", \"min\": 0, \"max\": 3", $"\"initialValue\": \"{proposed}\", \"min\": {low}, \"max\": {high}"));
        room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        var numbers = SeatOptions.Of(room, -2, new Random(1)).Select(o => int.Parse(o.Answer!)).ToList();
        Assert.InRange(numbers.Count, 40, SeatOptions.Most);
        Assert.Contains(proposed, numbers);
        Assert.Equal((low, high), (numbers.Min(), numbers.Max()));
        Assert.Contains(numbers, n => n > (low + high) / 2 + 100);
    }

    /// <summary>Many buttons that only pass the turn, and what the end says about who won.</summary>
    private static string Buttons(int count, string won) => $$"""
        {
          "name": "Buttons", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"}, {"id": 2, "name": "Moves", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{{string.Join(", ", Enumerable.Range(1, count).Select(i => $$"""{"id": {{-i}}, "name": "B{{i}}", "visibleTo": [-1, -2], "availableWhen": "game.Turn = me"}"""))}}],
          "rules": [{{string.Join(", ", Enumerable.Range(1, count).Select(i => $$"""
            {"description": "B{{i}}", "triggers": [{"id": {{-i}}, "parameters": []}], "rules": [], "actions": [
              {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}, {"id": 8, "parameters": [{"id": 12, "value": "1"}]}]}
            """))}},
            {"description": "Over", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Moves >= 6"}, {"id": 11, "value": "1"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}{{won}}]}]}]
        }
        """;

    [Fact]
    public void A_game_that_never_says_who_won_is_played_as_bots_always_did()
    {
        Thought Think(string won)
        {
            var room = Started(Buttons(3, won));
            var judge = Judge.Practise(room, room.Opening, null, TimeSpan.FromMinutes(1), new Random(1), default, games: 20);
            Assert.Equal((true, won == "" ? 0 : judge.Games), (judge.Practised, judge.Games));
            return BotLevels.Medium.For(judge).InSimulate.Choose(room, GameState.Capture(room), -1, judge, 1, new Random(1), default);
        }

        Assert.Null(Think("").Choice);
        var report = Simulator.Run(JsonSerializer.Deserialize<global::CreateGame>(Buttons(3, ""), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!,
            new SimulationOptions(20, 200, 60, Bots: "hard"));
        Assert.Equal(20, report.Finished);
        Assert.Contains("never says who won", report.BotsNote);
        Assert.NotNull(Think(""", {"id": 45, "value": "me"}""").Choice);
    }

    [Fact]
    public void With_more_to_do_than_time_it_is_not_always_the_same_that_is_never_tried()
    {
        var room = Started(Buttons(50, """, {"id": 45, "value": "game.players.random"}"""));
        var tried = new HashSet<int>();
        for (var i = 0; i < 12; i++)
            tried.UnionWith(Thinker.Think(room, GameState.Capture(room), -1, OnlyEndings(room), new ThinkingBudget(TimeSpan.FromMinutes(1), 24), new Random(i), default)
                .Options.Where(o => o.Games > 0).Select(o => o.Option.Intention!.ButtonId));
        Assert.True(tried.Count > 45, $"Only {tried.Count} of 50 were ever tried.");
    }

    // One hand of 20 cards; the only thing to do is to lay the three Kings.
    [Fact]
    public void Cards_that_are_hard_to_find_are_still_something_to_do()
    {
        var deck = string.Join(", ", Enumerable.Range(1, 3).Select(s => $$"""{"value": 13, "suit": {{s}} }""")
            .Concat(Enumerable.Range(1, 17).Select(i => $$"""{"value": {{i % 12 + 1}}, "suit": {{i % 4 + 1}} }""")));
        var room = Started($$"""
            {
              "name": "Meld", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
              "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}],
              "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"}, "1": {"id": 1, "visibility": 2} },
              "startingDeck": [{{deck}}],
              "variables": [{"id": 1, "name": "Meld", "type": 5, "scope": 0}],
              "manualTriggers": [{"id": -1, "name": "Lay", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0], "min": 3, "max": 3}],
                                  "readyWhen": "total(c => c.Rank, game.Meld) = 39"}],
              "rules": []
            }
            """);
        int missed = 0, found = 0;
        for (var i = 0; i < 60; i++)
        {
            room.Random = new Random(i);
            if (SeatOptions.Quick(room, -1) == null) missed++;
            room.Random = new Random(i);
            if (SeatOptions.Any(room, -1)) found++;
        }

        Assert.True(missed > 0, "The quick look always finds it: this game shows nothing.");
        Assert.True(found > 60 - missed, $"Found {found} times of 60, the quick look alone {60 - missed} times.");
    }

    /// <summary>
    /// v0.61: one card lies on each square and one click takes it. Every one of them is offered every time: a bot that misses
    /// the square that blocks loses a game it could hold.
    /// </summary>
    [Theory]
    [InlineData(9, 1, 1, 9)] // three in a row
    [InlineData(42, 1, 1, 42)] // four in a row
    [InlineData(9, 2, 2, 36)] // every two of nine
    [InlineData(5, 1, 5, 31)] // any of five
    [InlineData(100, 1, 1, SeatOptions.Most)] // more than are compared: some of them
    public void Every_card_a_button_may_take_is_offered(int squares, int min, int max, int offered)
    {
        var room = Started($$"""
            {
              "name": "Squares", "width": {{squares + 1}}, "height": 1, "startingPosition": {{squares}}, "modules": ["variables", "permissions"],
              "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}],
              "startingDeck": [{{string.Join(", ", Enumerable.Repeat("""{"value": 1, "suit": 1}""", squares))}}],
              "variables": [{"id": 1, "name": "Square", "type": 5, "scope": 0}],
              "manualTriggers": [{"id": -1, "name": "Mark", "visibleTo": [-1], "picks": [{"variable": 1, "from": [{{string.Join(", ", Enumerable.Range(0, squares))}}], "min": {{min}}, "max": {{max}} }]}],
              "rules": []
            }
            """);
        var stock = room.Grid[squares];
        for (var i = 0; i < squares; i++)
        {
            room.Grid[i].Cards.Add(stock.Cards[0]);
            stock.Cards.RemoveAt(0);
        }

        for (var seed = 0; seed < (squares > 50 ? 5 : 200); seed++)
        {
            var options = SeatOptions.Of(room, -1, new Random(seed));
            Assert.Equal(offered, options.Count);
            Assert.All(options, o => Assert.InRange(o.Intention!.Picks!.Total, min, max));
            Assert.Equal(offered, options.Select(o => string.Join(",", o.Intention!.Picks!.Groups[0].Cards.Select(c => c.From).Order())).Distinct().Count());
        }
    }

    /// <summary>v0.61: a button with hundreds of ways to use it leaves room for the others and for the moves.</summary>
    [Fact]
    public void A_button_with_hundreds_of_ways_hides_nothing_else()
    {
        var room = Started($$"""
            {
              "name": "Crowd", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
              "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}],
              "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"} },
              "startingDeck": [{{string.Join(", ", Enumerable.Range(1, 13).Select(i => $$"""{"value": {{i}}, "suit": 1}"""))}}],
              "variables": [{"id": 1, "name": "Cards", "type": 5, "scope": 0}],
              "manualTriggers": [
                {"id": -1, "name": "Pass", "visibleTo": [-1]},
                {"id": -2, "name": "Throw three", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0], "min": 3, "max": 3}]},
                {"id": -3, "name": "Throw one", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0], "min": 1, "max": 1}]}],
              "rules": []
            }
            """);
        for (var seed = 0; seed < 20; seed++)
        {
            var ways = SeatOptions.Of(room, -1, new Random(seed)).CountBy(o => o.Intention!.ButtonId).ToDictionary();
            Assert.Equal((1, SeatOptions.Most - 14, 13), (ways[-1], ways[-2], ways[-3]));
        }
    }

    /// <summary>v0.61: options come without words (a bot asks for them thousands of times); the one it takes is told in words.</summary>
    [Fact]
    public void What_a_bot_means_to_do_is_told_in_words()
    {
        var room = Started("""
            {
              "name": "Words", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "North"}],
              "grid": {"0": {"id": 0, "label": "Stock", "visibility": 2}, "1": {"id": 1, "label": "Pile", "visibility": 2} },
              "startingDeck": [{"value": 1, "suit": 1}],
              "variables": [{"id": 1, "name": "Cards", "type": 5, "scope": 0}],
              "manualTriggers": [
                {"id": -1, "name": "Pass", "visibleTo": [-1]},
                {"id": -2, "name": "Throw", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0], "min": 1, "max": 1}]}],
              "rules": []
            }
            """);
        var options = SeatOptions.Of(room, -1, new Random(1)).Select(o => o.Intention!).ToList();
        Assert.All(options, o => Assert.Equal("", o.Text));
        var told = options.Select(o => BotService.Told(room, o)).ToList();
        Assert.Contains("Press \"Pass\"", told);
        Assert.Contains(told, t => t.StartsWith("\"Throw\" with 1 card from Stock"));
        Assert.Contains(told, t => t.StartsWith("Move ") && t.Contains(" from Stock (cell 0) to Pile (cell 1)"));
    }

    /// <summary>v0.61: "any cards up to 5 together" is ready with none picked. A person can still pick, and so does a bot.</summary>
    [Theory]
    [InlineData(0, 7)] // a button: none, 1, 2, 3, 4, 1+2, 1+3
    [InlineData(1, 6)] // started with a click on a card: at least that one
    public void What_is_ready_with_nothing_picked_can_still_be_picked(int startsWith, int offered)
    {
        var room = Started($$"""
            {
              "name": "Few", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
              "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}],
              "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"} },
              "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}],
              "variables": [{"id": 1, "name": "Cards", "type": 5, "scope": 0}],
              "manualTriggers": [{"id": -1, "name": "Throw", "visibleTo": [-1], "startsWith": {{startsWith}}, "alwaysConfirm": true,
                                  "picks": [{"variable": 1, "from": [0], "min": 0, "max": 4}], "readyWhen": "total(c => c.Rank, game.Cards) < 5"}],
              "rules": []
            }
            """);
        Assert.Equal(offered, SeatOptions.Of(room, -1, new Random(1)).Count);
        room.ManualTriggers[0].AlwaysConfirm = false; // (done by itself with the first card)
        Assert.Equal(startsWith == 0 ? 5 : 4, SeatOptions.Of(room, -1, new Random(1)).Count);
        Assert.Contains(Enumerable.Range(0, 20), s => SeatOptions.Quick(room, -1) is { Picks.Total: 1 });
    }

    /// <summary>Far too many to go through (any of twenty cards): some different ones, and quickly.</summary>
    [Fact]
    public void Too_many_selections_are_drawn_at_random()
    {
        var room = Started($$"""
            {
              "name": "Any", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
              "permissions": {"denyByDefault": true, "entries": []},
              "players": [{"id": -1, "role": "North"}],
              "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"} },
              "startingDeck": [{{string.Join(", ", Enumerable.Range(0, 20).Select(i => $$"""{"value": {{i % 12 + 1}}, "suit": {{i % 4 + 1}} }"""))}}],
              "variables": [{"id": 1, "name": "Cards", "type": 5, "scope": 0}],
              "manualTriggers": [{"id": -1, "name": "Throw", "visibleTo": [-1], "picks": [{"variable": 1, "from": [0], "min": 1, "max": 20}]}],
              "rules": []
            }
            """);
        Assert.InRange(SeatOptions.Of(room, -1, new Random(1)).Count, 10, SeatOptions.Most);
    }

    [Fact]
    public void Another_game_in_the_room_leaves_the_pretend_games_alone()
    {
        var room = Started(Bluff);
        var pretend = room.Pretend(new Random(1));
        var rules = pretend.Rules.Select(r => r.Description).ToList();
        room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(Buttons(4, ""), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        Assert.Equal(5, room.Rules.Count);
        Assert.Equal(rules, pretend.Rules.Select(r => r.Description));
    }

    [Fact]
    public async Task A_practice_that_went_wrong_is_not_kept()
    {
        var room = Started(Bluff.Replace("\"Bluff\"", "\"Bluff once\""));
        room.Rules.Add(null!); // (whatever it is that goes wrong)
        var judge = await BotThinking.JudgeOf(room, GameState.Capture(room));
        Assert.False(judge.Practised, "This practice was meant to fail.");
        Assert.Same(judge, await BotThinking.JudgeOf(room, GameState.Capture(room))); // not again at every move

        room.Rules.Remove(null!);
        room.Judge = null; // the next game in this room, or another room
        Assert.True((await BotThinking.JudgeOf(room, GameState.Capture(room))).Games > 0);
    }

    [Fact]
    public void Stop_ends_simulate_also_while_the_bots_still_practise()
    {
        var file = Path.Combine(Simulation.LibraryGamesTests.Folder(), "rummy-51.json");
        var game = JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var watch = Stopwatch.StartNew();
        Simulator.Run(game, new SimulationOptions(10, 2000, 100, Bots: "medium"), stop.Token);
        // (the practice of this game takes far longer, and the run would end by itself only after 100 seconds)
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"It went on for {watch.Elapsed.TotalSeconds:0} seconds.");
    }

    // What each turn does can be heard and seen: a sound, a message, a card that burns
    private const string Loud = """
        {
          "name": "Loud", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "grid": {"0": {"id": 0, "visibility": 3}, "1": {"id": 1, "visibility": 3}},
          "startingDeck": [{"value": 13, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Take", "visibleTo": [-1, -2]}],
          "rules": [{"description": "Take", "triggers": [{"id": -1, "parameters": []}], "rules": [], "actions": [
            {"id": 20, "parameters": [{"id": 42, "value": "coin"}]},
            {"id": 10, "parameters": [{"id": 9, "value": "{me} takes one"}, {"id": 42, "value": "bell"}]},
            {"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}, {"id": 0, "value": "1"}, {"id": 31, "value": "3"}]}]}]
        }
        """;

    [Fact]
    public void Nobody_hears_or_reads_a_pretend_game()
    {
        var room = Started(Loud);
        room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        Assert.Equal((1, 1), (room.PendingSounds.Count, room.PendingMessages.Count)); // (the game does say it)
        room.PendingSounds.Clear();
        room.PendingMessages.Clear();

        var pretend = new PretendGame(room, new Random(1));
        GameState.Capture(room).Restore(pretend.Room);
        Assert.True(pretend.Play(-1, 3, default) > 0);
        Assert.True(pretend.Room.Grid[1].Cards.Count > room.Grid[1].Cards.Count);
        Assert.All(new[] { pretend.Room, room }, r => Assert.Equal((0, 0), (r.PendingSounds.Count, r.PendingMessages.Count)));
    }

    [Fact]
    public void A_guessed_card_brings_along_what_is_behind_it()
    {
        var room = Started(Loud);
        (room.Grid[0].Cards[0].Behind, room.Grid[0].Cards[0].ShowName) = ("none", false);
        var behind = room.Grid[0].Cards.ToDictionary(c => c.Id, c => (c.Behind, c.ShowName));
        var pretend = new PretendGame(room, new Random(1));
        for (var i = 0; i < 10; i++)
        {
            GameState.Capture(room).Restore(pretend.Room);
            Guess.Deal(pretend.Room, -1, null, new Random(i));
            Assert.All(pretend.Room.Grid[0].Cards, c => Assert.Equal(behind[c.Id], (c.Behind, c.ShowName)));
        }
    }
}

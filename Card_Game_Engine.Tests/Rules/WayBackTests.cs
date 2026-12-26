using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Tests.Effects;
using Card_Game_Engine.Tests.Timers;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>v0.59: a question's Back button: where it leads, when it is gone, and who has it.</summary>
public class WayBackTests
{
    private const int Hand = 0, Theirs = 1, Table = 2, Deck = 3;

    internal static JsonObject Step(ActionEnum action, params (P Id, string Value)[] settings) => new()
    {
        ["id"] = (int)action, ["parameters"] = new JsonArray(settings.Select(s => (JsonNode)new JsonObject { ["id"] = (int)s.Id, ["value"] = s.Value }).ToArray()),
    };

    private static JsonObject Ask(string variable, params (P, string)[] more) => Step(ActionEnum.Ask, new (P, string)[] { (P.Variable, variable), (P.Back, "yes") }.Concat(more).ToArray());

    /// <summary>"Which card?" of the player's own hand, into a variable nobody reads.</summary>
    private static JsonObject AskCard(params (P, string)[] more) => Ask("4", more.Any(m => m.Item1 == P.Cards) ? more : more.Append((P.Cards, "0")).ToArray());

    /// <summary>"Which kind?", into a variable everybody reads.</summary>
    private static JsonObject AskKind(params (P, string)[] more) => Ask("10", more);

    private static JsonObject Lay => Step(ActionEnum.MoveCard, (P.FromPosition, "game.Attacker"), (P.ToPosition, "2"));
    private static JsonObject If(string condition, params JsonObject[] steps) => new() { ["rule"] = Rule(new JsonObject { ["id"] = 8, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 13, ["value"] = condition }) }, steps) };
    private static JsonObject Rule(JsonObject trigger, params JsonObject[] steps) => new() { ["triggers"] = new JsonArray(trigger), ["actions"] = new JsonArray(steps.Select(s => s.DeepClone()).ToArray()), ["rules"] = new JsonArray() };
    private static JsonObject Pressed(params JsonObject[] steps) => Rule(new JsonObject { ["id"] = -1, ["parameters"] = new JsonArray() }, steps);

    /// <summary>Two cards in seat 1's hand, one in seat 2's, one on the table, one in the deck. "a" sits on seat 1, "b" on seat 2.</summary>
    internal static (TestGame Game, TimerTests.Wall Wall) Game(params JsonObject[] rules) => Game(null, rules);

    /// <param name="change">Changes the game's file first.</param>
    private static (TestGame Game, TimerTests.Wall Wall) Game(Action<JsonObject>? change, params JsonObject[] rules)
    {
        var game = (JsonObject)JsonNode.Parse(EffectTests.Small)!;
        game["allowUndo"] = true;
        game["startingDeck"]!.AsArray().Add(JsonNode.Parse("""{"value": 9, "suit": 2}"""));
        foreach (var variable in new[]
                 {
                     """{"id": 10, "name": "Kind", "scope": 0, "type": 2, "initialValue": "1", "visibility": {"audiences": [0]}, "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}]}""",
                     """{"id": 11, "name": "Hidden", "scope": 0, "type": 0, "initialValue": "5", "visibility": {"audiences": []}}""",
                     """{"id": 12, "name": "Shown", "scope": 0, "type": 0, "initialValue": "0", "visibility": {"audiences": [0]}}""",
                     """{"id": 13, "name": "Order", "scope": 0, "type": 4, "initialValue": "-1,-2", "visibility": {"audiences": []}}""",
                 }) game["variables"]!.AsArray().Add(JsonNode.Parse(variable));
        game["timers"] = JsonNode.Parse("""[{"id": 1, "name": "Think", "time": 10}, {"id": 2, "name": "Clock", "time": 60}]""");
        game["manualTriggers"] = JsonNode.Parse("""[{"id": -1, "name": "Attack", "visibleTo": [-1, -2]}, {"id": -2, "name": "Nothing", "visibleTo": [-1, -2]}]""");
        game["rules"] = new JsonArray(rules.Select(r => (JsonNode)r.DeepClone()).ToArray());
        change?.Invoke(game);
        var wall = new TimerTests.Wall();
        var made = new TestGame(game.ToJsonString(), () => wall.Now);
        var room = made.Room;
        void Lay(int to, int count)
        {
            room.Grid[to].Cards.AddRange(room.Grid[Deck].Cards.Take(count));
            room.Grid[Deck].Cards.RemoveRange(0, count);
        }
        room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = "a", PlayerId = -1 });
        room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = "b", PlayerId = -2 });
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Lay(Hand, 2); Lay(Theirs, 1); Lay(Table, 1);
        room.Timers.Time.Go(wall.Now);
        return (made, wall);
    }

    private static void Press(TestGame game, int button = -1, string user = "a") => game.Room.RuleService.FireTriggerIfFound(button, user);
    private static bool Back(TestGame game, int player = -1) => game.Room.RuleService.MayGoBack(player);
    private static string Lie(TestGame game) => string.Join(" | ", game.Room.Grid.Select(cell => string.Join(",", cell.Cards.Select(c => c.Id))));
    private static string? Read(TestGame game, int? viewer, string variable) => game.Room.GetScores(viewer).FirstOrDefault(v => v.Name == variable)?.Display;

    [Fact]
    public void Back_leads_to_the_question_before_and_then_to_the_table_as_it_was()
    {
        var (game, _) = Game(Pressed(AskCard(), AskKind(), Lay));
        var room = game.Room;
        var before = Lie(game);
        Press(game);
        Assert.True(Back(game));
        Assert.Null(room.RuleService.Answer(-1, "2"));
        Assert.Equal(10, room.RuleService.Asking!.VariableId);
        Assert.True(Back(game));

        Assert.Null(room.RuleService.GoBack(-1));
        Assert.Equal((4, ""), (room.RuleService.Asking!.VariableId, room.VariableValues.Get(4, VariableStore.GameOwner)));
        Assert.Null(room.RuleService.GoBack(-1));
        Assert.Equal((false, before), (room.IsPaused, Lie(game)));
        Assert.True(room.IsManualTriggerAvailable(room.ManualTriggers[0], -1));
        Assert.Null(room.LastUndo); // (nothing is left of the button that was taken back)

        // and once more, to the end: another card, and the rule goes on
        Press(game);
        var chosen = room.Grid[Hand].Cards[0].Id;
        room.RuleService.Answer(-1, "2");
        room.RuleService.GoBack(-1);
        room.RuleService.Answer(-1, "1");
        room.RuleService.Answer(-1, "2");
        Assert.False(room.IsPaused);
        Assert.Contains(room.Grid[Table].Cards, c => c.Id == chosen);
        Assert.Equal("Blue", game.Shown("Kind"));
    }

    [Fact]
    public void Without_the_setting_there_is_no_back()
    {
        var (game, _) = Game(Pressed(Step(ActionEnum.Ask, (P.Variable, "4"), (P.Cards, "0")), Lay));
        Press(game);
        Assert.False(Back(game));
        Assert.NotNull(game.Room.RuleService.GoBack(-1));
        Assert.True(game.Room.IsAsking);
        Assert.False(game.Room.AsksWithBack);
    }

    public static readonly TheoryData<string, bool> Steps = new()
    {
        { "card moved", false }, { "message", false }, { "a value the others read", false }, { "timer", false }, { "shuffle", false },
        { "sorted", false }, { "a card's value", false }, { "chance", false }, { "a hidden value", true }, { "nothing", true },
    };

    [Theory]
    [MemberData(nameof(Steps))]
    public void It_is_there_only_while_nothing_has_happened_that_anybody_saw(string what, bool stays)
    {
        var step = what switch
        {
            "card moved" => Step(ActionEnum.MoveCard, (P.FromPosition, "3"), (P.ToPosition, "2"), (P.CardCount, "1")),
            "message" => Step(ActionEnum.ShowMessage, (P.Value, "Hello")),
            "a value the others read" => Step(ActionEnum.SetVariable, (P.Variable, "12"), (P.Value, "1")),
            "timer" => Step(ActionEnum.StartTimer, (P.Timer, "2")),
            "shuffle" => Step(ActionEnum.ShuffleDeck, (P.AtPositions, "3")),
            "sorted" => Step(ActionEnum.SortCards, (P.AtPositions, "0")),
            "a card's value" => Step(ActionEnum.SetVariable, (P.Variable, "1"), (P.AtPositions, "0"), (P.Value, "1")),
            "chance" => Step(ActionEnum.ChangePlayerList, (P.Variable, "13"), (P.Operation, "4")),
            "a hidden value" => Step(ActionEnum.SetVariable, (P.Variable, "11"), (P.Value, "1")),
            _ => If("cards(0) = 0", Step(ActionEnum.ShowMessage, (P.Value, "Hello"))),
        };
        var (game, _) = Game(Pressed(step, AskCard(), Lay));
        Press(game);
        Assert.True(game.Room.IsAsking);
        Assert.Equal(stays, Back(game));
        if (!stays) return;
        game.Room.RuleService.GoBack(-1);
        Assert.Equal("5", game.Shown("Hidden"));
    }

    [Theory]
    [InlineData("{cell(1).top.name}?", null, false)] // the question tells a card of the other hand
    [InlineData("{cell(0).top.name}?", null, true)]
    [InlineData("Which?", "cell(1).top.Rank > 0", false)] // that it is asked tells something of it
    [InlineData("Which?", "game.Hidden = 5", false)]
    [InlineData("Which?", "cell(2).top.Rank > 0", true)]
    public void What_the_player_cannot_see_is_not_looked_up_for_free(string text, string? condition, bool stays)
    {
        var ask = AskKind((P.Question, text));
        var (game, _) = Game(Pressed(condition == null ? ask : If(condition, ask)));
        Press(game);
        Assert.True(game.Room.IsAsking);
        Assert.Equal(stays, Back(game));
    }

    [Fact]
    public void A_value_the_player_cannot_read_is_not_what_the_question_starts_at()
    {
        // (its value now is a secret: the question starts where the variable starts; without Back all is as it was)
        foreach (var (back, starts) in new[] { ("yes", "5"), ("no", "8") })
        {
            var (game, _) = Game(Pressed(Step(ActionEnum.Ask, (P.Variable, "11"), (P.Back, back))));
            game.Room.VariableValues.Set(11, VariableStore.GameOwner, "8");
            Press(game);
            Assert.Equal((starts, back == "yes"), (game.Room.RuleService.Asking!.Defaults[-1], Back(game)));
        }
    }

    [Fact]
    public void A_question_that_shows_a_hidden_card_has_no_back()
    {
        bool Asked(params (P, string)[] settings)
        {
            var (game, _) = Game(Pressed(AskCard(settings)));
            Press(game);
            Assert.True(game.Room.IsAsking);
            return Back(game);
        }

        Assert.False(Asked((P.Cards, "3"), (P.VisibleTo, "-1"))); // looks at the deck
        Assert.True(Asked((P.Cards, "3"))); // chooses one of the backs
        Assert.True(Asked((P.Cards, "0, 2")));
        Assert.False(Asked((P.Cards, "0"), (P.VisibleTo, "-2"))); // the other would have seen the hand
    }

    [Fact]
    public void An_answer_that_may_be_taken_back_is_told_to_nobody_yet()
    {
        var (game, _) = Game(Pressed(AskKind(), AskCard(), Lay));
        Press(game);
        game.Room.RuleService.Answer(-1, "2");
        Assert.Equal(("Blue", "Red", "Red"), (Read(game, -1, "Kind"), Read(game, -2, "Kind"), Read(game, null, "Kind")));
        game.Room.RuleService.Answer(-1, "1");
        Assert.Equal(("Blue", "Blue", "Blue"), (Read(game, -1, "Kind"), Read(game, -2, "Kind"), Read(game, null, "Kind")));
    }

    [Fact]
    public void A_rule_that_reacts_to_the_answer_ends_the_way_back()
    {
        var reacts = Rule(new JsonObject { ["id"] = 8, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 13, ["value"] = "game.Kind = Blue" }) }, Step(ActionEnum.ShowMessage, (P.Value, "Blue!")));
        foreach (var (answer, stays) in new[] { ("2", false), ("1", true) })
        {
            // (what the answer sets off runs after this rule: the second question is asked by a rule after it)
            var second = Rule(new JsonObject { ["id"] = 8, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 13, ["value"] = "game.Hidden = 7" }) }, AskCard());
            var (game, _) = Game(Pressed(AskKind(), Step(ActionEnum.SetVariable, (P.Variable, "11"), (P.Value, "7"))), reacts, second);
            Press(game);
            game.Room.RuleService.Answer(-1, answer);
            Assert.Equal(4, game.Room.RuleService.Asking!.VariableId);
            Assert.Equal(stays, Back(game));
        }
    }

    [Fact]
    public void Only_the_player_whose_button_it_was_goes_back()
    {
        var (game, _) = Game(Pressed(AskKind((P.Player, "Seat 2")), AskCard((P.Player, "Seat 1")), Lay));
        Press(game);
        Assert.Equal((false, false), (Back(game), Back(game, -2)));
        Assert.NotNull(game.Room.RuleService.GoBack(-2));
        Assert.Null(game.Room.RuleService.Answer(-2, "2"));
        Assert.Equal(new[] { -1 }, game.Room.RuleService.Asking!.Waiting);
        Assert.False(Back(game)); // the other's answer isn't seat 1's to take back

        // every player answers their own: nobody goes back
        (game, _) = Game(Pressed(Ask("2", (P.AnsweredBy, "every"))));
        Press(game);
        Assert.Equal((false, false), (Back(game), Back(game, -2)));

        // no button and no move led here
        (game, _) = Game(Rule(new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() }, AskKind((P.Player, "Seat 1"))));
        Assert.True(game.Room.IsAsking);
        Assert.False(Back(game));
    }

    [Theory]
    [InlineData(Table, Theirs, true)]
    [InlineData(Deck, Hand, false)] // a card drawn is seen
    [InlineData(Hand, Table, false)] // a card played is seen by the others
    [InlineData(Table, Deck, true)]
    [InlineData(Hand, Deck, true)]
    public void A_move_is_taken_back_unless_it_showed_somebody_a_card(int from, int to, bool stays)
    {
        var asks = Rule(new JsonObject { ["id"] = 8, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 13, ["value"] = "cards(0) != 2 or cards(2) != 1" }) }, AskKind());
        var (game, _) = Game(asks);
        var before = Lie(game);
        game.Room.RuleService.ProcessActions(new() { BotService.HandMove(from, to, 0, game.Room.Grid[from].Cards[0].Id) }, "a");
        Assert.True(game.Room.IsAsking);
        Assert.NotEqual(before, Lie(game));
        Assert.Equal(stays, Back(game));
        if (!stays) return;
        Assert.Null(game.Room.RuleService.GoBack(-1));
        Assert.Equal((before, false), (Lie(game), game.Room.IsPaused));
    }

    [Fact]
    public void Going_back_gives_no_time_back()
    {
        double Left(TestGame game, int timer) => game.Room.Timers.Of(timer, null)!.LeftAt(game.Room.Timers.Time.Now) / 1000;
        var limit = (P.TimeLimit, "1");
        var (game, wall) = Game(Rule(new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() }, Step(ActionEnum.StartTimer, (P.Timer, "2"))),
            Pressed(AskCard(limit), AskKind(limit), Lay));
        void Pass(double seconds) => TimerTests.Pass(game, wall, seconds);

        Press(game);
        Pass(6);
        Assert.Null(game.Room.RuleService.GoBack(-1));
        Assert.Null(game.Room.Timers.Of(1, null));
        Assert.Equal(54, Left(game, 2), 1); // the clock went on all the time
        Pass(5);
        Press(game, -2); // (a button that does nothing changes nothing)
        Press(game);
        Assert.Equal((4, 49), (Left(game, 1), Left(game, 2)));

        // the second question has its own time, the first what was left of it
        game.Room.RuleService.Answer(-1, "1");
        Pass(7);
        Assert.Equal(3, Left(game, 1), 1);
        game.Room.RuleService.GoBack(-1);
        Assert.Equal(4, Left(game, 1), 1);
        game.Room.RuleService.Answer(-1, "1");
        Assert.Equal(3, Left(game, 1), 1);
        game.Room.RuleService.Answer(-1, "1");
        Assert.False(game.Room.IsAsking);

        // once the game went on a question has all its time again
        Press(game);
        Assert.Equal(10, Left(game, 1), 1);
        // and what the time decided is nobody's to take back
        Pass(10);
        Assert.Equal(10, game.Room.RuleService.Asking!.VariableId);
        Assert.False(Back(game));
    }

    [Fact]
    public void Bots_are_never_offered_it()
    {
        var (game, _) = Game(Pressed(AskCard(), AskKind(), Lay));
        var room = game.Room;
        room.UserPlayerAssociations.RemoveAll(u => u.PlayerId == -1);
        room.Bots.Add(new BotSeat(-1) { Level = "easy" });
        Press(game, -1, BotSeat.UserIdFor(-1));
        Assert.False(Back(game));

        // the person leaves while the question is open, and a bot plays on; then the person is back
        (game, _) = Game(Pressed(AskCard(), AskKind(), Lay));
        room = game.Room;
        Press(game);
        Assert.True(Back(game));
        var person = room.UserPlayerAssociations.Single(u => u.PlayerId == -1);
        room.UserPlayerAssociations.Remove(person);
        Assert.False(Back(game));
        Assert.NotNull(room.RuleService.GoBack(-1));
        room.UserPlayerAssociations.Add(person);
        Assert.True(Back(game));
        Assert.Null(room.RuleService.GoBack(-1));

        // a game a bot plays ahead from the open question has none either
        Press(game);
        var pretend = room.Pretend(new Random(1));
        GameState.Capture(room).Restore(pretend);
        Assert.True(pretend.IsAsking);
        Assert.False(pretend.RuleService.MayGoBack(-1));
    }

    [Fact]
    public void The_browser_of_the_player_who_may_is_told_also_after_a_reload()
    {
        var (game, _) = Game(Pressed(AskCard(), AskKind(), Lay));
        Press(game);
        QuestionView Sent(string user) => GameBroadcaster.Build(game.Room, user).Question!;
        Assert.Equal((true, false, false), (Sent("a").Back, Sent("b").Back, Sent("nobody").Back));
        Assert.True(Sent("a").Back);
        var number = Sent("a").Number;
        game.Room.RuleService.Answer(-1, "1", number);
        // a Back pressed twice, or for the question before, does nothing
        Assert.Null(game.Room.RuleService.GoBack(-1, number));
        Assert.Equal(10, game.Room.RuleService.Asking!.VariableId);
        Assert.Null(game.Room.RuleService.GoBack(-1, Sent("a").Number));
        Assert.Null(game.Room.RuleService.GoBack(-1, number));
        Assert.Equal(4, game.Room.RuleService.Asking!.VariableId);
        Assert.NotEqual(number, Sent("a").Number);
    }

    [Fact]
    public void A_rule_that_finishes_first_goes_back_too()
    {
        var rule = Pressed(AskKind(), AskCard(), Lay);
        rule["finishFirst"] = true;
        var (game, _) = Game(rule);
        Press(game);
        game.Room.RuleService.Answer(-1, "2");
        Assert.True(Back(game));
        game.Room.RuleService.GoBack(-1);
        game.Room.RuleService.Answer(-1, "2");
        game.Room.RuleService.Answer(-1, "1");
        Assert.Equal((false, "Blue", 2), (game.Room.IsPaused, game.Shown("Kind"), game.Room.Grid[Table].Cards.Count));
    }

    // ---- the checker and the code form

    private static string Json(params JsonObject[] rules)
    {
        var (game, _) = Game();
        var file = (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(game.Room.SavedGame, new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
        file["rules"] = new JsonArray(rules.Select(r => (JsonNode)r.DeepClone()).ToArray());
        return file.ToJsonString();
    }

    private static List<GameCheck> Said(params JsonObject[] rules) => GameChecker
        .Check(JsonSerializer.Deserialize<global::CreateGame>(Json(rules), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!)
        .Where(c => c.Message.Contains("Back button")).ToList();

    [Fact]
    public void The_checker_says_where_it_can_never_show_and_why()
    {
        var message = Step(ActionEnum.ShowMessage, (P.Value, "Hello"));
        var trigger = new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() };
        void Never(string why, string at, params JsonObject[] rules)
        {
            var said = Assert.Single(Said(rules));
            Assert.Contains(why, said.Message);
            Assert.Equal((at, CheckSeverityEnum.Warning), (said.At, said.Severity));
        }

        Never("\"Show Message\" comes before it", "/rules/0/actions/1/parameters/1", Pressed(message, AskKind()));
        Never("comes before it", "/rules/0/actions/1/rule/actions/0/parameters/1", Pressed(message, If("cards(0) = 2", AskKind())));
        Never("the others read", "/rules/0/actions/1/parameters/1", Pressed(Step(ActionEnum.SetVariable, (P.Variable, "12"), (P.Value, "1")), AskKind()));
        Never("no button or move", "/rules/0/actions/0/parameters/1", Rule(trigger, AskKind((P.Player, "Seat 1"))));
        Never("a free look", "/rules/0/actions/0/parameters/1", Pressed(AskCard((P.Cards, "3"), (P.VisibleTo, "-1"))));
        Never("Hidden, which players can't read", "/rules/0/actions/0/rule/actions/0/parameters/1", Pressed(If("game.Hidden = 5", AskKind())));
        Never("Write another Default", "/rules/0/actions/0/parameters/1", Pressed(AskKind((P.Default, "if(game.Hidden > 3, 2, 1)"))));

        // it may show, so nothing is said; and the engine says the same of each
        foreach (var rule in new[]
                 {
                     Pressed(AskCard(), AskKind(), Lay), Pressed(Step(ActionEnum.SetVariable, (P.Variable, "11"), (P.Value, "1")), Ask("11")),
                     Pressed(If("cards(0) = 0", message), AskKind()), Pressed(If("game.Hidden = 1 or cards(0) = 2", AskCard())),
                 }) Assert.Empty(Said(rule));
        foreach (var rule in new[] { Pressed(message, AskKind()), Pressed(If("game.Hidden = 5", AskKind())), Pressed(AskKind((P.Default, "if(game.Hidden > 3, 2, 1)"))), Pressed(AskCard((P.Cards, "3"), (P.VisibleTo, "-1"))) })
        {
            var (game, _) = Game(rule);
            Press(game);
            Assert.Equal((true, false), (game.Room.IsAsking, Back(game)));
        }
    }

    [Fact]
    public void What_the_buttons_own_condition_says_is_no_secret()
    {
        var file = (JsonObject)JsonNode.Parse(Json(Pressed(If("game.Hidden = 5", AskKind()))))!;
        file["manualTriggers"]![0]!["availableWhen"] = "game.Hidden = 5";
        var game = new TestGame(file.ToJsonString());
        game.Room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = "a", PlayerId = -1 });
        game.Room.RuleService.FireTriggerIfFound(0);
        Press(game);
        Assert.True(Back(game));
        Assert.DoesNotContain(GameChecker.Check(file.Deserialize<global::CreateGame>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!), c => c.Message.Contains("Back button"));
    }

    // ---- the time of its questions

    private static readonly (P, string) Limit = (P.TimeLimit, "1");
    private static JsonObject Say(string text) => Step(ActionEnum.ShowMessage, (P.Value, text));

    /// <summary>Takes 1 from the value nobody reads (5 at the start).</summary>
    private static JsonObject Hide => Step(ActionEnum.ChangeVariable, (P.Variable, "11"), (P.Value, "-1"));

    /// <summary>Starts when a timer has so many seconds left.</summary>
    private static JsonObject AtLeft(string timer, string left, params JsonObject[] steps) =>
        Rule(new JsonObject { ["id"] = 13, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 70, ["value"] = timer }, new JsonObject { ["id"] = 87, ["value"] = left }) }, steps);

    private static JsonObject AtEnd(string timer, params JsonObject[] steps) =>
        Rule(new JsonObject { ["id"] = 12, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 70, ["value"] = timer }) }, steps);

    private static double? SecondsLeft(TestGame game) => game.Room.Timers.Of(1, null) is { } timer ? Math.Round(timer.LeftAt(game.Room.Timers.Time.Now) / 1000, 1) : null;

    /// <summary>Thinking, going back and pressing again: 10 seconds stay 10 seconds, whatever a rule does at a moment of the clock.</summary>
    [Theory]
    [InlineData("a warning")]
    [InlineData("a value changes")]
    public void A_rule_at_a_clocks_moment_gives_no_time_back(string what)
    {
        var (game, wall) = Game(Pressed(AskCard(Limit), AskKind(Limit)), AtLeft("1", "5", what == "a warning" ? Say("Hurry") : Hide));
        var rules = game.Room.RuleService;
        int thought = 0;
        for (var round = 0; round < 20; round++)
        {
            Press(game);
            for (var i = 0; i < 6 && rules.Asking?.VariableId == 4; i++, thought++) TimerTests.Pass(game, wall, 1);
            if (rules.Asking?.VariableId != 4) break; // the time of the first question is over
            rules.Answer(-1, "1");
            TimerTests.Pass(game, wall, 6);
            for (var i = 0; i < 2; i++)
            {
                Assert.Null(rules.GoBack(-1));
                rules.TellTimerEnds();
            }

            Assert.False(game.Room.IsAsking);
        }

        Assert.Equal(10, thought);
    }

    [Fact]
    public void Nor_does_the_end_of_another_timer_but_somebodys_move_does()
    {
        var (game, wall) = Game(Rule(new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() }, Step(ActionEnum.StartTimer, (P.Timer, "2"), (P.Player, "Seat 1"), (P.Seconds, "8"))),
            Pressed(AskCard(Limit)), AtEnd("2", Hide), Rule(new JsonObject { ["id"] = -2, ["parameters"] = new JsonArray() }, Say("Mine")));
        void ThinkAndGoBack(int seconds)
        {
            Press(game);
            TimerTests.Pass(game, wall, seconds);
            Assert.Null(game.Room.RuleService.GoBack(-1));
        }

        ThinkAndGoBack(6);
        TimerTests.Pass(game, wall, 3); // the other timer ends, and its rule runs for the same player
        Assert.Equal((0, "4"), (game.Room.Timers.All.Count, game.Room.VariableValues.Get(11, VariableStore.GameOwner)));
        Press(game);
        Assert.Equal(4, SecondsLeft(game));
        game.Room.RuleService.GoBack(-1);
        Press(game, -2, "b"); // the game went on
        Press(game);
        Assert.Equal(10, SecondsLeft(game));
    }

    /// <summary>What was told before the player went back isn't told again: a warning is heard once, points are taken once.</summary>
    [Fact]
    public void A_moment_that_has_passed_comes_once_however_often_the_player_goes_back()
    {
        var (game, wall) = Game(Pressed(AskCard(Limit), AskKind()), AtLeft("1", "5", Say("Hurry")), AtLeft("1", "5", Hide), AtLeft("1", "2", Say("Now!")));
        var rules = game.Room.RuleService;
        int Said(string text) => game.Room.PendingMessages.Count(m => m.Text == text);
        Press(game);
        TimerTests.Pass(game, wall, 6);
        for (var i = 0; i < 3; i++)
        {
            rules.Answer(-1, "1"); rules.TellTimerEnds();
            Assert.Null(rules.GoBack(-1)); rules.TellTimerEnds();
            Assert.Equal((4, 1), (SecondsLeft(game), Said("Hurry")));
        }

        TimerTests.Pass(game, wall, 3); // (what comes later still does)
        rules.Answer(-1, "1"); rules.TellTimerEnds();
        rules.Answer(-1, "1"); rules.TellTimerEnds();
        Assert.Equal((false, 1, 1, "4"), (game.Room.IsAsking, Said("Hurry"), Said("Now!"), game.Room.VariableValues.Get(11, VariableStore.GameOwner)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_game_starts_with_all_the_time(bool restart)
    {
        var (game, wall) = Game(Pressed(AskCard(Limit)));
        Press(game);
        TimerTests.Pass(game, wall, 8);
        game.Room.RuleService.GoBack(-1);
        if (restart) game.Room.Restart();
        else game.Room.SetUpAgain();
        game.Room.Timers.Time.Go(wall.Now);
        game.Room.Grid[Hand].Cards.AddRange(game.Room.Grid[Deck].Cards.Take(2));
        Press(game);
        Assert.Equal(10, SecondsLeft(game));
    }

    // ---- who learns of an answer that can still be taken back

    /// <summary>An answer the others' boards would show is final; one they don't show can be taken back.</summary>
    [Theory]
    [InlineData("nothing", true)]
    [InlineData("a cell", false)]
    [InlineData("a cell for its player", true)]
    [InlineData("a button", false)]
    [InlineData("whose button", false)]
    [InlineData("a number on a card", false)]
    [InlineData("whether a button works", true)]
    public void What_shows_an_answer_to_the_others_makes_it_final(string what, bool stays)
    {
        string Board(TestGame game, string user) => JsonSerializer.Serialize(GameBroadcaster.Build(game.Room, user));
        (TestGame Game, TimerTests.Wall Wall) Asked()
        {
            var asked = Game(json =>
            {
                if (what == "whose button") json["manualTriggers"]![1]!["visibleTo"] = new JsonArray("if(game.Kind = Blue, 'Seat 2', 'Seat 1')");
                if (what == "a number on a card") json["cardShows"] = JsonNode.Parse("""[{"id": 1, "value": "if(game.Kind = Blue, 7, 3)", "look": "heart"}]""");
            }, Pressed(AskKind(), AskCard()));
            var room = asked.Game.Room;
            if (what == "a cell") room.Grid[2].ShownWhen = "game.Kind = Blue";
            if (what == "a cell for its player") room.Grid[2].ShownWhen = "me != Seat 1 or game.Kind = Blue";
            if (what == "a button") room.ManualTriggers[1].ShownWhen = "game.Kind = Blue";
            if (what == "whether a button works") room.ManualTriggers[1].AvailableWhen = "game.Kind = Blue";
            Press(asked.Game);
            return asked;
        }

        var (red, _) = Asked();
        red.Room.RuleService.Answer(-1, "1");
        var (blue, _) = Asked();
        Assert.True(Back(blue)); // (the first question told nobody anything)
        blue.Room.RuleService.Answer(-1, "2");
        Assert.Equal((stays, stays ? "Red" : "Blue"), (Back(blue), Read(blue, -2, "Kind")));
        if (!stays) Assert.NotNull(blue.Room.RuleService.GoBack(-1));
        // while it can be taken back nobody's browser gets anything else than with the other answer
        else foreach (var user in new[] { "b", "nobody" }) Assert.Equal(Board(red, user), Board(blue, user));
    }

    [Theory]
    [InlineData("They took {game.Kind}", false)]
    [InlineData("Hurry", true)]
    public void A_message_at_a_clocks_moment_that_reads_the_answer_makes_it_final(string text, bool stays)
    {
        foreach (var rule in new[] { AtLeft("1", "5", Say(text)), AtLeft("1", "5", If(stays ? "game.Shown = 0" : "game.Kind = Blue", Say("Hurry"))) })
        {
            var (game, wall) = Game(Pressed(AskKind(), AskCard(Limit)), rule);
            Press(game);
            game.Room.RuleService.Answer(-1, "2");
            Assert.True(Back(game));
            TimerTests.Pass(game, wall, 6);
            Assert.Equal((1, stays, stays ? "Red" : "Blue"), (game.Room.PendingMessages.Count, Back(game), Read(game, -2, "Kind")));
        }
    }

    /// <summary>What is asked next can tell what was answered. So the others read whom the game waits for, until it is final.</summary>
    [Fact]
    public void The_others_do_not_read_the_next_question_while_the_answer_can_be_taken_back()
    {
        (P, string) Which(string text) => (P.Question, text);
        var (game, _) = Game(Pressed(AskKind(Which("Which kind?")), If("game.Kind = Blue", AskCard(Which("Which blue card?"))), Step(ActionEnum.Ask, (P.Variable, "10"), (P.Question, "Sure?"))));
        QuestionView Sent(string user) => GameBroadcaster.Build(game.Room, user).Question!;
        Press(game);
        Assert.Equal("Waiting for Seat 1: Which kind?", Sent("b").Waiting);
        game.Room.RuleService.Answer(-1, "2");
        Assert.Equal(("Which blue card?", true), (Sent("a").Text, Sent("a").Cards!.Count > 0));
        foreach (var user in new[] { "b", "nobody" }) Assert.Equal(("", "Waiting for Seat 1", true), (Sent(user).Text, Sent(user).Waiting, Sent(user).Cards == null));
        game.Room.RuleService.Answer(-1, "1");
        Assert.False(Back(game)); // (this one has no Back)
        Assert.Equal("Waiting for Seat 1: Sure?", Sent("b").Waiting);
    }

    /// <summary>The others were told all at the question without Back: what they read then doesn't change back at the next one.</summary>
    [Fact]
    public void An_answer_before_a_question_without_back_stays_told()
    {
        var (game, _) = Game(Pressed(AskKind(), Step(ActionEnum.Ask, (P.Variable, "4"), (P.Cards, "0")), AskKind()));
        Press(game);
        game.Room.RuleService.Answer(-1, "2");
        Assert.Equal((false, "Blue"), (Back(game), Read(game, -2, "Kind")));
        game.Room.RuleService.Answer(-1, "1");
        Assert.Equal((true, "Blue"), (Back(game), Read(game, -2, "Kind")));
        Assert.Null(game.Room.RuleService.GoBack(-1)); // to the question before, and no further
        Assert.Equal((4, false, "Blue"), (game.Room.RuleService.Asking!.VariableId, Back(game), Read(game, -2, "Kind")));
    }

    /// <summary>With the debugger stepping the same is there and gone as without it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_debuggers_steps_are_watched_too(bool continues)
    {
        foreach (var (condition, stays) in new[] { ("game.Hidden = 5", false), ("cards(0) = 2", true) })
        {
            var (game, _) = Game(Pressed(Step(ActionEnum.SetVariable, (P.Variable, "11"), (P.Value, $"if({condition}, 7, 8)")), AskKind()));
            game.Room.Debugger = new DebugSession { Mode = DebugModeEnum.Step };
            Press(game);
            Assert.False(game.Room.IsAsking);
            for (var i = 0; i < 5 && !game.Room.IsAsking; i++) Assert.True(continues ? game.Room.RuleService.Continue() : game.Room.RuleService.Step());
            Assert.Equal((true, stays), (game.Room.IsAsking, Back(game)));
        }
    }

    [Fact]
    public void The_code_form_reads_and_writes_it()
    {
        var code = CodeWriter.Write(Json(Pressed(AskCard(), AskKind(), Step(ActionEnum.Ask, (P.Variable, "10")))));
        Assert.Equal(2, code.Split("back=yes").Length - 1);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems) + code);
        var steps = read.Game["rules"]![0]!["actions"]!.AsArray();
        Assert.Equal(new[] { "yes", "yes", null }, steps.Select(s => s!["parameters"]!.AsArray().FirstOrDefault(p => (int)p!["id"]! == (int)P.Back)?["value"]?.ToString()));
        Assert.Equal(code, CodeWriter.Write(read.Game));
        // (as Python would say it)
        var said = CodeReader.Read(code.Replace("back=yes", "back=True"));
        Assert.True(said.Ok, string.Join("\n", said.Problems));
        Assert.Equal(code, CodeWriter.Write(said.Game));
    }
}

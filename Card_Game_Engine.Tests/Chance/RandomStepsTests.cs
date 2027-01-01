using System.Text.Json;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using static Card_Game_Engine.Tests.Chance.ChanceGame;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Chance;

/// <summary>v0.61: chance in the boxes of a rule's steps and in starting values: worked out once each time, and fair when a move is taken back.</summary>
public class RandomStepsTests
{
    private static TestGame Play(string json, params double[] chance)
    {
        var game = Started(json);
        game.Room.Random = new CountedRandom(chance);
        return game;
    }

    private static int Asked(TestGame game) => ((CountedRandom)game.Room.Random).Asked;

    private static string Value(TestGame game, string name, int owner = 0) => game.Room.VariableValues.Get(game.Var(name).Id, owner) ?? "";

    // ---- exactly once: every box of every step that takes a formula, asked with one draw in it

    /// <summary>A step, a box that asks chance once and how often it may be asked: once for the step, or once for everyone it is about.</summary>
    public static IEnumerable<object[]> Boxes()
    {
        object[] One(string name, int times, string step) => new object[] { name, times, step };
        yield return One("Set Variable", 1, Set(1, "random(1, 6)"));
        yield return One("Set Variable, a player", 1, Set(3, "game.players.random"));
        yield return One("Set Variable, players", 1, Set(4, "game.players.random"));
        yield return One("Set Variable, a cell", 1, Set(5, "tables.Spots.random.Cell"));
        yield return One("Set Variable, cards", 1, Set(6, "cell(0).cards.random"));
        yield return One("Set Variable, a choice", 1, Set(7, "list(Red, Blue).random"));
        yield return One("Set Variable, yes or no", 1, Set(9, "random(1, 2) = 1"));
        yield return One("Set Variable, each player's own", 2, Set(2, "random(1, 6)"));
        yield return One("Set Variable, for one player by chance", 1, Step(ActionEnum.SetVariable, (P.Variable, "2"), (P.Players, "game.players.random"), (P.Value, "5")));
        yield return One("Set Variable, each card's own", 8, Step(ActionEnum.SetVariable, (P.Variable, "8"), (P.AtPositions, "0"), (P.Value, "random(1, 6)")));
        yield return One("Set Variable, on a card by chance", 1, Step(ActionEnum.SetVariable, (P.Variable, "8"), (P.AtPositions, "cell(0).cards.random"), (P.Value, "9")));
        yield return One("Add To Variable", 1, Step(ActionEnum.ChangeVariable, (P.Variable, "1"), (P.Value, "random(1, 6)")));
        yield return One("Advance Variable", 1, Step(ActionEnum.AdvanceVariable, (P.Variable, "3"), (P.Value, "random(1, 6)")));
        yield return One("Move Cards, how many", 1, Move((P.FromPosition, "0"), (P.ToPosition, "5"), (P.CardCount, "random(1, 3)")));
        yield return One("Move Cards, to", 1, Move((P.FromPosition, "0"), (P.ToPosition, "tables.Spots.random.Cell")));
        yield return One("Move Cards, to several", 1, Move((P.FromPosition, "0"), (P.ToPositions, "tables.Spots.random.Cell, 5")));
        yield return One("Move Cards, from", 1, Move((P.FromPosition, "tables.Spots.Cell.plus(0).random"), (P.ToPosition, "5"), (P.CardCount, "0")));
        yield return One("Move Cards, cards", 1, Move((P.FromPositions, "cell(0).cards.random"), (P.ToPosition, "5")));
        yield return One("Move Cards, who sees them", 1, Move((P.FromPosition, "0"), (P.ToPosition, "5"), (P.VisibleTo, "game.players.random")));
        yield return One("Move Cards, who sees chosen cards of two cells", 1,
            Move((P.FromPosition, "0"), (P.ToPosition, "1"), (P.CardCount, "2")) + "," +
            Move((P.FromPositions, "cell(0).cards.take(2).plus(cell(1).cards)"), (P.ToPosition, "5"), (P.VisibleTo, "game.players.random")));
        yield return One("Swap Cards", 1, Move((P.FromPosition, "0"), (P.ToPosition, "1")) + "," + Step(ActionEnum.SwapCards, (P.First, "cell(0).cards.random"), (P.Second, "1")));
        yield return One("Swap Cards, a cell", 1, Move((P.FromPosition, "0"), (P.ToPosition, "1")) + "," + Step(ActionEnum.SwapCards, (P.First, "0"), (P.Second, "list(cell(1), cell(1)).random")));
        yield return One("Swap Cards, how many", 1, Step(ActionEnum.SwapCards, (P.First, "0"), (P.Second, "5"), (P.CardCount, "random(1, 2)")));
        yield return One("Change Visibility", 1, Step(ActionEnum.ChangeVisibility, (P.AtPositions, "cell(0).cards.random")));
        yield return One("Shuffle Deck", 1, Step(ActionEnum.ShuffleDeck, (P.AtPositions, "tables.Spots.random.Cell")));
        yield return One("Sort Cards", 8, Step(ActionEnum.SortCards, (P.AtPositions, "0"), (P.By, "random(1, 100)")));
        yield return One("Change List", 1, Step(ActionEnum.ChangePlayerList, (P.Variable, "4"), (P.Operation, "2"), (P.Player, "game.players.random")));
        yield return One("Show Message", 1, Step(ActionEnum.ShowMessage, (P.Value, "It is {random(1, 6)}")));
        yield return One("Show Message, to whom", 1, Step(ActionEnum.ShowMessage, (P.Value, "You"), (P.Players, "game.players.random")));
        yield return One("Show Message, its color", 1, Step(ActionEnum.ShowMessage, (P.Value, "You"), (P.Color, "if(random(1, 2) = 1, \"#c0392b\", \"#27ae60\")")));
        yield return One("Play Sound", 1, Step(ActionEnum.PlaySound, (P.Sound, "list(\"bell\", \"coin\").random")));
        yield return One("Show Animation, on a player, a cell or cards", 3,
            Step(ActionEnum.ShowAnimation, (P.Animation, "pulse"), (P.Targets, "game.players.random")) + "," +
            Step(ActionEnum.ShowAnimation, (P.Animation, "pulse"), (P.Targets, "tables.Spots.random.Cell")) + "," +
            Step(ActionEnum.ShowAnimation, (P.Animation, "pulse"), (P.Targets, "cell(0).cards.random")));
        yield return One("Call a Vote, who is left out for each", 2, Step(ActionEnum.CallVote, (P.Variable, "3"), (P.VoteOn, "player"), (P.LeaveOut, "game.players.random")));
        yield return One("Start Timer", 1, Step(ActionEnum.StartTimer, (P.Timer, "1"), (P.Seconds, "random(10, 60)")));
        yield return One("Start Timer, every player's", 1, Step(ActionEnum.StartTimer, (P.Timer, "2"), (P.Seconds, "random(10, 60)")));
        yield return One("Start Timer, one by chance", 1, Step(ActionEnum.StartTimer, (P.Timer, "2"), (P.Player, "game.players.random"), (P.Seconds, "20")));
        yield return One("Start Timer, its own time", 1, Step(ActionEnum.StartTimer, (P.Timer, "3")));
        yield return One("Change Timer, every player's", 1, Step(ActionEnum.StartTimer, (P.Timer, "2"), (P.Seconds, "20")) + "," +
                                                            Step(ActionEnum.ChangeTimer, (P.Timer, "2"), (P.TimerChange, "add"), (P.Seconds, "random(1, 60)")));
        yield return One("Ask, the default", 1, Step(ActionEnum.Ask, (P.Variable, "1"), (P.Default, "random(1, 6)")));
        yield return One("Ask, whom", 1, Step(ActionEnum.Ask, (P.Variable, "1"), (P.Player, "game.players.random")));
        yield return One("End Game", 1, Step(ActionEnum.EndGame, (P.Value, "Over"), (P.Winners, "game.players.random")));
    }

    private const string Timers = """
        "timers": [{"id": 1, "name": "Clock", "time": "30"}, {"id": 2, "name": "Own", "time": "30", "each": true}, {"id": 3, "name": "Lucky", "time": "random(10, 20)"}]
        """;

    private static string Move(params (P Box, string Value)[] boxes) => Step(ActionEnum.MoveCard, boxes);

    [Theory]
    [MemberData(nameof(Boxes))]
    public void A_box_is_worked_out_once_each_time_its_step_runs(string name, int times, string step)
    {
        var json = Json(step, more: Timers);
        var game = Play(json);
        game.Press();
        Assert.True(game.Problems() == "", $"{name}: {game.Problems()}");
        Assert.True(times == Asked(game), $"{name}: asked {Asked(game)} times");
        Assert.True(ChanceGame.Checks(json).All(c => !c.StartsWith("Error")), $"{name}: {string.Join("\n", ChanceGame.Checks(json))}");
    }

    [Fact]
    public void For_each_row_it_is_another_one()
    {
        var steps = $$"""{"description": "Each", "triggers": [{"id": -2, "parameters": []}], "rules": [], "actions": [{"each": "Spots", "as": "spot", "actions": [{{Step(ActionEnum.MoveCard, (P.FromPosition, "0"), (P.ToPosition, "spot.Cell"), (P.CardCount, "random(1, 2)"))}}]}]}""";
        var game = Play(Json(rules: steps), 0, 0.9, 0, 0.9);
        game.Press(-2);
        Assert.Equal("", game.Problems());
        Assert.Equal(new[] { 1, 2, 1, 2 }, Enumerable.Range(1, 4).Select(c => game.Room.Grid[c].Cards.Count));
        Assert.Equal(4, Asked(game));
    }

    [Fact]
    public void Two_boxes_with_the_same_words_are_two_draws()
    {
        var game = Play(Json(Set(1, "random(1, 6)") + "," + Step(ActionEnum.ChangeVariable, (P.Variable, "1"), (P.Value, "random(1, 6)"))), 0, 0.99);
        game.Press();
        Assert.Equal("7", Value(game, "Roll"));
    }

    [Fact]
    public void Which_cards_is_asked_of_every_card_so_it_takes_no_chance()
    {
        foreach (var step in new[]
                 {
                     Move((P.FromPosition, "0"), (P.ToPosition, "5"), (P.CardCount, "0"), (P.Which, "random(1, 2) = 1")),
                     Step(ActionEnum.ChangeVisibility, (P.AtPositions, "0"), (P.Which, "random(1, 2) = 1")),
                 })
        {
            var game = Play(Json(step));
            game.Press();
            Assert.Contains("Set Variable", game.Problems());
            Assert.Contains(ChanceGame.Checks(Json(step)), c => c.StartsWith("Error") && c.Contains("Set Variable"));
        }
    }

    [Theory]
    [InlineData("random(game.Roll + 5, 1)", "higher than the second")]
    [InlineData("cell(5).cards.random.Rank", "the list is empty")]
    public void A_step_that_can_t_have_its_chance_is_skipped_and_the_host_is_told(string value, string says)
    {
        var game = Play(Json(Set(1, value) + "," + Set(9, "yes")));
        game.Press();
        Assert.Contains(says, game.Problems());
        Assert.Equal("true", Value(game, "Flag")); // the next step runs
        Assert.Equal("0", Value(game, "Roll"));
    }

    // ---- starting values

    private static string Starts(string start, int type = 0, int scope = 0, string more = "") => Json(variables: $$"""{"id": 20, "name": "First", "type": {{type}}, "scope": {{scope}}, "initialValue": "{{start}}"{{more}}}""");

    [Fact]
    public void A_starting_value_is_worked_out_once_when_the_game_starts()
    {
        var game = new TestGame(Starts("random(1, 6)")) { Room = { Random = new CountedRandom(0.99) } };
        Assert.Equal("0", Value(game, "First")); // the lobby knows nothing of it
        Assert.Equal(0, Asked(game));
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Equal("6", Value(game, "First"));
        Assert.Equal(1, Asked(game));
        Assert.Equal("", game.Problems());
        Assert.Empty(ChanceGame.Checks(Starts("random(1, 6)")));
    }

    [Fact]
    public void Every_player_starts_with_their_own_and_formulas_read_the_ones_before()
    {
        var game = new TestGame(Starts("random(1, 6)", scope: 1)) { Room = { Random = new CountedRandom(0, 0.99) } };
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Equal(new[] { "1", "6" }, new[] { Value(game, "First", -1), Value(game, "First", -2) });

        var json = Json(variables: """
            {"id": 20, "name": "First", "type": 0, "scope": 0, "initialValue": "random(1, 6)"},
            {"id": 21, "name": "Second", "type": 0, "scope": 0, "initialValue": "game.First * 100"},
            {"id": 22, "name": "Seats", "type": 0, "scope": 0, "initialValue": "players() * 10"},
            {"id": 23, "name": "Starter", "type": 3, "scope": 0, "initialValue": "game.players.random"},
            {"id": 24, "name": "Lead", "type": 2, "scope": 0, "initialValue": "list(Red, Blue).random", "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}]},
            {"id": 25, "name": "Out", "type": 4, "scope": 0, "initialValue": "game.players.random(1)"},
            {"id": 26, "name": "Place", "type": 6, "scope": 0, "initialValue": "tables.Spots.random.Cell"}
            """);
        game = new TestGame(json) { Room = { Random = new CountedRandom(0.5, 0.99, 0.99, 0.99, 0.99) } };
        Assert.Equal("20", Value(game, "Seats")); // (without chance it is known in the lobby too)
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Equal(new[] { "4", "400", "20", "-2", "2", "-2", "4" }, new[] { "First", "Second", "Seats", "Starter", "Lead", "Out", "Place" }.Select(n => Value(game, n)));
        Assert.Equal("", game.Problems());
        Assert.Empty(ChanceGame.Checks(json));
    }

    [Theory]
    [InlineData("5", 0, "5")]
    [InlineData("-2", 3, "-2")]
    [InlineData("Seat 2", 3, "-2")]
    [InlineData("-1,-2", 4, "-1,-2")]
    [InlineData("yes", 1, "true")]
    [InlineData("3", 6, "3")]
    public void A_plain_starting_value_is_read_as_before(string start, int type, string value)
    {
        var json = Starts(start, type);
        Assert.Equal(value, Value(new TestGame(json), "First"));
        Assert.Empty(ChanceGame.Checks(json));
    }

    [Theory]
    [InlineData("random(6, 1)", "Error", "higher than the second")]
    [InlineData("random(1, 6", "Error", "random(1, 6")]
    [InlineData("random 1 6", "Warning", "not a whole number")]
    [InlineData("game.First + 1", "Warning", "reads First itself")]
    public void A_starting_value_that_can_t_be_is_said_before(string start, string severity, string says) =>
        Assert.Contains(ChanceGame.Checks(Starts(start)), c => c.StartsWith(severity) && c.Contains(says));

    [Fact]
    public void An_option_the_host_chooses_starts_with_no_formula()
    {
        var json = Starts("random(1, 6)", more: """, "askAtStart": true, "min": 1, "max": 6""");
        Assert.Contains(ChanceGame.Checks(json), c => c.StartsWith("Warning") && c.Contains("starts with what the host chooses"));
    }

    // ---- taking a move back

    [Fact]
    public void What_came_comes_again_after_undo_and_new_chance_after_it()
    {
        var game = Started(Json(Set(1, "random(1, 1000000)")), seed: null);
        game.Room.AllowUndo = true;
        string Throw()
        {
            game.Press();
            return Value(game, "Roll");
        }

        var first = new[] { Throw(), Throw(), Throw() };
        Assert.Equal(3, first.Distinct().Count());
        Assert.Null(game.Room.Undo(BotSeat.UserIdFor(-1)));
        Assert.Equal(first[1], Value(game, "Roll"));
        Assert.Equal(first[2], Throw()); // no throwing again until it is a six
        Assert.Null(game.Room.Undo(BotSeat.UserIdFor(-1)));
        Assert.Null(game.Room.Undo(BotSeat.UserIdFor(-1)));
        Assert.Equal(first[1], Throw());
        Assert.Equal(first[2], Throw());
        Assert.DoesNotContain(Throw(), first);
    }

    private static readonly string ShufflePile = Step(ActionEnum.ShuffleDeck, (P.AtPositions, "0"));

    private static string Order(TestGame game) => string.Join(",", game.Room.Grid[0].Cards.Select(c => c.Id)) + "/" + Value(game, "Kept");

    [Fact]
    public void A_shuffle_gives_the_same_order_again_after_undo()
    {
        var game = Started(Json(ShufflePile + ", " + Step(ActionEnum.ChangePlayerList, (P.Variable, "6"), (P.Operation, "4"))), seed: null); // (the pile, and a list of cards)
        game.Room.VariableValues.Set(6, 0, Card_Game_Engine.Engine.Variables.CardLists.Store(game.Eval("cell(0).cards").Items!.Select(c => new Card_Game_Engine.Engine.Picks.PickedCard(c.Card!.Id, 0)).ToList()));
        var start = Order(game);
        string Shuffle()
        {
            game.Press();
            return Order(game);
        }

        var first = new[] { Shuffle(), Shuffle(), Shuffle() };
        Assert.Equal("", game.Problems());
        Assert.Equal(4, first.Append(start).Distinct().Count());
        for (var again = 0; again < 3; again++)
        {
            for (var i = 0; i < 3; i++) Assert.Null(game.Room.Undo(BotSeat.UserIdFor(-1)));
            Assert.Equal(start, Order(game));
            Assert.Equal(first, new[] { Shuffle(), Shuffle(), Shuffle() });
        }

        Assert.DoesNotContain(Shuffle(), first); // (what was never seen is new)
    }

    /// <summary>Throws and shuffles take from one row of chance: whichever comes after an Undo, the order is as fair as ever.</summary>
    [Fact]
    public void A_shuffle_after_a_throw_was_taken_back_is_as_fair_as_any()
    {
        var game = Started(Json(string.Join(", ", Enumerable.Repeat(Set(1, "random(1, 6)"), 8)),
            rules: $$"""{"description": "Other", "triggers": [{"id": -2, "parameters": []}], "rules": [], "actions": [{{ShufflePile}}]}"""), seed: 3);
        var (first, onTop) = (game.Room.Grid[0].Cards[0].Id, 0);
        for (var i = 0; i < 800; i++)
        {
            game.Press();
            game.Room.Undo(BotSeat.UserIdFor(-1));
            game.Press(-2);
            if (game.Room.Grid[0].Cards[0].Id == first) onTop++;
            game.Press();
        }

        Assert.InRange(onTop, 60, 145); // (1 in 8 of 800 is 100)
    }

    /// <summary>The biggest deck, shuffled with every move that can be taken back: all of it still comes again.</summary>
    [Fact]
    public void As_much_is_kept_as_can_be_taken_back()
    {
        var game = Started(Json(Set(1, "random(1, 6)")), seed: null);
        var cards = Enumerable.Range(0, 2000).ToList();
        var saved = new List<(GameState At, List<int> Order)>();
        for (var i = 0; i < 160; i++) saved.Add((GameState.Capture(game.Room), game.Room.Chance.Shuffled(cards)));
        foreach (var (at, order) in saved.TakeLast(Room.UndoLimit).Reverse())
        {
            at.Restore(game.Room);
            Assert.Equal(order, game.Room.Chance.Shuffled(cards));
        }
    }

    [Fact]
    public void A_seed_shuffles_as_it_always_did()
    {
        var game = Started(Json(), seed: 7);
        foreach (var undo in new[] { true, false })
        {
            (game.Room.AllowUndo, game.Room.Random) = (undo, new Random(7));
            game.Room.Chance.Forget();
            var random = new Random(7);
            for (var i = 0; i < 5; i++)
                Assert.Equal(Enumerable.Range(0, 52).OrderBy(_ => random.Next()), game.Room.Chance.Shuffled(Enumerable.Range(0, 52)));
        }
    }

    [Fact]
    public void Where_nothing_can_be_taken_back_nothing_is_kept_and_a_pretend_room_never_learns_what_comes()
    {
        var game = Started(Json(Set(1, "random(1, 1000000)")).Replace("\"allowUndo\": true", "\"allowUndo\": false"), seed: null);
        var saved = GameState.Capture(game.Room);
        game.Press();
        var first = Value(game, "Roll");
        saved.Restore(game.Room);
        game.Press();
        Assert.NotEqual(first, Value(game, "Roll"));

        // The room keeps what came; a bot's pretend game from the state before draws its own
        game = Started(Json(Set(1, "random(1, 1000000)")), seed: null);
        saved = GameState.Capture(game.Room);
        game.Press();
        first = Value(game, "Roll");
        for (var seed = 0; seed < 20; seed++)
        {
            var pretend = game.Room.Pretend(new Random(seed));
            saved.Restore(pretend);
            pretend.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
            Assert.NotEqual(first, pretend.VariableValues.Get(1, 0));
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_game()
    {
        string Game(int seed)
        {
            var game = Started(Starts("random(1, 1000000)").Replace("\"actions\": []", $"\"actions\": [{Set(1, "random(1, 1000000)")}]"), seed);
            game.Press();
            game.Press();
            return Value(game, "First") + "/" + Value(game, "Roll");
        }

        Assert.Equal(Game(4), Game(4));
        Assert.NotEqual(Game(4), Game(5));
    }

    [Fact]
    public void Another_game_starts_with_new_chance()
    {
        var game = Started(Json(Set(1, "random(1, 1000000)")), seed: null);
        game.Press();
        var first = Value(game, "Roll");
        game.Room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(Json(Set(1, "random(1, 1000000)")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        game.Press();
        Assert.NotEqual(first, Value(game, "Roll"));
    }
}

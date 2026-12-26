using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Running;

/// <summary>
/// v0.52: a rule's DO is one list run top to bottom: actions, inner rules (each checked when the list reaches it,
/// seeing what the items above it did) and "for each row of [table] (where [condition])" blocks.
/// </summary>
public class OneListTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // 4 x 2. Blue's lanes 0, 1, 2 and Out 3; Red's lanes 4, 5, 6 and the Deck 7. Lane n of one side faces lane n of
    // the other. Attack is Red's button.
    private static string Game(string rules) => $$"""
        {
          "width": 4, "height": 2, "startingPosition": 7, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 2, "name": "Phase", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 3, "name": "HQ", "type": 0, "scope": 1, "initialValue": "10"},
            {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 5, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 4}, {"value": 5, "suit": 4}],
          "tables": [
            {"id": 1, "name": "Lanes",
             "columns": [{"name": "Player", "type": "player"}, {"name": "Foe", "type": "player"},
                         {"name": "Own", "type": "cell"}, {"name": "Facing", "type": "cell"}],
             "rows": [
               {"Player": "Red", "Foe": "Blue", "Own": 4, "Facing": 0},
               {"Player": "Red", "Foe": "Blue", "Own": 5, "Facing": 1},
               {"Player": "Red", "Foe": "Blue", "Own": 6, "Facing": 2},
               {"Player": "Blue", "Foe": "Red", "Own": 0, "Facing": 4},
               {"Player": "Blue", "Foe": "Red", "Own": 1, "Facing": 5},
               {"Player": "Blue", "Foe": "Red", "Own": 2, "Facing": 6}]}
          ],
          "manualTriggers": [{"id": -9, "name": "Attack", "visibleTo": [-1, -2]}],
          "rules": [{{rules}}]
        }
        """;

    private const string Button = """[{"id": -9, "parameters": []}]""";

    private static string When(string condition) => $$"""[{"id": 8, "parameters": [{"id": 13, "value": "{{condition}}"}]}]""";

    private static string Set(int variable, string value, string? player = null) =>
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}{{(player == null ? "" : $$""", {"id": 10, "value": "{{player}}"}""")}}]}""";

    private static string Add(int variable, string value, string? player = null) =>
        $$"""{"id": 7, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}{{(player == null ? "" : $$""", {"id": 10, "value": "{{player}}"}""")}}]}""";

    private static string Move(string from, string to) =>
        $$"""{"id": 2, "parameters": [{"id": 0, "value": "1"}, {"id": 1, "value": "{{from}}"}, {"id": 2, "value": "{{to}}"}]}""";

    private static string Inner(string triggers, string items, string description = "", bool otherwise = false) =>
        "{\"rule\": {\"description\": \"" + description + "\", " + (otherwise ? "\"otherwise\": true, " : "") +
        "\"triggers\": " + triggers + ", \"actions\": [" + items + "]}}";

    private static string Block(string table, string where, string items) =>
        $$"""{"each": "{{table}}", "where": "{{where}}", "actions": [{{items}}]}""";

    private static string Rule(string triggers, params string[] items) =>
        $$"""{"description": "Attack", "triggers": {{triggers}}, "actions": [{{string.Join(", ", items)}}]}""";

    private static TestGame Attack(string rules, params (string Card, int Cell)[] cards)
    {
        var game = new TestGame(Game(rules));
        foreach (var (card, cell) in cards) game.Place(card, cell);
        game.Room.RuleService.FireTriggerIfFound(-9);
        return game;
    }

    [Fact]
    public void The_debugger_shows_a_block_once_per_row_under_a_head_naming_the_row()
    {
        // v0.53 (l-v052-leftovers 2): the debugger's rule list draws blocks, each row's copy as it runs
        var game = new TestGame(Game(Rule(Button, Block("Lanes", "row.Player = game.Turn", Add(4, "1")), Add(2, "1"))));

        var rule = Card_Game_Engine.Engine.Running.DebugView.Build(game.Room).Rules.Single(r => r.Description == "Attack");

        var blocks = rule.Items!.Where(i => i.Kind == "block").ToList();
        Assert.Equal(6, blocks.Count);
        Assert.All(blocks, b => Assert.StartsWith("For each row of Lanes: ", b.Text));
        Assert.Equal("step", Assert.Single(blocks[0].Items!).Kind);
        Assert.Equal("step", rule.Items!.Last().Kind);
    }

    [Theory]
    [InlineData("changed", "Reset changed")]
    [InlineData("4", "Reset the cards at cell 4")]
    public void A_cells_box_holding_a_formula_reads_as_itself_in_a_sentence(string at, string sentence)
    {
        // v0.53 (l-v051-leftovers 1): not "the cards at changed"
        var game = new TestGame(Game(Rule(Button)));
        var step = new Card_Game_Engine.Models.Global.Classes.Action
        {
            Id = 16, Parameters = new() { new Parameter { Id = 5, Value = at } },
        };
        Assert.Equal(sentence, Card_Game_Engine.Engine.Running.Sentences.Describe(step, game.Room));
    }

    [Theory]
    [InlineData("0", "Move all cards from cell 1 to cell 2")]
    [InlineData("1", "Move 1 card from cell 1 to cell 2")]
    [InlineData("3", "Move 3 cards from cell 1 to cell 2")]
    public void A_move_reads_in_the_debugger_as_in_the_builder(string count, string sentence)
    {
        // v0.53: the Debugger said "Move 0 from 1 to 2" where the builder says "Move all cards from cell 1 to cell 2"
        var game = new TestGame(Game(Rule(Button)));
        var step = new Card_Game_Engine.Models.Global.Classes.Action
        {
            Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.MoveCard, Parameters = new()
            {
                new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.FromPosition, Value = "1" },
                new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ToPosition, Value = "2" },
                new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount, Value = count },
            },
        };
        Assert.Equal(sentence, Card_Game_Engine.Engine.Running.Sentences.Describe(step, game.Room));
    }

    [Fact]
    public void Each_lane_strikes_and_the_phase_moves_on_once()
    {
        // Frontline (item 35): every lane of the player whose turn it is strikes the card facing it, or the HQ when
        // the facing lane is empty; then Phase moves on exactly once
        var rules = Rule(Button,
            Block("Lanes", "row.Player = game.Turn and cards(row.Own) > 0",
                Inner(When("cards(row.Facing) > 0"), Move("row.Facing", "3"), "Hit the facing card") + ", " +
                Inner("[]", Add(3, "-1", "row.Foe"), "Hit the HQ", otherwise: true)),
            Add(2, "1"));

        // Red holds lanes 4 and 5; Blue only lane 0 (facing 4)
        var game = Attack(rules, ("2 of Hearts", 4), ("3 of Hearts", 5), ("4 of Spades", 0));
        Assert.Single(game.Room.Grid[3].Cards); // lane 4 hit Blue's card
        Assert.Equal("9", game.Room.VariableValues.Get(game.Var("HQ").Id, -2)); // lane 5 hit the HQ, once
        Assert.Equal("10", game.Room.VariableValues.Get(game.Var("HQ").Id, -1));
        Assert.Equal("1", game.Shown("Phase"));

        // No lane strikes: the phase still moves on, once
        var quiet = Attack(rules);
        Assert.Equal("1", quiet.Shown("Phase"));
        Assert.Equal("10", quiet.Room.VariableValues.Get(quiet.Var("HQ").Id, -2));
    }

    [Fact]
    public void An_inner_rule_sees_the_items_above_it_and_not_those_below()
    {
        var game = Attack(Rule(Button,
            Set(5, "1"),
            Inner(When("game.Seen = 1"), Add(4, "10")),
            Inner(When("game.Seen = 2"), Add(4, "100")), // Seen is 2 only below it
            Set(5, "2"),
            Inner(When("game.Seen = 2"), Add(4, "5"))));
        Assert.Equal("15", game.Shown("Total"));
    }

    [Theory]
    [InlineData("3", "1")] // under 5: the first runs
    [InlineData("7", "2")] // under 10: the second
    [InlineData("12", "3")] // else: the third
    public void Otherwise_makes_an_if_else_chain(string seen, string total)
    {
        var game = new TestGame(Game(Rule(Button,
            Inner(When("game.Seen < 5"), Set(4, "1") + ", " + Set(5, "20")), // its own change does not start the next
            Inner(When("game.Seen < 10"), Set(4, "2"), otherwise: true),
            Inner("[]", Set(4, "3"), otherwise: true))));
        game.Set("Seen", seen);
        game.Room.RuleService.FireTriggerIfFound(-9);
        Assert.Equal(total, game.Shown("Total"));
    }

    [Fact]
    public void A_block_runs_its_list_for_each_row_its_where_lets_through_when_reached()
    {
        var game = Attack(Rule(Button,
            Set(5, "1"),
            Block("Lanes", "row.Player = game.Turn and game.Seen = 1", Add(4, "1")), // the 3 Red rows
            Block("Lanes", "row.Foe = game.Turn", Add(4, "10") + ", " + Inner(When("cards(row.Own) > 0"), Add(4, "100")))),
            ("4 of Spades", 1));
        // Red's 3 rows; Blue's 3 rows, one of which holds a card
        Assert.Equal("133", game.Shown("Total"));
    }

    [Fact]
    public void A_file_written_before_v052_reads_into_the_one_list()
    {
        const string old = """
            {"description": "Old", "triggers": [{"id": -9, "parameters": []}],
             "actions": [{"id": 7, "each": "Lanes", "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]},
                         {"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "1"}]}],
             "rules": [{"description": "Inner", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Seen = 0"}]}],
                        "actions": [{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "100"}]}], "rules": []}]}
            """;
        var rule = JsonSerializer.Deserialize<Rule>(old, Json)!;
        Assert.True(rule.Actions[0].IsBlock); // a step for each row is a block around it
        Assert.Equal("Lanes", rule.Actions[0].Each);
        Assert.True(rule.Actions[1].IsStep);
        Assert.Equal("Inner", rule.Actions[2].Rule!.Description); // inner rules at the end of the list

        // At the end of the list the inner rule sees what the steps did: Seen is 1 by then
        var game = Attack(old);
        Assert.Equal("6", game.Shown("Total"));
    }

    private static TestGame Pressed(string by, params string[] rules)
    {
        var game = new TestGame(Game(string.Join(", ", rules)));
        foreach (var player in game.Room.Players) game.Room.Bots.Add(new Card_Game_Engine.Models.Global.Classes.BotSeat(player.Id));
        game.Room.RuleService.FireTriggerIfFound(-9, Card_Game_Engine.Models.Global.Classes.BotSeat.UserIdFor(by == "Red" ? -1 : -2));
        return game;
    }

    private static List<GameCheck> Checked(params string[] rules) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(string.Join(", ", rules)), Json)!)
            .Where(c => c.Severity == CheckSeverityEnum.Error).ToList();

    private static string Is(int variable, string value, string? player = null) =>
        $$"""[{"id": 7, "parameters": [{"id": 19, "value": "{{variable}}"}, {"id": 7, "value": "{{value}}"}{{(player == null ? "" : $$""", {"id": 17, "value": "{{player}}"}""")}}]}]""";

    /// <summary>A row block's where knows who acts, as the steps inside do (it was skipped, and nothing said so).</summary>
    [Theory]
    [InlineData("Red", "3")]
    [InlineData("Blue", "30")]
    public void A_where_reads_me_as_the_steps_inside_do(string by, string total)
    {
        var rule = Rule(Button,
            Block("Lanes", "row.Player = me and me = Red", Add(4, "1")),
            Block("Lanes", "row.Foe <> me", Inner(When("me = Blue"), Add(4, "10"))));
        var game = Pressed(by, rule);
        Assert.Equal(total, game.Shown("Total"));
        Assert.Empty(game.Room.PendingProblems);
        Assert.Empty(Checked(rule));
    }

    /// <summary>The same for an inner rule's Variable trigger: what it compares with and whose value it looks at.</summary>
    [Theory]
    [InlineData("Red", "1")]
    [InlineData("Blue", "110")]
    public void An_inner_variable_trigger_reads_me(string by, string total)
    {
        var rule = Rule(Button,
            Set(3, "3", "Blue"),
            Inner(Is(1, "me"), Add(4, "1")), // whose turn it is: Red's
            Inner(Is(3, "3", "me"), Add(4, "10")), // Blue's HQ
            Inner(Is(3, "me.HQ", "Blue"), Add(4, "100"))); // the same as the one who acts
        var game = Pressed(by, rule);
        Assert.Equal(total, game.Shown("Total"));
        Assert.Empty(game.Room.PendingProblems);
        Assert.Empty(Checked(rule));
    }

    /// <summary>Where nobody acts the checker says so in words, once for all rows.</summary>
    [Fact]
    public void Me_in_a_where_or_a_start_where_nobody_acts_is_an_error()
    {
        const string start = """[{"id": 0, "parameters": []}]""";
        string One(params string[] rules) => Assert.Single(Checked(rules)).Message;

        var where = One(Rule(start, Block("Lanes", "row.Player = me", Add(4, "1"))));
        Assert.StartsWith("Rule 1 (Attack): the \"for each row\" block: its where reads \"me\", but nobody acts here", where);
        Assert.Contains("nobody acts here", One(Rule(start, Inner(Is(1, "me"), Add(4, "1")))));
        Assert.Contains("nobody acts here", One(Rule(Is(3, "3", "me"), Add(4, "1"))));

        // What starts a rule is worked out before it runs: its button, or the card that moved, tells nothing there yet
        var both = Rule("""[{"id": -9, "parameters": []}, {"id": 8, "parameters": [{"id": 13, "value": "me.HQ = 3"}]}]""", Add(4, "1"));
        Assert.Contains("known only once the rule runs", One(both));
        var moved = """[{"id": 1, "parameters": [{"id": 2, "value": "tables.Lanes.where(l => l.Player = me).Own"}]}]""";
        Assert.Contains("known only once the rule runs", One(Rule(moved, Add(4, "1"))));
        Assert.Empty(Checked(Rule("""[{"id": 1, "parameters": [{"id": 2, "value": "tables.Lanes.Own"}]}]""", Inner(When("me.HQ = 3"), Add(4, "1")))));
    }

    /// <summary>What a Card Moved rule gives its steps, a row block's where inside reads too: no false alarm.</summary>
    [Fact]
    public void The_checker_lets_a_where_read_what_its_rule_gives()
    {
        const string moved = """[{"id": 1, "parameters": [{"id": 2, "value": "tables.Lanes.Own"}]}]""";
        Assert.Empty(Checked(Rule(moved, Block("Lanes", "moved.count = 1 and row.Player = me", Add(4, "1")))));
        Assert.Contains("moved", Assert.Single(Checked(Rule(Button, Block("Lanes", "moved.count = 1", Add(4, "1"))))).Message);
    }

    [Fact]
    public void The_checker_reads_the_list()
    {
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(Rule(Button,
            Inner("[]", Add(4, "1"), "Lonely"),
            Inner(When("game.Seen = 1"), Add(4, "1"), "First"),
            Add(4, "1"),
            Inner(When("game.Seen = 2"), Add(4, "1"), "After a step", otherwise: true),
            Block("Lanes", "game.Seen + 1", Add(4, "1")),
            Block("Lanes", "", ""))), Json)!);

        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Rule 1.1 (Lonely) has no condition"));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Rule 1.3 (After a step) is \"Otherwise\", but the item above it is not an inner rule"));
        Assert.Single(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("gives a number, not yes or no"));
        Assert.Single(checks, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("block is empty"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("Rule 1.2 (First)") && c.Severity == CheckSeverityEnum.Error);
    }
}

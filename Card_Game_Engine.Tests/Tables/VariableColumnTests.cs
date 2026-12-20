using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Running;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// v0.53 (variables as things): a table column of type Variable names a variable per row, so one step in a block for
/// each row changes each row's variable (Frontline's Damage_Left / Middle / Right) instead of one inner rule per
/// variable.
/// </summary>
public class VariableColumnTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // Lanes: Left (South, 2 points), Middle (West, 5), Right (South, 1). Damage holds the game's numbers, Hurt the
    // players' numbers.
    private static string Game(string rules = "", string damage = "\"of\": \"game number\"", string left = "Damage_Left") => $$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "West"}],
          "variables": [
            {"id": 3, "name": "Damage_Left", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 4, "name": "Damage_Middle", "type": 0, "scope": 0, "initialValue": "10"},
            {"id": 5, "name": "Damage_Right", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 6, "name": "Hurt_Left", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 7, "name": "Hurt_Middle", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 8, "name": "Hurt_Right", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 9, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 10, "name": "Round", "type": 0, "scope": 0, "initialValue": "0"}
          ],
          "tables": [
            {"id": 1, "name": "Lanes", "columns": [
              {"name": "Lane", "type": "text"}, {"name": "Player", "type": "player"}, {"name": "Points", "type": "number"},
              {"name": "Damage", "type": "variable", {{damage}}}, {"name": "Hurt", "type": "variable", "of": "player number"}],
             "rows": [
              {"Lane": "Left", "Player": "South", "Points": 2, "Damage": "{{left}}", "Hurt": "Hurt_Left"},
              {"Lane": "Middle", "Player": "West", "Points": 5, "Damage": "Damage_Middle", "Hurt": "Hurt_Middle"},
              {"Lane": "Right", "Player": "South", "Points": 1, "Damage": "Damage_Right", "Hurt": "Hurt_Right"}]}
          ],
          "manualTriggers": [{"id": -9, "name": "Fight", "visibleTo": [-1, -2]}],
          "rules": [{{rules}}]
        }
        """;

    private static string Step(int id, string variable, string value, string? players = null) =>
        $$"""{"id": {{id}}, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "{{value}}"}{{(players == null ? "" : $$""", {"id": 10, "value": "{{players}}"}""")}}]}""";

    private static string Set(string variable, string value) => Step(6, variable, value);
    private static string Add(string variable, string value, string? players = null) => Step(7, variable, value, players);
    private static string Advance(string variable, string steps) => Step(8, variable, steps);

    /// <summary>A rule on the Fight button whose steps run in a block for each row of Lanes, as lane.</summary>
    private static string EachLane(params string[] steps) =>
        $$"""{"description": "Fight", "triggers": [{"id": -9, "parameters": []}], "actions": [{"each": "Lanes", "as": "lane", "actions": [{{string.Join(", ", steps)}}]}]}""";

    private static TestGame Played(string rules)
    {
        var game = new TestGame(Game(rules));
        game.Room.RuleService.FireTriggerIfFound(-9);
        return game;
    }

    private static string Value(TestGame game, string variable, int owner = 0) =>
        game.Room.VariableValues.Get(game.Var(variable).Id, owner) ?? "";

    private static List<GameCheck> Problems(string json) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, Json)!)
            .Where(c => c.Severity == CheckSeverityEnum.Error).ToList();

    [Fact]
    public void A_game_variables_cell_reads_as_its_value_and_a_players_needs_whose()
    {
        var game = new TestGame(Game());
        Assert.Equal(10, game.Eval("tables.Lanes.at(1).Damage").AsNumber());
        Assert.Equal(10, game.Eval("tables.Lanes.Damage.sum").AsNumber());
        game.Room.VariableValues.Set(game.Var("Hurt_Right").Id, -2, "4");
        Assert.Equal(4, game.Eval("tables.Lanes.at(2).Hurt.of(West)").AsNumber());
        Assert.Equal(4, game.Eval("tables.Lanes.at(2).Hurt.of(me)", -2).AsNumber());
        var error = Assert.Throws<ExpressionException>(() => game.Eval("tables.Lanes.at(2).Hurt + 1"));
        Assert.Contains("say whose value to read with .of(...)", error.Message);

        var schema = FormulaSchema.Of(JsonSerializer.Deserialize<global::CreateGame>(Game(), Json)!);
        Assert.Equal(FormulaKind.Number, Expression.TypeOf("tables.Lanes.at(0).Damage", schema).Kind);
        Assert.Equal(FormulaKind.Number, Expression.TypeOf("tables.Lanes.at(0).Hurt.of(me)", schema).Kind);
        Assert.Equal(FormulaKind.Variable, Expression.TypeOf("tables.Lanes.at(0).Hurt", schema).Kind);
    }

    [Fact]
    public void Set_Add_To_and_Advance_change_each_rows_own_variable()
    {
        var added = Played(EachLane(Add("lane.Damage", "lane.Points")));
        Assert.Equal(("2", "15", "1"), (Value(added, "Damage_Left"), Value(added, "Damage_Middle"), Value(added, "Damage_Right")));

        var set = Played(EachLane(Set("lane.Damage", "lane.Points * 3")));
        Assert.Equal(("6", "15", "3"), (Value(set, "Damage_Left"), Value(set, "Damage_Middle"), Value(set, "Damage_Right")));

        var advanced = Played(EachLane(Advance("lane.Damage", "2")));
        Assert.Equal(("2", "12", "2"), (Value(advanced, "Damage_Left"), Value(advanced, "Damage_Middle"), Value(advanced, "Damage_Right")));
    }

    [Fact]
    public void A_players_variable_from_the_column_changes_for_the_players_the_step_names()
    {
        var game = Played(EachLane(Add("lane.Hurt", "lane.Points", "lane.Player")));
        Assert.Equal(("2", "0", "1"), (Value(game, "Hurt_Left", -1), Value(game, "Hurt_Middle", -1), Value(game, "Hurt_Right", -1)));
        Assert.Equal("5", Value(game, "Hurt_Middle", -2));
    }

    [Fact]
    public void A_formula_naming_a_variable_without_a_row_is_said_while_playing()
    {
        // tables.Lanes.Damage is every row's: the step can't tell which one
        var game = Played($$"""{"description": "Fight", "triggers": [{"id": -9, "parameters": []}], "actions": [{{Add("tables.Lanes.Damage", "1")}}]}""");
        Assert.Equal("0", Value(game, "Damage_Left"));
        Assert.Contains(game.Room.PendingProblems, p => p.Contains("say which row"));
    }

    [Fact]
    public void The_checker_finds_a_wrong_kind_a_missing_variable_a_missing_whose_and_a_box_naming_no_variable()
    {
        Assert.Empty(Problems(Game(EachLane(Add("lane.Damage", "lane.Points"), Add("lane.Hurt", "lane.Hurt.of(lane.Player) + 1", "lane.Player")))));

        Assert.Contains(Problems(Game(left: "Hurt_Left")), c => c.Message.Contains("Hurt_Left is a player's number") &&
                                                                c.Message.Contains("holds a number of the game variables") &&
                                                                c.At == "/tables/0/rows/0/Damage");
        Assert.Contains(Problems(Game(left: "Damage_Lft")), c => c.Message.Contains("\"Damage_Lft\" is not a variable of the game"));
        Assert.Contains(Problems(Game(damage: "\"of\": \"game wish\"")), c => c.Message.Contains("so it says which kind"));

        Assert.Contains(Problems(Game(EachLane(Set("9", "lane.Hurt + 1")))), c => c.Message.Contains("say whose value to read"));
        // A number column gives a number (filled in as the row's value): no variable of the game
        Assert.Contains(Problems(Game(EachLane(Add("lane.Points", "1")))), c => c.Message.Contains("which is no variable of the game"));
        Assert.Contains(Problems(Game(EachLane(Add("lane.Lane", "1")))), c => c.Message.Contains("names no variable"));
        Assert.Contains(Problems(Game(EachLane(Set("lane.Damage", "lane.Damage.of(me)")))), c => c.Message.Contains("leave .of() out"));
    }

    [Fact]
    public void Renaming_a_variable_renames_the_cells_that_name_it()
    {
        var result = NameChanges.Rename(JsonNode.Parse(Game())!.AsObject(), NameKinds.Variable, "Damage_Left", "Damage_West");
        Assert.Empty(result.Problems);
        Assert.Equal("Damage_West", result.Game!["tables"]![0]!["rows"]![0]!["Damage"]!.GetValue<string>());
        Assert.Equal("Damage_Middle", result.Game!["tables"]![0]!["rows"]![1]!["Damage"]!.GetValue<string>());

        var uses = NameUses.Of(JsonNode.Parse(Game())!.AsObject());
        Assert.Contains(uses.First(t => t.Kind == NameKinds.Variable && t.Name == "Damage_Right").Places,
            p => p.Pointer == "/tables/0/rows/2/Damage");
    }

    [Fact]
    public void A_rule_watching_a_variable_the_column_holds_sees_the_step_change_it()
    {
        var watching = $$"""{"description": "Watch", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "5"}]}], "actions": [{{Add("Total", "1")}}]}""";
        var looping = $$"""{"description": "Echo", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "5"}]}], "actions": [{"each": "Lanes", "as": "lane", "actions": [{{Add("lane.Damage", "1")}}]}]}""";
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(watching + ", " + looping), Json)!);
        Assert.Contains(checks, c => c.Message.StartsWith("Rule 2 (Echo) can keep starting itself: it changes Damage_Right"));
        Assert.DoesNotContain(checks, c => c.Message.StartsWith("Rule 1 (Watch) can keep starting itself"));
    }

    [Fact]
    public void The_log_says_which_variable_in_words()
    {
        var game = new TestGame(Game());
        var step = JsonSerializer.Deserialize<Card_Game_Engine.Models.Global.Classes.Action>(Add("lane.Damage", "1"), Json)!;
        Assert.Contains("the Damage of lane", Sentences.Describe(step, game.Room));
    }
}

using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>v0.52 (n-table-find): find(Column = value, ...) gives one row or nothing; where(Column = value) a list.</summary>
public class FindTests
{
    // Red holds lanes 0 and 1, Blue lane 2; Hand cells 4 (Red) and 5 (Blue)
    private const string Game = """
        {
          "width": 3, "height": 2, "startingPosition": 3, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 9, "suit": 4}],
          "tables": [
            {"id": 1, "name": "Lanes",
             "columns": [{"name": "Player", "type": "player"}, {"name": "Lane", "type": "number"}, {"name": "Cell", "type": "cell"}],
             "rows": [{"Player": "Red", "Lane": 1, "Cell": 0}, {"Player": "Red", "Lane": 2, "Cell": 1}, {"Player": "Blue", "Lane": 1, "Cell": 2}]},
            {"id": 2, "name": "Seats",
             "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}],
             "rows": [{"Player": "Red", "Hand": 4}, {"Player": "Blue", "Hand": 5}]}
          ],
          "rules": []
        }
        """;

    [Fact]
    public void Find_names_the_values_of_one_row()
    {
        var game = new TestGame(Game);
        Assert.Equal(1, game.Eval("tables.Lanes.find(Player = me, Lane = 2).Cell", -1).AsNumber());
        Assert.Equal(2, game.Eval("tables.Lanes.find(Player = Blue).Cell").AsNumber());
        Assert.Equal(1, game.Eval("tables.Lanes.find(r => r.Lane = 2).Cell").AsNumber());
    }

    [Fact]
    public void Find_with_no_match_is_nothing()
    {
        var game = new TestGame(Game);
        Assert.True(game.Eval("tables.Lanes.find(Player = Blue, Lane = 2)").IsNothing);
    }

    [Fact]
    public void Find_with_several_matches_is_a_mistake_never_a_pick()
    {
        var game = new TestGame(Game);
        var mistake = Assert.Throws<ExpressionException>(() => game.Eval("tables.Lanes.find(Player = Red).Cell"));
        Assert.Contains("more than one row matches", mistake.Message);
        Assert.Contains("use where()", mistake.Message);
    }

    [Fact]
    public void Where_by_values_gives_a_list()
    {
        var game = new TestGame(Game);
        Assert.Equal(2, game.Eval("tables.Lanes.where(Player = me).count", -1).AsNumber());
        Assert.Equal(1, game.Eval("tables.Lanes.where(Player = me, Lane = 1).count", -1).AsNumber());
    }

    [Fact]
    public void Find_goes_back_from_a_cell_to_its_row()
    {
        var game = new TestGame(Game);
        Assert.True(game.Eval("tables.Seats.find(Hand = 5).Player = Blue").AsBool());
    }

    [Fact]
    public void Find_works_on_any_list_by_its_items_values()
    {
        var game = new TestGame(Game);
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.True(game.Eval("game.players.find(Score = 3)").IsNothing);
        Assert.Equal(2, game.Eval("game.players.where(Score = 0).count").AsNumber());
    }

    [Fact]
    public void A_name_that_is_no_column_is_said_before_play()
    {
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(Game, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var problems = Expression.TypeProblems("tables.Lanes.find(Colour = Red)", FormulaSchema.Of(game));
        Assert.Contains(problems, p => p.Contains("Colour"));
    }

    [Fact]
    public void The_checker_warns_when_the_columns_a_find_names_repeat()
    {
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(Game.Replace("\"rules\": []",
            "\"rules\": [{\"triggers\": [{\"id\": 0, \"parameters\": []}], \"actions\": [" +
            "{\"id\": 6, \"parameters\": [{\"id\": 12, \"value\": \"1\"}, {\"id\": 9, \"value\": \"tables.Lanes.find(Player = me).Lane\"}, {\"id\": 10, \"value\": \"-1\"}]}, " +
            "{\"id\": 6, \"parameters\": [{\"id\": 12, \"value\": \"1\"}, {\"id\": 9, \"value\": \"tables.Lanes.find(Player = me, Lane = 1).Lane\"}, {\"id\": 10, \"value\": \"-1\"}]}]}]"),
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var checks = Card_Game_Engine.Engine.Checks.GameChecker.Check(game).Where(c => c.Message.Contains("can match more than one row")).ToList();
        var check = Assert.Single(checks);
        Assert.StartsWith("tables.Lanes.find(Player = me) can match more than one row: 2 rows of Lanes have the same Player (Red)", check.Message);
        Assert.Equal("/rules/0/actions/0/parameters/1/value", check.At);
    }

    [Fact]
    public void Renaming_a_column_renames_it_in_find_and_where()
    {
        var game = System.Text.Json.Nodes.JsonNode.Parse(Game.Replace("\"rules\": []",
            "\"rules\": [{\"triggers\": [{\"id\": 0, \"parameters\": []}], \"actions\": [" +
            "{\"id\": 6, \"parameters\": [{\"id\": 12, \"value\": \"1\"}, {\"id\": 9, \"value\": \"tables.Lanes.find(Player = me, Lane = 1).Lane + tables.Lanes.where(Lane = 2).count\"}, {\"id\": 10, \"value\": \"-1\"}]}]}]"))!.AsObject();
        var result = Card_Game_Engine.Engine.Names.NameChanges.Rename(game, Card_Game_Engine.Engine.Names.NameKinds.Column, "Lane", "Slot", "Lanes");

        Assert.Empty(result.Problems);
        Assert.Equal("tables.Lanes.find(Player = me, Slot = 1).Slot + tables.Lanes.where(Slot = 2).count",
            result.Game!["rules"]![0]!["actions"]![0]!["parameters"]![1]!["value"]!.GetValue<string>());
    }
}

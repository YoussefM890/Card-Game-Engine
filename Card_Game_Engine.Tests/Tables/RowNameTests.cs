using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Tables;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// v0.52: a "for each row" part may name its row ("as": "lane"), so a block inside another "for each" says which
/// row it means: lane.Player is the Lanes row's, row.Player (or seat.Player) the one around it.
/// </summary>
public class RowNameTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // Seats: South, West, North. Lanes: South 2, West 5, South 1 (both tables have a column Player).
    private static string Game(string rules) => $$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "West"}, {"id": -3, "role": "North"}],
          "variables": [{"id": 2, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "tables": [
            {"id": 1, "name": "Seats", "key": "Player", "columns": [{"name": "Player", "type": "player"}],
             "rows": [{"Player": "South"}, {"Player": "West"}, {"Player": "North"}]},
            {"id": 2, "name": "Lanes", "columns": [{"name": "Player", "type": "player"}, {"name": "Points", "type": "number"}],
             "rows": [{"Player": "South", "Points": 2}, {"Player": "West", "Points": 5}, {"Player": "South", "Points": 1}]}
          ],
          "manualTriggers": [{"id": -9, "name": "Count", "visibleTo": [-1]}],
          "rules": [{{rules}}]
        }
        """;

    private static string Add(string value, string player) =>
        $$"""{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "{{value}}"}, {"id": 10, "value": "{{player}}"}]}""";

    private static string Rule(string head, params string[] items) =>
        $$"""{{{head}}, "description": "Count", "triggers": [{"id": -9, "parameters": []}], "actions": [{{string.Join(", ", items)}}]}""";

    private static string Block(string head, params string[] items) => $$"""{{{head}}, "actions": [{{string.Join(", ", items)}}]}""";

    private static (int, int, int) Scores(string rules)
    {
        var game = new TestGame(Game(rules));
        game.Room.RuleService.FireTriggerIfFound(-9);
        int Of(int p) => int.Parse(game.Room.VariableValues.Get(game.Var("Score").Id, p) ?? "0");
        return (Of(-1), Of(-2), Of(-3));
    }

    private static List<GameCheck> Check(string rules) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(rules), Json)!)
            .Where(c => c.Message.Contains("inside the one for each row")).ToList();

    [Fact]
    public void A_named_inner_row_and_the_outer_row_are_both_reached()
    {
        // The PO's case: each seat adds up its own lanes
        var rules = Rule("\"each\": \"Seats\"",
            Block("\"each\": \"Lanes\", \"as\": \"lane\", \"where\": \"lane.Player = row.Player\"", Add("lane.Points", "row.Player")));
        Assert.Equal((3, 5, 0), Scores(rules));
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(rules), Json)!);
        Assert.Equal("", string.Join(" | ", checks.Where(c => c.Severity is CheckSeverityEnum.Error or CheckSeverityEnum.Warning && !c.Message.Contains("cell only they can see") && !c.Message.Contains("no move permissions")).Select(c => c.Message)));
    }

    [Fact]
    public void A_named_outer_row_leaves_row_to_the_block()
    {
        Assert.Equal((3, 5, 0), Scores(Rule("\"each\": \"Seats\", \"as\": \"seat\"",
            Block("\"each\": \"Lanes\", \"where\": \"row.Player = seat.Player\"", Add("row.Points", "seat.Player")))));
    }

    [Fact]
    public void The_same_table_nested_under_two_names_pairs_its_rows()
    {
        // Each seat counts the other seats
        Assert.Equal((2, 2, 2), Scores(Rule("\"each\": \"Seats\", \"as\": \"seat\"",
            Block("\"each\": \"Seats\", \"where\": \"row.Player <> seat.Player\"", Add("1", "seat.Player")))));
    }

    [Fact]
    public void A_name_is_written_in_any_capitals_and_reaches_the_row_itself()
    {
        Assert.Equal((0, 0, 1), Scores(Rule("\"each\": \"Seats\", \"as\": \"Seat\"",
            Block("\"each\": \"Lanes\", \"as\": \"lane\", \"where\": \"seat = tables.Seats.last and lane = tables.Lanes.first\"", Add("1", "SEAT.Player")))));
    }

    [Fact]
    public void Nested_rows_both_called_row_are_warned_about_where_row_can_only_mean_the_outer_one()
    {
        var column = Check(Rule("\"each\": \"Seats\"",
            Block("\"each\": \"Lanes\", \"where\": \"row.Player = game.Turn\"", Add("row.Points", "row.Player"))));
        Assert.Single(column);
        Assert.Contains("row.Player there means the Seats row's Player (both tables have a column Player)", column[0].Message);
        Assert.Contains("as lane / as seat", column[0].Message);
        Assert.Equal(CheckSeverityEnum.Warning, column[0].Severity);

        var bare = Check(Rule("\"each\": \"Seats\"", Block("\"each\": \"Lanes\", \"where\": \"row = tables.Lanes.first\"", Add("1", "me"))));
        Assert.Contains("row there means the Seats row, not the Lanes row", Assert.Single(bare).Message);

        // Named, or a column only the inner table has: nothing to say
        Assert.Empty(Check(Rule("\"each\": \"Seats\"", Block("\"each\": \"Lanes\", \"as\": \"lane\"", Add("lane.Points", "row.Player")))));
        Assert.Empty(Check(Rule("\"each\": \"Seats\"", Block("\"each\": \"Lanes\"", Add("row.Points", "me")))));
    }

    [Fact]
    public void A_name_that_is_not_one_word_is_said_and_row_is_used()
    {
        var file = JsonNode.Parse(Game(Rule("\"each\": \"Seats\", \"as\": \"the seat\""))) !.AsObject();
        var problems = TableOpening.Open(file);
        Assert.Contains(problems, p => p.Contains("calls its row \"the seat\": a row's name is one word"));
        Assert.Contains(TableOpening.Open(JsonNode.Parse(Game(Rule("\"each\": \"Seats\", \"as\": \"me\"")))!.AsObject()),
            p => p.Contains("calls its row \"me\""));
    }

    [Fact]
    public void Formula_fields_offer_a_named_rows_columns_and_colour_it()
    {
        var game = JsonNode.Parse(Game(""))!.AsObject();
        var offered = NameCompletion.At(game, "lane.", 5, "Seats", new[] { "lane:Lanes" }).Items.Select(i => i.Text).ToList();
        Assert.Contains("Points", offered);
        Assert.Contains(NameCompletion.At(game, "la", 2, "Seats", new[] { "lane:Lanes" }).Items, i => i.Text == "lane");
        var read = NameCompletion.Read(game, "lane.Points", "Seats", new[] { "lane:Lanes" });
        Assert.Contains(read, p => p.Start == 0 && p.Kind == "value");
        Assert.Contains(read, p => p.Start == 5);
        Assert.Empty(NameGuess.Missing(game, "lane.Points > row.Player.Score", "number", new[] { "lane:Lanes" }, "Seats"));
    }
}

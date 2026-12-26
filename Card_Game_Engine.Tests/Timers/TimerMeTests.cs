using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>In a rule a timer's end starts, "me" is the player it ran for: in inner rules and in the condition of a row block too.</summary>
public class TimerMeTests
{
    // Turn_Clock's end counts in Told: 1 for each row whose seat is me, 10 when me is South, 100 when it is my turn.
    private static JsonObject Game(string where = "row.Player = me", bool forSomebody = true)
    {
        var game = (JsonObject)JsonNode.Parse(TimerTests.Game)!;
        game["tables"] = JsonNode.Parse("""
            [{"id": 1, "name": "Seats", "columns": [{"name": "Player", "type": "player"}], "rows": [{"Player": "North"}, {"Player": "South"}, {"Player": "West"}]}]
            """);
        string Add(string value) => $$"""{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "{{value}}"}]}""";
        game["rules"] = JsonNode.Parse($$"""
            [{"name": "go", "description": "Go", "triggers": [{"id": -1, "parameters": []}], "rules": [],
              "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}{{(forSomebody ? """, {"id": 16, "value": "game.Turn"}""" : "")}}]}]},
             {"name": "over", "description": "Over", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [],
              "actions": [{"each": "Seats", "where": "{{where}}", "actions": [{{Add("1")}}]},
                          {"rule": {"name": "south", "description": "South", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "me = South"}]}], "actions": [{{Add("10")}}] } },
                          {"rule": {"name": "mine", "description": "Mine", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "1"}, {"id": 7, "value": "me"}]}], "actions": [{{Add("100")}}] } }]}]
            """);
        return game;
    }

    private static List<GameCheck> Checked(JsonObject game) =>
        GameChecker.Check(game.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!);

    [Theory]
    [InlineData("North", "101")]
    [InlineData("South", "111")]
    public void Me_is_the_player_the_timer_ran_for(string turn, string told)
    {
        var json = Game();
        json["variables"]![0]!["initialValue"] = turn;
        var (game, wall) = TimerTests.Started(json.ToJsonString());
        TimerTests.Press(game, -1, -3); // (West pressed the button: it isn't about them)
        TimerTests.Pass(game, wall, 30);
        Assert.Equal(told, game.Shown("Told"));
        Assert.Empty(game.Room.PendingProblems);
    }

    [Fact]
    public void The_checker_knows_it_and_warns_when_the_timer_runs_for_nobody()
    {
        Assert.DoesNotContain(Checked(Game()), c => c.Message.Contains("\"me\""));

        var said = Checked(Game(forSomebody: false)).Where(c => c.Message.Contains("\"me\"")).ToList();
        Assert.Contains(said, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("starts it for nobody"));
        Assert.DoesNotContain(said, c => c.Severity == CheckSeverityEnum.Error);

        // read only in the condition of the row block
        var only = Game(forSomebody: false);
        only["rules"]![1]!["actions"]!.AsArray().RemoveAt(2);
        only["rules"]![1]!["actions"]!.AsArray().RemoveAt(1);
        Assert.Contains(Checked(only), c => c.Message.Contains("starts it for nobody"));

        // what starts the rule itself is worked out before it runs
        var second = Game();
        second["rules"]![1]!["triggers"]!.AsArray().Add(JsonNode.Parse("""{"id": 8, "parameters": [{"id": 13, "value": "me = South"}]}"""));
        Assert.Contains(Checked(second), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("known only once the rule runs"));
    }

    [Fact]
    public void Me_is_offered_as_someone_types_in_such_a_rule()
    {
        bool Offered(params string[] words) => NameCompletion.At(Game(), "m", 1, words: words).Items.Any(i => i.Text == "me");
        Assert.True(Offered("acts")); // the browser says "acts" for a rule a timer's end starts (rule-words.ts)
        Assert.False(Offered());
    }
}

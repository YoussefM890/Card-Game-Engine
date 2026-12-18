using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// Numbers a game works out itself (v0.45, layer 4): players() and teams() say how many play, and a choice may
/// count as a formula ("100 / players()") worked out for the way to play that was picked, so no variant has to
/// restate it (In Sync's Full climb was 50, 33 and 25, written three times).
/// </summary>
public class WorkedOutNumbersTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Game(string climb = "\"formula\": \"100 / players()\"", string modules = "\"variables\", \"teams\"") => $$"""
        {
          "width": 3, "height": 2, "startingPosition": 0, "modules": [{{modules}}],
          "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Shadow"}],
          "players": [{"id": -1, "role": "South", "teamId": 1}, {"id": -2, "role": "West", "teamId": 2},
                      {"id": -3, "role": "North", "teamId": 1}],
          "variables": [
            {"id": 1, "name": "Level", "type": 0, "scope": 0, "initialValue": "30"},
            {"id": 2, "name": "Goal", "type": 2, "scope": 0, "initialValue": "2",
             "options": [{"id": 1, "name": "Level 8", "number": 8}, {"id": 2, "name": "Full climb", {{climb}} }]}
          ],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}],
          "variants": [
            {"id": "2p", "name": "2 players", "changes": {"players": [{"id": -3, "remove": true}]} },
            {"id": "4p", "name": "4 players", "changes": {"players": [{"id": -4, "role": "East", "teamId": 2, "was": "new"}]} }
          ],
          "rules": []
        }
        """;

    private static global::CreateGame Typed(string json) => JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;

    private static List<string> Errors(string game) =>
        GameChecker.Check(Typed(game)).Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();

    [Fact]
    public void A_formula_can_ask_how_many_play()
    {
        var game = new TestGame(Game());
        Assert.Equal(3, game.Eval("players()").AsNumber());
        Assert.Equal(2, game.Eval("teams()").AsNumber());
        Assert.Equal(17, game.Eval("52 / players()").AsNumber(), 0);
        // Without teams every player is a side of their own
        var solo = Game(modules: "\"variables\"").Replace(", \"teamId\": 1", "").Replace(", \"teamId\": 2", "");
        Assert.Equal(3, new TestGame(solo).Eval("teams()").AsNumber());
        Assert.Equal(33, new TestGame(Game("\"formula\": \"100 / teams()\"").Replace(", \"teamId\": 1", "").Replace(", \"teamId\": 2", "")).Eval("game.Goal + 0").AsNumber());
    }

    [Fact]
    public void A_choice_counts_as_what_its_formula_works_out_to()
    {
        var game = new TestGame(Game());
        Assert.Equal(33, game.Eval("game.Goal + 0").AsNumber());
        Assert.False(game.Eval("game.Level >= game.Goal + 0").AsBool());
        game.Set("Level", "33");
        Assert.True(game.Eval("game.Level >= game.Goal + 0").AsBool());
        Assert.Equal(34, new TestGame(Game("\"formula\": \"max(10, 100 / players()) + teams() - 1\"")).Eval("game.Goal + 0").AsNumber());
    }

    [Fact]
    public void Each_way_to_play_gets_its_own_number_and_the_file_keeps_the_formula()
    {
        var room = new Room("test");
        Assert.Empty(room.LoadGame(Typed(Game())));
        int Climb() => room.Variables.First(v => v.Name == "Goal").Options[1].Number!.Value;
        Assert.Equal(33, Climb());
        Assert.Null(room.SetVariant("2p", out var problems));
        Assert.Empty(problems);
        Assert.Equal(50, Climb());
        Assert.Null(room.SetVariant("4p", out problems));
        Assert.Empty(problems);
        Assert.Equal(25, Climb());
        Assert.Equal("100 / players()", room.GameFile!.Variables[1].Options[1].Formula);
        Assert.Equal("100 / players()", room.SavedGame!.Variables[1].Options[1].Formula);
    }

    [Fact]
    public void A_formula_that_cannot_be_worked_out_when_loading_is_an_error()
    {
        Assert.Empty(Errors(Game()));
        Assert.Empty(Errors(Game("\"number\": 50")));
        Assert.Contains(Errors(Game("\"formula\": \"game.Level * 2\"")), m => m.Contains("\"Full climb\"") && m.Contains("players()"));
        Assert.Contains(Errors(Game("\"formula\": \"100 / (players() - 3)\"")), m => m.Contains("can't be worked out"));
        // The room says so too and plays on with the number it had
        var room = new Room("test");
        Assert.Contains(room.LoadGame(Typed(Game("\"number\": 7, \"formula\": \"game.Level * 2\""))), p => p.Contains("Full climb"));
        Assert.Equal(7, room.Variables.First(v => v.Name == "Goal").Options[1].Number);
    }

    [Fact]
    public void The_checker_knows_players_and_teams_in_a_rule()
    {
        var rule = """
            "rules": [{"triggers": [{"id": 0, "parameters": []}],
                       "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "FORMULA"}]}], "rules": []}]
            """;
        Assert.Empty(Errors(Game().Replace("\"rules\": []", rule.Replace("FORMULA", "100 / players() + teams()"))));
        Assert.NotEmpty(Errors(Game().Replace("\"rules\": []", rule.Replace("FORMULA", "players(3)"))));
        // A function that does not exist is said by the checker, not by the first game that gets there
        Assert.Contains(Errors(Game().Replace("\"rules\": []", rule.Replace("FORMULA", "seats() + 1"))), m => m.Contains("Unknown function seats()"));
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string source = "") => source;

    [Fact]
    public void In_Sync_writes_its_full_climb_once_for_two_three_and_four_players()
    {
        var folder = Path.GetDirectoryName(ThisFile())!;
        while (!Directory.Exists(Path.Combine(folder, "Card_Game_Engine", "ClientApp"))) folder = Path.GetDirectoryName(folder)!;
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(
            Path.Combine(folder, "Card_Game_Engine", "ClientApp", "src", "assets", "library", "in-sync.json")))!;

        // The game says it once; the two variants no longer restate the Goal's choices
        var goal = file["variables"]!.AsArray().First(v => v!["name"]!.GetValue<string>() == "Goal")!;
        var climb = goal["options"]!.AsArray().First(o => o!["name"]!.GetValue<string>() == "Full climb")!.AsObject();
        climb.Remove("number");
        climb["formula"] = "100 / players()";
        foreach (var variant in file["variants"]!.AsArray())
        {
            var changes = variant!["changes"]!.AsObject();
            var variables = changes["variables"]!.AsArray();
            Assert.Equal(goal["id"]!.GetValue<int>(), Assert.Single(variables)!["id"]!.GetValue<int>());
            changes.Remove("variables");
        }

        var room = new Room("test");
        Assert.Empty(room.LoadGame(file.Deserialize<global::CreateGame>(Json)!));
        int Climb() => room.Variables.First(v => v.Name == "Goal").Options.First(o => o.Name == "Full climb").Number!.Value;
        Assert.Equal(50, Climb());
        Assert.Null(room.SetVariant("3-players", out var problems));
        Assert.Empty(problems);
        Assert.Equal(33, Climb());
        Assert.Null(room.SetVariant("4-players", out problems));
        Assert.Empty(problems);
        Assert.Equal(25, Climb());
    }
}

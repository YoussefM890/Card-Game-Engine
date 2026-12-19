using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Tests.Simulation;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.51 (the PO's note 34): a rule for each row whose "when" judges a value but never names the row fires for every
/// row at once (Frontline's ending gave each player "You Won" and "You Lost"): the Checks page says so.
/// </summary>
public class RowsFiringTogetherTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static List<GameCheck> Said(string trigger) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
            {
              "width": 4, "height": 1,
              "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
              "variables": [{"id": 1, "name": "Morale", "type": 0, "scope": 1, "initialValue": "3"}],
              "tables": [{"id": 1, "name": "Seats", "key": "Player",
                          "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}],
                          "rows": [{"id": 1, "Player": "North", "Hand": 0}, {"id": 2, "Player": "South", "Hand": 1}]}],
              "rules": [{"each": "Seats", "triggers": [{{trigger}}],
                         "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 16, "value": "row.Player"}, {"id": 3, "value": "0"}]}],
                         "rules": []}]
            }
            """, Json)!).Where(c => c.Message.Contains("never uses row")).ToList();

    [Fact]
    public void A_variable_trigger_for_any_player_fires_every_row_and_is_said()
    {
        var said = Assert.Single(Said("""{"id": 7, "parameters": [{"id": 19, "value": "1"}, {"id": 5, "value": "1"}]}"""));
        Assert.Contains("runs for every row of Seats", said.Message);
        Assert.Contains("For players to row.Player", said.Message);
        Assert.Equal("/rules/0/triggers/0", said.At);
    }

    [Fact]
    public void A_trigger_that_names_the_row_is_fine()
    {
        Assert.Empty(Said("""{"id": 7, "parameters": [{"id": 19, "value": "1"}, {"id": 17, "value": "row.Player"}, {"id": 5, "value": "1"}]}"""));
        Assert.Empty(Said("""{"id": 4, "parameters": [{"id": 13, "value": "row.Player.Morale < 1"}]}"""));
        Assert.Empty(Said("""{"id": 8, "parameters": [{"id": 13, "value": "row.Player.Morale < 1"}]}"""));
    }

    [Fact]
    public void A_condition_without_row_is_said_and_an_event_is_not()
    {
        Assert.Contains("Name the row", Assert.Single(Said("""{"id": 4, "parameters": [{"id": 13, "value": "game.players.Morale.min < 1"}]}""")).Message);
        // the Condition trigger the builder and the Library use (id 8), as in Frontline
        Assert.Contains("Name the row", Assert.Single(Said("""{"id": 8, "parameters": [{"id": 13, "value": "game.players.Morale.min < 1"}]}""")).Message);
        Assert.Empty(Said("""{"id": 0, "parameters": []}""")); // the game starts: every row reacting is the meaning
    }

    [Theory]
    [MemberData(nameof(LibraryGamesTests.Games), MemberType = typeof(LibraryGamesTests))]
    public void No_library_game_is_told_so(string name)
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json")), Json)!;
        Assert.Empty(GameChecker.Check(game).Where(c => c.Message.Contains("never uses row")).Select(c => c.Message));
    }
}

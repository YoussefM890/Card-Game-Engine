using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Tests.Simulation;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.51 (layer 4): a finding that names its place in its first words gets that place, so the Checks page can group
/// it and offer Go to; one about the whole game gets none.
/// </summary>
public class CheckPlacesTests
{
    private static readonly global::CreateGame Game = JsonSerializer.Deserialize<global::CreateGame>("""
        {
          "width": 2, "height": 1,
          "players": [{"id": 1, "role": "North"}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1}, {"id": 2, "name": "Round", "type": 0, "scope": 0}],
          "tables": [{"id": 1, "name": "Seats", "columns": [{"name": "Player", "type": "player"}], "rows": []}],
          "manualTriggers": [{"id": 1, "name": "Pass"}, {"id": 2, "name": "Knock"}],
          "rules": [{"triggers": [], "actions": [], "rules": []},
                    {"triggers": [], "actions": [], "rules": [{"triggers": [], "actions": [], "rules": []}, {"triggers": [], "actions": [], "rules": []}]}]
        }
        """, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Theory]
    [InlineData("Rule 2 (Deal): formula \"x\" ...", "/rules/1")]
    [InlineData("Rule 2.2 (Even round): ...", "/rules/1/actions/1/rule")]
    [InlineData("Inner rules 2.1 (Phase) ...", "/rules/1/actions/0/rule")]
    [InlineData("Rule 9: ...", "/rules")]
    [InlineData("Button \"Knock\" resets ...", "/manualTriggers/1")]
    [InlineData("Table \"Seats\" has no columns.", "/tables/0")]
    [InlineData("Variable \"Round\" ...", "/variables/1")]
    [InlineData("Move permission 3 (Hand moves) ...", "/permissions/entries/2")]
    [InlineData("Move permissions deny every move ...", "/permissions")]
    [InlineData("The board isn't symmetric ...", "/grid")]
    [InlineData("Cells 3, 4 ...", "/grid")]
    [InlineData("Player 1 has no cell only they can see.", "/players")]
    [InlineData("North sits at the bottom", null)]
    [InlineData("This game is written in the formula language from before v0.50 ...", null)]
    [InlineData("3 parameters are set to their default value ...", "/rules")]
    public void A_finding_gets_the_place_its_first_words_name(string message, string? place) =>
        Assert.Equal(place, GameChecker.PlaceOf(message, Game));

    [Theory]
    [MemberData(nameof(LibraryGamesTests.Games), MemberType = typeof(LibraryGamesTests))]
    public void Every_place_given_opens_in_the_builder(string name)
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var pages = new[] { "rules", "manualTriggers", "permissions", "variables", "tests", "functions", "tables", "grid", "startingPosition",
            "players", "teams", "cardColumns", "cardShows", "startingDeck" };
        foreach (var check in GameChecker.Check(game).Where(c => c.At != null))
            Assert.Contains(check.At!.Split('/')[1], pages);
    }
}

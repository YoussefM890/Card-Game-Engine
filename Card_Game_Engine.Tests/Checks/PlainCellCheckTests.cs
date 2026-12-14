using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// Cells that say too little (v0.44): a cell nothing uses that is not marked as not used, and a cell the game
/// uses that does not say who sees its cards.
/// </summary>
public class PlainCellCheckTests
{
    private static List<GameCheck> Check(string json) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    /// <summary>A 3 x 2 board: Deck 0 deals to Pile 1; cells 2 to 5 are given by each test.</summary>
    private static string Game(string moreCells) => """
        {"width": 3, "height": 2, "startingPosition": 0,
         "players": [{"id": -1, "role": "Seat 1", "perspective": 1}],
         "grid": {"0": {"id": 0, "visibility": 3, "label": "Deck"}, "1": {"id": 1, "visibility": 2, "label": "Pile"}
        """ + moreCells + """
         },
         "rules": [{"id": 1, "description": "Deal", "triggers": [{"id": 0, "parameters": []}],
                    "actions": [{"id": 2, "parameters": [{"id": 0, "value": "1"}, {"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}],
                    "rules": []}]}
        """;

    [Fact]
    public void Cells_nothing_uses_that_are_not_marked_get_a_tip()
    {
        var checks = Check(Game(""));
        var tip = Assert.Single(checks, c => c.Message.Contains("plain cells"));
        Assert.Equal(CheckSeverityEnum.Tip, tip.Severity);
        Assert.StartsWith("Cells 2, 3, 4, 5 are plain cells", tip.Message);
    }

    [Fact]
    public void Marked_as_not_used_labelled_or_covered_by_a_merged_cell_is_fine()
    {
        var checks = Check(Game("""
            , "2": {"id": 2, "unused": true},
              "3": {"id": 3, "visibility": 2, "label": "Spare", "mergeTo": 4},
              "5": {"id": 5, "unused": true}
            """));
        Assert.DoesNotContain(checks, c => c.Message.Contains("plain cell"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("who sees the cards"));
    }

    [Fact]
    public void A_cell_the_game_uses_without_a_visibility_gets_a_tip()
    {
        var checks = Check("""
            {"width": 2, "height": 1, "startingPosition": 0,
             "players": [{"id": -1, "role": "Seat 1", "perspective": 1}],
             "grid": {"0": {"id": 0, "visibility": 3, "label": "Deck"}, "1": {"id": 1, "label": "Pile"}},
             "rules": [{"id": 1, "description": "Deal", "triggers": [{"id": 0, "parameters": []}],
                        "actions": [{"id": 2, "parameters": [{"id": 0, "value": "1"}, {"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}],
                        "rules": []}]}
            """);
        var tip = Assert.Single(checks, c => c.Message.Contains("who sees the cards"));
        Assert.Equal(CheckSeverityEnum.Tip, tip.Severity);
        Assert.StartsWith("Cell 1 does not say", tip.Message);
    }

    [Fact]
    public void A_table_played_by_hand_is_left_alone()
    {
        var checks = Check("""
            {"width": 3, "height": 3, "startingPosition": 4,
             "players": [{"id": -1, "role": "Seat 1", "perspective": 1}],
             "grid": {}, "rules": []}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("plain cell"));
        Assert.DoesNotContain(checks, c => c.Message.Contains("who sees the cards"));
    }
}

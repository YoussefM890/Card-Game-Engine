using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The board-size tips (v0.35): empty edges, and more than 7 rows as a seat sees the board.</summary>
public class BoardSizeCheckTests
{
    private static List<GameCheck> Check(string json) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    private static string Players(params int[] sides) =>
        "[" + string.Join(",", sides.Select((s, i) =>
            "{\"id\": " + -(i + 1) + ", \"role\": \"Seat " + (i + 1) + "\", \"perspective\": " + s + "}")) + "]";

    [Fact]
    public void Empty_edges_are_named_side_by_side()
    {
        // 6 wide, 5 tall; only column 2, rows 1 to 3 are used
        var checks = Check($$$"""
            {"width": 6, "height": 5, "startingPosition": 8, "players": {{{Players(1, 2)}}},
             "grid": {"8": {"id": 8, "visibility": 3, "label": "Deck"},
                      "14": {"id": 14, "visibility": 2, "label": "Table"},
                      "20": {"id": 20, "visibility": 2, "label": "Discard"}},
             "rules": []}
            """);
        var tip = Assert.Single(checks, c => c.Message.StartsWith("Nothing uses"));
        Assert.Equal(CheckSeverityEnum.Tip, tip.Severity);
        Assert.Contains("the top row, the bottom row, the left 2 columns, the right 3 columns", tip.Message);
    }

    [Fact]
    public void A_merged_hand_reaching_the_edge_uses_it()
    {
        var checks = Check($$$"""
            {"width": 3, "height": 3, "startingPosition": 4, "players": {{{Players(1, 2)}}},
             "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-2], "label": "Seat 2 hand", "mergeTo": 2},
                      "4": {"id": 4, "visibility": 3, "label": "Deck"},
                      "6": {"id": 6, "visibility": 4, "visibleTo": [-1], "label": "Seat 1 hand", "mergeTo": 8}},
             "rules": []}
            """);
        Assert.DoesNotContain(checks, c => c.Message.StartsWith("Nothing uses"));
    }

    [Fact]
    public void Side_seats_see_a_wide_board_turned()
    {
        // 9 x 5 is fine for the top and bottom seats but 9 rows tall for the left and right ones
        var checks = Check($$$"""
            {"width": 9, "height": 5, "startingPosition": 22, "players": {{{Players(1, 2, 3, 4)}}},
             "grid": {"1": {"id": 1, "visibility": 2, "label": "Top", "mergeTo": 7},
                      "9": {"id": 9, "visibility": 2, "label": "Left", "mergeTo": 27},
                      "17": {"id": 17, "visibility": 2, "label": "Right", "mergeTo": 35},
                      "22": {"id": 22, "visibility": 3, "label": "Deck"},
                      "37": {"id": 37, "visibility": 2, "label": "Bottom", "mergeTo": 43}},
             "rules": []}
            """);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("9 rows tall as the players on the left and right"));
    }

    [Fact]
    public void Seven_by_seven_for_four_players_gets_no_size_tip()
    {
        var checks = Check($$$"""
            {"width": 7, "height": 7, "startingPosition": 24, "players": {{{Players(1, 2, 3, 4)}}},
             "grid": {"1": {"id": 1, "visibility": 2, "label": "Top", "mergeTo": 5},
                      "7": {"id": 7, "visibility": 2, "label": "Left", "mergeTo": 35},
                      "13": {"id": 13, "visibility": 2, "label": "Right", "mergeTo": 41},
                      "24": {"id": 24, "visibility": 3, "label": "Deck"},
                      "43": {"id": 43, "visibility": 2, "label": "Bottom", "mergeTo": 47}},
             "rules": []}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("rows tall") || c.Message.StartsWith("Nothing uses"));
    }
}

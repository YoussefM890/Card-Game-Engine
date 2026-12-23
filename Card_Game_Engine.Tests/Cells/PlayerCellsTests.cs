using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.55, Outline when empty: an empty cell only the rules use draws no outline, unless its setting says otherwise.</summary>
public class PlayerCellsTests
{
    // 0, 1: the hands. 2: a spot players drop on. 3: the discard pile only rules fill. 4: the deck. 5: an offer place.
    private const string Game = """
        {
          "width": 6, "height": 1, "startingPosition": 4,
          "modules": ["variables", "permissions"],
          "players": [{"id": -1, "role": "A"}, {"id": -2, "role": "B"}],
          "grid": {
            "0": {"id": 0, "label": "A hand"}, "1": {"id": 1, "label": "B hand"}, "2": {"id": 2, "label": "Spot"},
            "3": {"id": 3, "label": "Discard"}, "4": {"id": 4, "label": "Deck"}, "5": {"id": 5, "label": "Offer"}
          },
          "variables": [{"id": 1, "name": "Giver", "type": 3, "scope": 0}, {"id": 2, "name": "Taken", "type": 5, "scope": 0},
                        {"id": 3, "name": "Place", "type": 6, "scope": 0}],
          "tables": [{"name": "Seats", "key": "Player", "columns": [
              {"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}, {"name": "Offer", "type": "cell"}],
            "rows": [{"Player": "A", "Hand": 0, "Offer": 5}, {"Player": "B", "Hand": 1, "Offer": 5}]}],
          "permissions": {"denyByDefault": true, "entries": [
            {"effect": 0, "each": "Seats", "playerIds": ["row.Player"], "cells": ["row.Hand"], "direction": 0, "when": "game.Giver = me"},
            {"effect": 0, "cells": [2], "direction": 1}]},
          "manualTriggers": [],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "rules": []
        }
        """;

    private const string Take = """
        "manualTriggers": [{"id": -1, "name": "Take", "startsWith": 1, "picks": [{"variable": 2, "from": ["CELLS"]}]}]
        """;

    private static int[] Quiet(string game) => new TestGame(game).Room.GetTransferGrid("nobody").Where(c => c.Quiet).Select(c => c.Id).ToArray();

    [Fact]
    public void Only_the_cells_players_take_from_or_drop_on_keep_their_outline() => Assert.Equal(new[] { 3, 4, 5 }, Quiet(Game));

    [Fact]
    public void A_cell_picked_from_keeps_it_also_when_a_table_says_which() =>
        Assert.Equal(new[] { 3, 4 }, Quiet(Game.Replace("\"manualTriggers\": []", Take.Replace("CELLS", "game.Giver.Offer"))));

    [Fact]
    public void When_the_cells_cant_be_told_every_cell_keeps_it() =>
        Assert.Empty(Quiet(Game.Replace("\"manualTriggers\": []", Take.Replace("CELLS", "game.Place"))));

    [Fact]
    public void Without_move_permissions_every_move_is_free_so_every_cell_keeps_it() =>
        Assert.Empty(Quiet(Game[..Game.IndexOf("\"permissions\": {", StringComparison.Ordinal)]
            .Replace("\"variables\", \"permissions\"", "\"variables\"") + Game[Game.IndexOf("\"manualTriggers\"", StringComparison.Ordinal)..]));

    [Fact]
    public void When_everything_is_allowed_only_a_plain_ban_for_everyone_takes_it()
    {
        var open = Game.Replace("\"denyByDefault\": true", "\"denyByDefault\": false").Replace("{\"effect\": 0, \"cells\": [2], \"direction\": 1}",
            "{\"effect\": 1, \"cells\": [3], \"direction\": 2}, {\"effect\": 1, \"cells\": [4], \"direction\": 2, \"when\": \"game.Giver = me\"}");
        Assert.Equal(new[] { 3 }, Quiet(open));
    }

    [Fact]
    public void Always_and_never_say_it_themselves()
    {
        var said = Game.Replace("\"label\": \"Discard\"", "\"label\": \"Discard\", \"outline\": \"always\"")
            .Replace("\"label\": \"Spot\"", "\"label\": \"Spot\", \"outline\": \"Never\"");
        Assert.Equal(new[] { 2, 4, 5 }, Quiet(said));
    }

    [Fact]
    public void A_wrong_word_is_an_error()
    {
        var wrong = Game.Replace("\"label\": \"Discard\"", "\"label\": \"Discard\", \"outline\": \"yes\"");
        var game = System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(wrong,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Contains(new Models.Global.Classes.Room("test").LoadGame(game), problem => problem.Contains("outline is \"yes\""));
        Assert.Contains(GameChecker.Check(game), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("outline is \"yes\""));
    }

    [Theory]
    [InlineData("hearts", new[] { 0, 6, 24, 42, 48 })] // the tricks and the deck; the pass places say Always
    [InlineData("war", new[] { 0, 4, 10, 14 })] // the battle places say Always
    [InlineData("old-maid", new[] { 9, 29 })] // the offer places are picked from
    public void In_the_library(string game, int[] quiet)
    {
        var json = File.ReadAllText(Path.Combine(LibraryFolder(), game + ".json"));
        var named = new TestGame(json).Room.GetTransferGrid("nobody").Where(c => c.Quiet && !string.IsNullOrEmpty(c.Label)).Select(c => c.Id);
        Assert.Equal(quiet, named);
    }

    private static string LibraryFolder([System.Runtime.CompilerServices.CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", "src", "assets", "library"));
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.59, Shown: a cell is on a player's table only while a formula is true. Looks only.</summary>
public class CellShownTests
{
    // The deck (0), a vault for one phase (1), a tray for whoever's turn it is (2)
    private const string Game = """
        {
          "width": 3, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Phase", "scope": 0, "type": 2, "initialValue": "1", "options": [{"id": 1, "name": "Dealing"}, {"id": 2, "name": "Vault"}]},
            {"id": 2, "name": "Turn", "scope": 0, "type": 3, "initialValue": "-1"}
          ],
          "permissions": {"denyByDefault": true, "entries": []},
          "grid": {
            "0": {"id": 0, "visibility": 3, "label": "Deck"},
            "1": {"id": 1, "visibility": 3, "label": "Vault", "shownWhen": "game.Phase = Vault"},
            "2": {"id": 2, "visibility": 2, "label": "Tray", "shownWhen": "me = game.Turn"}
          },
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "rules": []
        }
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static global::CreateGame File(string game) => JsonSerializer.Deserialize<global::CreateGame>(game, Json)!;

    private static Room Table(string game = Game)
    {
        var room = new Room("shown");
        room.AddUser(new User("one", true, "One"));
        room.AddUser(new User("two", false, "Two"));
        room.AddUser(new User("watcher", false, "Watcher"));
        room.LoadGame(File(game));
        room.AssignPlayerToUser("one", -1);
        room.AssignPlayerToUser("two", -2);
        return room;
    }

    private static string Hidden(Room room, string user) => string.Join(",", room.GetTransferGrid(user).Where(c => c.Hidden).Select(c => c.Id));

    [Fact]
    public void Each_player_sees_the_cells_in_use()
    {
        var room = Table();
        Assert.Equal(("1", "1,2", "1"), (Hidden(room, "one"), Hidden(room, "two"), Hidden(room, "watcher"))); // whoever watches sees every player's
        room.VariableValues.Set(1, 0, "2");
        room.VariableValues.Set(2, 0, "-2");
        Assert.Equal(("2", "", ""), (Hidden(room, "one"), Hidden(room, "two"), Hidden(room, "watcher")));
        Assert.True(room.Grid[1].DeepCopy().Same(room.Grid[1]));
    }

    [Fact]
    public void A_formula_that_fails_hides_nothing_and_is_told_once()
    {
        var room = Table(Game.Replace("game.Phase = Vault", "game.Phase = Vault and number(\\\"x\\\") > 1"));
        room.VariableValues.Set(1, 0, "2");
        Assert.DoesNotContain("1", Hidden(room, "one"));
        Hidden(room, "two");
        Assert.True(room.PendingProblems.Count(p => p.Contains("Vault (shown while)")) <= 1);
    }

    [Fact]
    public void The_checker_reads_it_and_tells_what_a_player_would_miss()
    {
        List<string> Told(string game) => GameChecker.Check(File(game)).Select(c => $"{c.Severity} {c.At} {c.Message}").Where(m => m.Contains("shown") || m.Contains("only while")).ToList();
        Assert.Empty(Told(Game));
        Assert.Contains(Told(Game.Replace("game.Phase = Vault", "game.Fase = Vault")), m => m.StartsWith("Error") && m.Contains("Cell 1 (Vault): shown while") && m.Contains("game.Fase"));
        Assert.Contains(Told(Game.Replace("\"startingPosition\": 0", "\"startingPosition\": 1")), m => m.StartsWith("Tip /grid/1/shownWhen") && m.Contains("the starting deck lies there"));
        string Line(string when) => Game.Replace("\"entries\": []", $$"""{"entries": 1}""").Replace("""{"entries": 1}""", $$"""
            "entries": [{"id": 1, "effect": 0, "direction": 1, "cells": [1]{{when}}}]
            """);
        Assert.Contains(Told(Line("")), m => m.StartsWith("Tip /grid/1/shownWhen") && m.Contains("a card can go out of sight"));
        Assert.Empty(Told(Line(", \"when\": \"game.Phase = Vault\"")));
    }

    [Fact]
    public void In_code_it_is_a_setting_of_the_cell_and_follows_names_and_cells()
    {
        var file = JsonNode.Parse(Game)!.AsObject();
        var code = CodeWriter.Write(file);
        Assert.Contains("shown_when=game.Phase == \"Vault\"", code.Replace("Phase.Vault", "\"Vault\""));
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal("game.Phase = Vault", back.Game["grid"]!["1"]!["shownWhen"]!.ToString());
        Assert.Equal("me = game.Turn", back.Game["grid"]!["2"]!["shownWhen"]!.ToString());
        Assert.Equal(code, CodeWriter.Write(back.Game));
    }
}

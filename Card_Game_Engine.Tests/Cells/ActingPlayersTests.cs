using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.42: the table glows the plates of the players who can act, and puts a plate beside its player's hand.</summary>
public class ActingPlayersTests
{
    // Seat 1 may play from their hand (cell 0); Seat 2 has a hand (cell 1) but no permission. Cell 2: the discard.
    private const string Game = """
        {
          "width": 3, "height": 1, "startingPosition": 2,
          "modules": ["permissions"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "grid": {
            "0": {"id": 0, "visibility": 4, "visibleTo": [-1], "label": "Hand 1"},
            "1": {"id": 1, "visibility": 4, "visibleTo": [-2], "label": "Hand 2"},
            "2": {"id": 2, "visibility": 2, "label": "Discard"}
          },
          "permissions": {"denyByDefault": true, "entries": [
            {"effect": 0, "playerIds": [-1], "cells": [0], "direction": 0},
            {"effect": 0, "playerIds": [-1], "cells": [2], "direction": 1}]},
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}],
          "rules": []
        }
        """;

    private static TestGame Started()
    {
        var game = new TestGame(Game);
        game.Room.Started = true;
        game.Place("5 of Hearts", 0);
        game.Place("6 of Spades", 1);
        return game;
    }

    [Fact]
    public void Only_the_player_who_may_move_is_acting()
    {
        var game = Started();
        Assert.Equal(new List<int> { -1 }, GameBroadcaster.ActingPlayers(game.Room));
    }

    [Fact]
    public void Nobody_is_acting_before_the_start_and_after_the_end()
    {
        var game = new TestGame(Game);
        Assert.Empty(GameBroadcaster.ActingPlayers(game.Room));
        game = Started();
        game.Room.End("Done", "");
        Assert.Empty(GameBroadcaster.ActingPlayers(game.Room));
    }

    [Fact]
    public void A_hand_belongs_to_the_one_player_who_sees_it()
    {
        var grid = Started().Room.GetTransferGrid("someone");
        Assert.Equal(-1, grid[0].OwnerId);
        Assert.Equal(-2, grid[1].OwnerId);
        Assert.Null(grid[2].OwnerId);
    }
}

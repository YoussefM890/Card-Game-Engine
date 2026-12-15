using Card_Game_Engine.Engine.Permissions;

namespace Card_Game_Engine.Tests.Permissions;

/// <summary>
/// Taking a card you can't see from another player's fanned hand (v0.45): such a card is sent without its id, so
/// the player is told which places of the hand they may take from, the move names the place, and the card taken
/// is the one lying there in the order its owner gave the hand.
/// </summary>
public class UnseenCardTests
{
    // Cell 0: Seat 2's hand (only Seat 2 sees it, any card may be taken, its owner may reorder it);
    // 1: Seat 1's hand; 2: the deck (top card only).
    private static TestGame NewGame()
    {
        var game = new TestGame("""
            {
              "width": 3, "height": 1, "startingPosition": 2,
              "modules": ["permissions"],
              "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
              "grid": {
                "0": {"visibility": 4, "visibleTo": [-2], "layout": "fan", "take": "any", "reorder": true},
                "1": {"visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any"}
              },
              "permissions": {"denyByDefault": true, "entries": [
                {"effect": 0, "playerIds": [-1], "cells": [0, 2], "direction": 0},
                {"effect": 0, "playerIds": [-1], "cells": [1], "direction": 1},
                {"effect": 0, "playerIds": [-2], "cells": [0], "direction": 0},
                {"effect": 0, "playerIds": [-2], "cells": [2], "direction": 1}]},
              "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 4}, {"value": 9, "suit": 2}],
              "rules": []
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("5 of Hearts", 0);
        game.Place("6 of Spades", 0);
        game.Place("7 of Spades", 0);
        return game;
    }

    private static List<string> Hand(TestGame game) => game.Room.Grid[0].Cards.Select(c => c.Name).ToList();

    [Fact]
    public void A_player_is_told_the_places_of_the_cards_they_cant_see_not_their_ids()
    {
        var game = NewGame();
        var theirs = MovePermissionEngine.LegalMovesFor(game.Room, -1).Single(m => m.From == 0);
        Assert.Empty(theirs.CardIds!);
        Assert.Equal(new List<int> { 0, 1, 2 }, theirs.Positions);

        // The owner sees the cards: ids as before, no places
        var owners = MovePermissionEngine.LegalMovesFor(game.Room, -2).Single(m => m.From == 0);
        Assert.Equal(game.Room.Grid[0].Cards.Select(c => c.Id), owners.CardIds);
        Assert.Empty(owners.Positions!);

        // A cell that gives only its top card names neither
        var deck = MovePermissionEngine.LegalMovesFor(game.Room, -1).Single(m => m.From == 2);
        Assert.Null(deck.CardIds);
        Assert.Null(deck.Positions);
    }

    [Fact]
    public void The_card_at_the_place_tapped_is_the_one_taken()
    {
        var game = NewGame();
        var hand = Hand(game);
        var second = game.Room.Grid[0].Cards[1];
        var id = MovePermissionEngine.CardAt(game.Room, 0, 1);
        Assert.Equal(second.Id, id);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 0, 1, 2, id));

        Assert.Null(MovePermissionEngine.CardAt(game.Room, 0, 3));  // no card there
        Assert.Null(MovePermissionEngine.CardAt(game.Room, 0, -1));
        Assert.Null(MovePermissionEngine.CardAt(game.Room, 2, 0));  // only the top card of the deck can be taken
        Assert.Equal(hand, Hand(game));                              // asking moves nothing
    }

    [Fact]
    public void The_places_follow_the_order_the_owner_gave_the_hand()
    {
        var game = NewGame();
        var last = game.Room.Grid[0].Cards[2];
        Assert.False(game.Room.ReorderCard(-1, 0, last.Id, 0)); // only the owner orders the hand
        Assert.True(game.Room.ReorderCard(-2, 0, last.Id, 0));  // the owner puts their last card first
        Assert.Equal(last.Id, MovePermissionEngine.CardAt(game.Room, 0, 0));
        Assert.Equal(new List<int> { 0, 1, 2 }, MovePermissionEngine.LegalMovesFor(game.Room, -1).Single(m => m.From == 0).Positions);
    }
}

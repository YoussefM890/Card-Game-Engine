using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;

namespace Card_Game_Engine.Tests.Expressions;

/// <summary>
/// adds(value, number, cells) (v0.37): can some of the cards at those cells add up to the number? What capture
/// games ask (Chkobba: a 6 takes a 4 and a 2). In a take-from permission it asks about the card being taken.
/// </summary>
public class AddsTests
{
    // Cell 0: the table (any card may be taken); 1: where taken cards go; 2: the deck.
    private static TestGame NewGame(string take = "adds(c => c.Rank, 6, 0)")
    {
        var game = new TestGame($$$"""
            {
              "width": 3, "height": 1, "startingPosition": 2,
              "modules": ["variables", "permissions"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "grid": {"0": {"id": 0, "visibility": 2, "take": "any"}},
              "permissions": {"denyByDefault": true, "entries": [
                {"effect": 0, "playerIds": [-1], "cells": [0], "direction": 0, "when": "{{{take}}}"},
                {"effect": 0, "playerIds": [-1], "cells": [1], "direction": 1, "when": ""}]},
              "startingDeck": [{"value": 4, "suit": 1}, {"value": 2, "suit": 1}, {"value": 1, "suit": 1},
                               {"value": 13, "suit": 4}],
              "rules": []
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("4 of Hearts", 0);
        game.Place("2 of Hearts", 0);
        game.Place("Ace of Hearts", 0);
        return game;
    }

    [Theory]
    [InlineData(6, true)]   // 4 + 2
    [InlineData(7, true)]   // all three
    [InlineData(3, true)]   // 2 + 1
    [InlineData(4, true)]   // one card is a group too
    [InlineData(8, false)]
    [InlineData(0, false)]  // no cards add up to nothing
    public void Some_cards_add_up_to_the_number_or_none_do(int number, bool expected) =>
        Assert.Equal(expected, NewGame().Eval($"adds(c => c.Rank, {number}, 0)").AsBool());

    [Fact]
    public void Several_cells_count_together()
    {
        var game = NewGame();
        game.Place("King of Spades", 1);
        Assert.True(game.Eval("adds(c => c.Rank, 17, 0, 1)").AsBool());
        Assert.False(game.Eval("adds(c => c.Rank, 17, 0)").AsBool());
    }

    [Fact]
    public void The_value_can_be_any_formula_about_a_card()
    {
        // Counting the 4 as 10: 10 + 2 = 12, and nothing makes 6 any more
        var game = NewGame();
        Assert.True(game.Eval("adds(c => c.Rank + 6 * (c.Rank = 4), 12, 0)").AsBool());
        Assert.False(game.Eval("adds(c => c.Rank + 6 * (c.Rank = 4), 6, 0)").AsBool());
    }

    [Fact]
    public void In_a_take_permission_only_cards_of_such_a_group_can_be_taken()
    {
        // 6 is 4 + 2: the Ace is part of no group that makes 6
        var game = NewGame();
        var table = MovePermissionEngine.LegalMoves(game.Room, -1).Single(m => m.From == 0);
        var names = game.Room.Grid[0].Cards.Where(c => table.CardIds!.Contains(c.Id)).Select(c => c.Name).OrderBy(n => n);
        Assert.Equal(new[] { "2 of Hearts", "4 of Hearts" }, names);
    }

    [Fact]
    public void The_card_taken_is_not_used_twice()
    {
        // What is left to reach after taking a card: 5 - 4 = 1 is the Ace, 5 - 2 = 3 is nothing, 5 - 1 = 4 is the 4
        var game = NewGame("adds(c => c.Rank, 5, 0)");
        var table = MovePermissionEngine.LegalMoves(game.Room, -1).Single(m => m.From == 0);
        var names = game.Room.Grid[0].Cards.Where(c => table.CardIds!.Contains(c.Id)).Select(c => c.Name).OrderBy(n => n);
        Assert.Equal(new[] { "4 of Hearts", "Ace of Hearts" }, names);
    }

    [Fact]
    public void Too_few_arguments_explain_themselves() =>
        Assert.Contains("adds(c => ..., number, cell", Assert.Throws<ExpressionException>(
            () => NewGame().Eval("adds(c => c.Rank, 6)")).Message);
}

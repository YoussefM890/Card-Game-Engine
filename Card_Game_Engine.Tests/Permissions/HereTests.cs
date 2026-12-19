using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;

namespace Card_Game_Engine.Tests.Permissions;

/// <summary>
/// "here" in a move permission's condition is the cell being checked, so one entry over a whole hand can judge
/// each card on its own (follow suit), instead of one entry per hand cell.
/// </summary>
public class HereTests
{
    // Cells 0-2: Seat 1's hand; 3: the play slot; 4: the deck. Follow suit: a Hearts lead must be followed.
    private static TestGame NewGame() => new("""
        {
          "width": 5, "height": 1, "startingPosition": 4,
          "modules": ["variables", "permissions"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "Lead_Suit", "type": 2, "scope": 0, "initialValue": "Hearts",
                         "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Hearts"}, {"id": 3, "name": "Spades"}]}],
          "permissions": {"denyByDefault": true, "entries": [
            {"effect": 0, "playerIds": [-1], "cells": [0, 1, 2], "direction": 0,
             "when": "game.Lead_Suit = None or this.Suit = game.Lead_Suit or suit(0, 1, 2, game.Lead_Suit) = 0"},
            {"effect": 0, "playerIds": [-1], "cells": [3], "direction": 1, "when": "cards(here) = 0"}]},
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 4}],
          "rules": []
        }
        """);

    private static List<int> Playable(TestGame game) =>
        MovePermissionEngine.LegalMoves(game.Room, -1).Select(m => m.From).OrderBy(c => c).ToList();

    [Fact]
    public void Only_the_cards_that_follow_suit_can_be_played()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("5 of Hearts", 0);
        game.Place("6 of Spades", 1);
        game.Place("7 of Spades", 2);
        Assert.Equal(new List<int> { 0 }, Playable(game));
    }

    [Fact]
    public void Without_the_lead_suit_every_card_can_be_played()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("6 of Spades", 1);
        game.Place("7 of Spades", 2);
        Assert.Equal(new List<int> { 1, 2 }, Playable(game));
    }

    [Fact]
    public void A_drop_condition_with_here_checks_the_target_cell()
    {
        var game = NewGame();
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("5 of Hearts", 0);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 0, 3, 2));
        game.Place("6 of Spades", 3);
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 0, 3, 2));
    }

    /// <summary>v0.51: on a Dropping onto line "this" is the card already on top of the cell dropped on.</summary>
    [Fact]
    public void A_drop_condition_with_this_reads_the_card_already_there()
    {
        var game = new TestGame("""
            {
              "width": 3, "height": 1, "startingPosition": 2,
              "modules": ["permissions"],
              "players": [{"id": -1, "role": "Seat 1"}],
              "permissions": {"denyByDefault": true, "entries": [
                {"effect": 0, "playerIds": [-1], "cells": [0], "direction": 0},
                {"effect": 0, "playerIds": [-1], "cells": [1], "direction": 1, "when": "this.Suit = Hearts"}]},
              "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}],
              "rules": []
            }
            """);
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Place("7 of Hearts", 0);
        game.Place("6 of Spades", 1);
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 0, 1, 2)); // a Spade lies there
        game.Place("5 of Hearts", 1);
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 0, 1, 2)); // now a Heart does
    }

    [Fact]
    public void Here_outside_a_permission_is_an_error()
    {
        var game = NewGame();
        Assert.Throws<ExpressionException>(() => game.Eval("cards(here)"));
        Assert.Throws<ExpressionException>(() => game.Eval("cell(here).top.Suit = Hearts"));
    }

    [Theory]
    [InlineData("cell(here).top.Suit = Hearts", true)]
    [InlineData("cards(here) = 0", true)]
    [InlineData("game.Phase = \"here we go\"", false)]
    [InlineData("game.Where = 1", false)]
    public void Formulas_that_mention_here_are_recognised(string formula, bool usesHere) =>
        Assert.Equal(usesHere, Expression.UsesHere(formula));
}

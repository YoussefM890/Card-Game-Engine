using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>
/// The three cell settings (v0.35): Area (a merged rectangle is one cell), Layout (looks: how many cards players
/// receive) and Take (top or any card; "here" in a take-from condition is the card taken). Defaults are unchanged.
/// </summary>
public class CellLayoutTests
{
    // A 5x2 board. Cell 0 is Seat 1's hand, merged over 0,1,5,6 (corner 0 to corner 6), fanned, any card may be
    // taken, only Seat 1 sees it. Cell 3: the discard (only a Spade or an empty discard). Cell 4: the deck.
    private const string Game = """
        {
          "width": 5, "height": 2, "startingPosition": 4,
          "modules": ["permissions"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "grid": {
            "0": {"id": 0, "visibility": 4, "visibleTo": [-1], "mergeTo": 6, "layout": "fan", "take": "any", "label": "Hand"},
            "3": {"id": 3, "visibility": 2, "label": "Discard"},
            "4": {"id": 4, "visibility": 3, "label": "Deck"}
          },
          "permissions": {"denyByDefault": true, "entries": [
            {"effect": 0, "playerIds": [-1], "cells": [0], "direction": 0, "when": "[Suit:here] = Spades"},
            {"effect": 0, "playerIds": [-1], "cells": [3], "direction": 1}]},
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}, {"value": 8, "suit": 4}],
          "rules": []
        }
        """;

    private static TestGame Started()
    {
        var game = new TestGame(Game);
        game.Room.Started = true;
        // Hand from the top: 8 of Spades, 7 of Hearts, 6 of Spades, 5 of Hearts
        foreach (var name in new[] { "5 of Hearts", "6 of Spades", "7 of Hearts", "8 of Spades" })
            game.Place(name, 0);
        return game;
    }

    private static int IdOf(TestGame game, string name) =>
        game.Room.Grid.SelectMany(c => c.Cards).First(c => c.Name == name).Id;

    [Fact]
    public void A_cell_that_doesnt_say_who_sees_it_is_seen_by_everyone()
    {
        // A cell with only a label (the builder writes no visibility for a cell that was never painted)
        var game = new TestGame(Game.Replace("\"visibility\": 2, \"label\": \"Discard\"", "\"label\": \"Discard\""));
        game.Room.Started = true;
        game.Place("5 of Hearts", 3);
        var card = game.Room.Grid[3].Cards[0];
        Assert.True(game.Room.CanSee(card, game.Room.Grid[3], -1));
        Assert.True(game.Room.CanSee(card, game.Room.Grid[3], -2));
        Assert.True(game.Room.CanSee(card, game.Room.Grid[3], null)); // a spectator
    }

    [Fact]
    public void A_merged_cell_spans_its_rectangle_and_covers_the_other_squares()
    {
        var game = new TestGame(Game);
        var grid = game.Room.Grid;
        Assert.Equal((2, 2), (grid[0].SpanColumns, grid[0].SpanRows));
        foreach (var square in new[] { 1, 5, 6 })
        {
            Assert.True(grid[square].Unused);
            Assert.Equal(0, grid[square].CoveredBy);
        }

        Assert.False(grid[2].Unused);
        Assert.Equal((1, 1), (grid[3].SpanColumns, grid[3].SpanRows));
    }

    [Fact]
    public void Cells_keep_todays_settings_by_default()
    {
        var game = new TestGame(Game);
        Assert.Equal(CellLayoutEnum.Pile, game.Room.Grid[3].Layout);
        Assert.Equal(CellTakeEnum.Top, game.Room.Grid[3].Take);
        Assert.Null(game.Room.Grid[3].CoveredBy);
    }

    [Fact]
    public void Overlapping_or_backward_areas_are_reported_and_not_built()
    {
        var room = new Room("test");
        var problems = room.LoadGame(new CreateGame
        {
            Width = 5, Height = 2,
            Grid = new()
            {
                [0] = new() { Id = 0, MergeTo = 6 },
                [1] = new() { Id = 1, MergeTo = 2 },
                [9] = new() { Id = 9, MergeTo = 3 },
                [2] = new() { Id = 2, Layout = "spiral" },
            },
        });
        Assert.Contains(problems, p => p.Contains("overlaps merged cell 0"));
        Assert.Contains(problems, p => p.Contains("top-left corner"));
        Assert.Contains(problems, p => p.Contains("\"spiral\" is not a layout"));
        Assert.Equal(1, room.Grid[9].SpanColumns);
    }

    [Fact]
    public void A_covered_square_is_never_a_place_for_a_hand_move()
    {
        var game = Started();
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 0, 6, 1, IdOf(game, "8 of Spades")));
    }

    [Fact]
    public void Here_in_a_take_from_condition_is_the_card_taken()
    {
        var game = Started();
        var move = Assert.Single(MovePermissionEngine.LegalMoves(game.Room, -1));
        Assert.Equal(0, move.From);
        Assert.Equal(new[] { IdOf(game, "8 of Spades"), IdOf(game, "6 of Spades") }.OrderBy(i => i),
            move.CardIds!.OrderBy(i => i));
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 0, 3, 1, IdOf(game, "7 of Hearts")));
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 0, 3, 1, IdOf(game, "6 of Spades")));
    }

    [Fact]
    public void A_hand_move_takes_exactly_the_card_it_names()
    {
        var game = Started();
        var card = IdOf(game, "6 of Spades");
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { BotService.HandMove(0, 3, 1, card) }, null);
        Assert.Equal("6 of Spades", game.Room.Grid[3].Cards[0].Name);
        Assert.Equal(new[] { "8 of Spades", "7 of Hearts", "5 of Hearts" }, game.Room.Grid[0].Cards.Select(c => c.Name));
    }

    [Fact]
    public void A_top_cell_refuses_any_card_but_the_top_one()
    {
        var game = Started();
        game.Place("6 of Spades", 4);
        game.Place("8 of Spades", 4);
        game.Room.Permissions.Entries.Add(new MovePermission
            { Effect = PermissionEffectEnum.Allow, PlayerIds = new() { -1 }, Cells = new() { 4 }, Direction = PermissionDirectionEnum.TakeFrom });
        Assert.NotNull(MovePermissionEngine.CheckMove(game.Room, -1, 4, 3, 1, IdOf(game, "6 of Spades")));
        Assert.Null(MovePermissionEngine.CheckMove(game.Room, -1, 4, 3, 1, IdOf(game, "8 of Spades")));
        Assert.Null(Assert.Single(MovePermissionEngine.LegalMoves(game.Room, -1), m => m.From == 4).CardIds);
    }

    [Fact]
    public void Players_receive_every_card_of_a_fan_but_only_faces_they_may_see()
    {
        var game = Started();
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.Bots.Add(new BotSeat(-2));
        var mine = game.Room.GetTransferGrid(BotSeat.UserIdFor(-1))[0];
        var theirs = game.Room.GetTransferGrid(BotSeat.UserIdFor(-2))[0];
        Assert.Equal(4, mine.Count);
        Assert.Equal("fan", mine.Layout);
        Assert.Equal("any", mine.Take);
        Assert.Equal((2, 2), (mine.SpanColumns, mine.SpanRows));
        Assert.Equal(new[] { "8 of Spades", "7 of Hearts", "6 of Spades", "5 of Hearts" }, mine.Cards!.Select(c => c.Name));
        Assert.Equal(4, theirs.Cards!.Count);
        Assert.All(theirs.Cards, c => Assert.False(c.IsFaceUp));
        Assert.All(theirs.Cards, c => Assert.Equal(0, c.Id));
    }

    [Fact]
    public void Your_own_hand_is_marked_bigger_even_when_the_game_does_not_fill_the_table()
    {
        // v0.41: each player may switch Fill the table on for their own screen, so the mark is always sent
        var game = Started();
        Assert.Null(game.Room.Board);
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.Bots.Add(new BotSeat(-2));
        Assert.True(game.Room.GetTransferGrid(BotSeat.UserIdFor(-1))[0].Mine);
        Assert.False(game.Room.GetTransferGrid(BotSeat.UserIdFor(-2))[0].Mine);
        Assert.False(game.Room.GetTransferGrid("nobody")[0].Mine);
    }

    [Fact]
    public void A_pile_sends_only_its_top_card()
    {
        var game = Started();
        game.Place("8 of Spades", 3);
        game.Place("6 of Spades", 3);
        var discard = game.Room.GetTransferGrid("nobody")[3];
        Assert.Null(discard.Cards);
        Assert.Equal(2, discard.Count);
        Assert.Equal("6 of Spades", discard.TopCard!.Name);
        Assert.Null(discard.Layout);
    }

    [Fact]
    public void A_bot_picks_one_of_the_cards_it_may_take()
    {
        var game = Started();
        game.Room.Bots.Add(new BotSeat(-1));
        var allowed = new[] { IdOf(game, "8 of Spades"), IdOf(game, "6 of Spades") };
        for (var i = 0; i < 20; i++)
        {
            var intention = BotService.Pick(game.Room, -1)!;
            Assert.Contains(intention.CardId!.Value, allowed);
        }

        Assert.Null(BotService.Perform(game.Room, -1, BotService.Pick(game.Room, -1)!));
        Assert.Equal("Spades", ((Card_Game_Engine.Models.Global.Enums.SuitEnum)Assert.Single(game.Room.Grid[3].Cards).Suit).ToString());
    }

    [Fact]
    public void Move_cards_can_leave_the_top_cards_behind()
    {
        var game = Started();
        var move = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.MoveCard };
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.FromPosition, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ToPosition, Value = "4" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Leave, Value = "1" });
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { move }, null);
        Assert.Equal("8 of Spades", Assert.Single(game.Room.Grid[0].Cards).Name);
        Assert.Equal(3, game.Room.Grid[4].Cards.Count);
    }

    [Fact]
    public void Move_cards_can_pick_which_cards_by_a_condition_on_each_card()
    {
        var game = Started();
        var move = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.MoveCard };
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.FromPosition, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ToPosition, Value = "4" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Which, Value = "[Suit:here] = Hearts" });
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { move }, null);
        Assert.All(game.Room.Grid[4].Cards, c => Assert.Equal((int)Card_Game_Engine.Models.Global.Enums.SuitEnum.Hearts, c.Suit));
        Assert.Equal(2, game.Room.Grid[4].Cards.Count);
        Assert.Equal(new[] { "8 of Spades", "6 of Spades" }, game.Room.Grid[0].Cards.Select(c => c.Name));

        // One card: the top one of those the condition picks.
        move.Parameters.RemoveAll(p => p.Id is (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount
            or (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Which);
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Which, Value = "[Rank:here] < 8" });
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { move }, null);
        Assert.Equal("8 of Spades", Assert.Single(game.Room.Grid[0].Cards).Name);
        Assert.Equal("6 of Spades", game.Room.Grid[4].Cards[0].Name);
    }

    [Fact]
    public void Which_cards_can_count_the_cards_around_each_card()
    {
        var game = Started();
        var move = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.MoveCard };
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.FromPosition, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ToPosition, Value = "4" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount, Value = "0" });
        move.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Which, Value = "rank(0, [Rank:here]) = 1 and [Rank:here] > 6" });
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { move }, null);
        Assert.Equal(new[] { "7 of Hearts", "8 of Spades" }, game.Room.Grid[4].Cards.Select(c => c.Name).OrderBy(n => n));
    }

    [Fact]
    public void The_checker_reports_covered_cells_in_use_and_a_hidden_pick()
    {
        var game = new CreateGame
        {
            Width = 5, Height = 2, StartingPosition = 6,
            Grid = new()
            {
                [0] = new() { Id = 0, MergeTo = 6, Take = "any" },
                [9] = new() { Id = 9, Take = "sometimes" },
            },
        };
        var checks = GameChecker.Check(game);
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("merged cell 0 covers"));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("\"sometimes\""));
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Tip && c.Message.Contains("shows only its top card"));
    }

    private static Card_Game_Engine.Models.Global.Classes.Action Sort(string by, string? thenBy = null, bool highToLow = false)
    {
        var sort = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.SortCards };
        sort.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.AtPositions, Value = "0" });
        sort.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.By, Value = by });
        if (thenBy != null)
            sort.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ThenBy, Value = thenBy });
        if (highToLow)
            sort.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.Direction, Value = "1" });
        return sort;
    }

    [Fact]
    public void Sort_cards_orders_a_hand_by_suit_then_rank_with_the_highest_on_top()
    {
        var game = Started();
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { Sort("[Suit:here]", "[Rank:here]") }, null);
        // Low to high reads from the bottom (the left end of a fan): Hearts 5, 7, then Spades 6, 8 on top.
        Assert.Equal(new[] { "8 of Spades", "6 of Spades", "7 of Hearts", "5 of Hearts" }, game.Room.Grid[0].Cards.Select(c => c.Name));
        // Rules that read one card of the cell read the new top card.
        Assert.Equal(8, game.Eval("[Rank:0]").AsNumber());
    }

    [Fact]
    public void Sort_cards_high_to_low_puts_the_lowest_on_top_and_ties_keep_their_order()
    {
        var game = Started();
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { Sort("[Rank:here]", highToLow: true) }, null);
        Assert.Equal(new[] { "5 of Hearts", "6 of Spades", "7 of Hearts", "8 of Spades" }, game.Room.Grid[0].Cards.Select(c => c.Name));

        // By suit only: inside a suit the cards stay as they were (from the bottom: 8, 6 of Spades; 7, 5 of Hearts).
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { Sort("[Suit:here]") }, null);
        Assert.Equal(new[] { "6 of Spades", "8 of Spades", "5 of Hearts", "7 of Hearts" }, game.Room.Grid[0].Cards.Select(c => c.Name));
    }

    [Fact]
    public void A_move_onto_a_spread_out_cell_names_every_card_only_to_those_who_see_it()
    {
        var game = new TestGame(Game);
        game.Room.Started = true;
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.Bots.Add(new BotSeat(-2));
        var deal = new Card_Game_Engine.Models.Global.Classes.Action { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionEnum.MoveCard };
        deal.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.FromPosition, Value = "4" });
        deal.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.ToPosition, Value = "0" });
        deal.Parameters.Add(new Parameter { Id = (int)Card_Game_Engine.Models.Global.Enums.ActionParameterEnum.CardCount, Value = "3" });
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action> { deal }, null);

        var mine = Assert.Single(game.Room.GetTransferMotions(BotSeat.UserIdFor(-1)));
        var theirs = Assert.Single(game.Room.GetTransferMotions(BotSeat.UserIdFor(-2)));
        // In landing order: the last one is the hand's top card.
        Assert.Equal(game.Room.Grid[0].Cards.Select(c => c.Id).Reverse(), mine.Cards!.Select(c => c.Id));
        Assert.Equal(3, theirs.Cards!.Count);
        Assert.All(theirs.Cards, c => Assert.Equal(0, c.Id));

        // Onto a pile only the top card is told, as before.
        game.Room.PendingMotions.Clear();
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { BotService.HandMove(0, 3, 1, game.Room.Grid[0].Cards[1].Id) }, null);
        Assert.Null(Assert.Single(game.Room.GetTransferMotions(BotSeat.UserIdFor(-1))).Cards);
    }

    [Fact]
    public void A_move_tells_every_viewer_the_place_each_card_had_in_the_cell_it_left()
    {
        var game = Started();
        // Hand from the top: 8 of Spades (0), 7 of Hearts (1), 6 of Spades (2), 5 of Hearts (3)
        game.Room.RuleService.ProcessActions(new List<Card_Game_Engine.Models.Global.Classes.Action>
            { BotService.HandMove(0, 3, 1, IdOf(game, "6 of Spades")) }, null);
        foreach (var seat in new[] { -1, -2 })
        {
            var motion = Assert.Single(game.Room.GetTransferMotions(BotSeat.UserIdFor(seat)));
            Assert.Equal(new[] { 2 }, motion.Places);
        }
    }

    [Fact]
    public void A_picked_card_hidden_where_it_was_tells_its_place_also_to_who_sees_it_land()
    {
        // As a pick moves it (by card id): Seat 2 couldn't see the 7 of Hearts in Seat 1's hand, sees it land face
        // up on the discard, and the board still has to fly it from place 1 of the hand, not from the top.
        var game = Started();
        new Card_Game_Engine.Functions.ActionFunctions(game.Room).MoveCards(
            new Card_Game_Engine.Models.Global.Classes.Actions.MoveCardAction(0, null, 3, null, 0,
                Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions.VisibilityOptionEnum.Cell)
            { CardIds = new List<int> { IdOf(game, "7 of Hearts") } });
        var theirs = Assert.Single(game.Room.GetTransferMotions(BotSeat.UserIdFor(-2)));
        Assert.Equal(IdOf(game, "7 of Hearts"), theirs.Card?.Id);
        Assert.Equal(new[] { 1 }, theirs.Places);
    }

    [Fact]
    public void A_scattered_pile_sends_every_card()
    {
        Assert.Equal(CellLayouts.MaxShown, CellLayouts.ShownCount(CellLayoutEnum.Scatter));
        Assert.Equal(1, CellLayouts.ShownCount(CellLayoutEnum.Pile));
    }
}

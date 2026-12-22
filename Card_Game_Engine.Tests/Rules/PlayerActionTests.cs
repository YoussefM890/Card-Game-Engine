using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// Player actions (v0.38): a button that asks for cards (and a cell) before its rules run. Picking is a draft only
/// its player sees; the rules run once, when the action is done, and read each pick by the variable it fills.
/// </summary>
public class PlayerActionTests
{
    private const int Deck = 0, Hand = 1, Table = 2, Won = 3, Spare = 4, Other = 5;
    private const int Me = -1;
    private static readonly string User = BotSeat.UserIdFor(Me);

    // A 5 x 2 board: the deck, Seat 1's fanned hand, a table spread out as a grid, a won pile, a spare cell and
    // Seat 2's hand. Seat 1 is played through a bot seat, so "me" is Seat 1.
    private static TestGame Game(string actions, string rules, string deckVisibility = "3")
    {
        var game = new TestGame("""
            {
              "width": 5, "height": 2, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
              "variables": [{"id": 1, "name": "Taken", "type": 0, "scope": 0, "initialValue": "0"},
                            {"id": 2, "name": "Played", "type": 5, "scope": 0}, {"id": 3, "name": "Took", "type": 5, "scope": 0},
                            {"id": 4, "name": "Spot", "type": 6, "scope": 0}, {"id": 5, "name": "Kept", "type": 5, "scope": 0}],
              "grid": {
                "0": {"id": 0, "visibility": DECKVIS, "label": "Deck"},
                "1": {"id": 1, "visibility": 4, "visibleTo": [-1], "layout": "fan", "take": "any", "label": "Hand"},
                "2": {"id": 2, "visibility": 2, "layout": "grid", "take": "any", "label": "Table"},
                "3": {"id": 3, "visibility": 3, "label": "Won"},
                "4": {"id": 4, "visibility": 2, "label": "Spare"},
                "5": {"id": 5, "visibility": 4, "visibleTo": [-2], "layout": "fan", "take": "any", "label": "Other hand"}
              },
              "startingDeck": [{"value": 7, "suit": 4}, {"value": 4, "suit": 3}, {"value": 10, "suit": 2},
                               {"value": 3, "suit": 3}, {"value": 4, "suit": 4}, {"value": 5, "suit": 2},
                               {"value": 10, "suit": 1}, {"value": 2, "suit": 1}, {"value": 9, "suit": 1}],
              "manualTriggers": [ACTIONS],
              "rules": [RULES]
            }
            """.Replace("ACTIONS", actions).Replace("RULES", rules).Replace("DECKVIS", deckVisibility));
        game.Room.Bots.Add(new BotSeat(Me));
        game.Room.RuleService.FireTriggerIfFound(0);
        foreach (var card in new[] { "7 of Spades", "4 of Clubs", "10 of Diamonds" }) game.Place(card, Hand);
        foreach (var card in new[] { "3 of Clubs", "4 of Spades", "5 of Diamonds", "10 of Hearts" }) game.Place(card, Table);
        game.Place("2 of Hearts", Other);
        return game;
    }

    private const string Capture = """
        {"id": -1, "name": "Capture", "visibleTo": [-1], "startsWith": 1,
         "picks": [{"variable": 2, "from": [1], "prompt": "Pick the card to play"},
                   {"variable": 3, "from": [2], "max": 0, "glow": false,
                    "which": "this.Rank <= game.Played.first.Rank - total(c => c.Rank, game.Took)",
                    "prompt": "Add up to {game.Played.first.Rank}: {total(c => c.Rank, game.Took)} so far"}],
         "readyWhen": "total(c => c.Rank, game.Took) = game.Played.first.Rank"}
        """;

    private const string Throw = """
        {"id": -2, "name": "Throw", "visibleTo": [-1], "startsWith": 2, "picks": [{"variable": 2, "from": [1]}]}
        """;

    private const string CaptureRules = """
        {"description": "Capture", "triggers": [{"id": -1, "parameters": []}], "actions": [
           {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "cards(game.Took)"}]},
           {"id": 2, "parameters": [{"id": 7, "value": "game.Played, game.Took"}, {"id": 2, "value": "3"}]}], "rules": []},
        {"description": "Throw", "triggers": [{"id": -2, "parameters": []}], "actions": [
           {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "2"}]}], "rules": []}
        """;

    private static TestGame CaptureGame() => Game(Capture + "," + Throw, CaptureRules);

    private static int IndexOf(TestGame game, int cell, string card) =>
        game.Room.Grid[cell].Cards.FindIndex(c => c.Name == card);

    /// <summary>A click on a card, as the hub does it: a finished action runs its rules.</summary>
    private static PickResult Click(TestGame game, int cell, string card, bool doubleClick = false)
    {
        var result = PickEngine.Click(game.Room, Me, cell, IndexOf(game, cell, card), null, null, doubleClick);
        if (result.Outcome == PickOutcomeEnum.Done) game.Room.RuleService.FireAction(result.Action!, User, result.Picks!);
        return result;
    }

    private static List<string> Names(TestGame game, int cell) => game.Room.Grid[cell].Cards.Select(c => c.Name).ToList();

    [Fact]
    public void Cards_that_add_up_are_captured_by_themselves_and_the_rules_run_once()
    {
        var game = CaptureGame();
        Assert.Equal(PickOutcomeEnum.Changed, Click(game, Hand, "7 of Spades").Outcome);
        Assert.Equal(PickOutcomeEnum.Changed, Click(game, Table, "3 of Clubs").Outcome);
        // Nothing has happened in the game yet: a draft is only what its player clicked
        Assert.Equal(3, game.Room.Grid[Hand].Cards.Count);
        Assert.Equal(4, game.Room.Grid[Table].Cards.Count);

        Assert.Equal(PickOutcomeEnum.Done, Click(game, Table, "4 of Spades").Outcome);
        Assert.Equal(new[] { "7 of Spades", "3 of Clubs", "4 of Spades" }.OrderBy(n => n), Names(game, Won).OrderBy(n => n));
        Assert.Equal(new[] { "5 of Diamonds", "10 of Hearts" }.OrderBy(n => n), Names(game, Table).OrderBy(n => n));
        Assert.Equal("2", game.Shown("Taken")); // cards(game.Took), read by the rule
        Assert.Empty(game.Room.Drafts);
    }

    [Fact]
    public void A_card_that_does_not_fit_is_refused_and_the_player_can_go_wrong()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "10 of Hearts"); // more than 7
        Assert.Equal(0, game.Room.Drafts[Me].Picks.Groups[1].Count);
        Assert.NotNull(game.Room.Drafts[Me].Hint);

        // 5 fits, and then nothing completes 7 with it (3 and 4 are too many): the game maker allowed the mistake
        Click(game, Table, "5 of Diamonds");
        Click(game, Table, "3 of Clubs");
        Assert.Equal(1, game.Room.Drafts[Me].Picks.Groups[1].Count);
        Assert.Equal(4, game.Room.Grid[Table].Cards.Count);
    }

    [Fact]
    public void Clicking_a_picked_card_again_takes_it_back()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "5 of Diamonds");
        Click(game, Table, "5 of Diamonds");
        Assert.Equal(1, game.Room.Drafts[Me].Picks.Total);

        // Taking back the last card ends the draft
        Click(game, Hand, "7 of Spades");
        Assert.Empty(game.Room.Drafts);
    }

    [Fact]
    public void Another_card_takes_the_place_of_a_pick_of_one_and_later_picks_are_checked_again()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "5 of Diamonds");
        // The 4 of Clubs replaces the 7: the 5 no longer fits and drops out
        Click(game, Hand, "4 of Clubs");
        var picks = game.Room.Drafts[Me].Picks;
        Assert.Equal("4 of Clubs", game.Room.Grid[Hand].Cards.Single(c => c.Id == picks.Groups[0].Cards.Single().CardId).Name);
        Assert.Equal(0, picks.Groups[1].Count);

        // The 10 replaces the 4 and takes the 10 on the table: an equal card captures at once
        Click(game, Hand, "10 of Diamonds");
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Table, "10 of Hearts").Outcome);
        Assert.Equal(2, game.Room.Grid[Won].Cards.Count);
    }

    [Fact]
    public void A_double_click_on_a_card_the_player_cant_see_takes_that_very_card()
    {
        // Seat 2's fanned hand, which Seat 1 can't see: a double click on its second card draws that card
        var game = Game("""
            {"id": -3, "name": "Draw from them", "visibleTo": [-1], "startsWith": 2, "picks": [{"variable": 2, "from": [5]}]}
            """, """
            {"description": "Draw", "triggers": [{"id": -3, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "1"}]}], "rules": []}
            """);
        game.Place("9 of Hearts", Other);
        game.Place("5 of Diamonds", Other);
        var theirs = Names(game, Other);
        Assert.Equal(3, theirs.Count);
        Assert.False(game.Room.CanSee(game.Room.Grid[Other].Cards[1], game.Room.Grid[Other], Me));

        // As the board sends it for a card without an id: the place in the cell, and no card id
        var result = PickEngine.Click(game.Room, Me, Other, 1, 0, null, true);
        Assert.Equal(PickOutcomeEnum.Done, result.Outcome);
        game.Room.RuleService.FireAction(result.Action!, User, result.Picks!);
        Assert.Contains(theirs[1], Names(game, Hand));
        Assert.Equal(new[] { theirs[0], theirs[2] }, Names(game, Other));
    }

    [Fact]
    public void A_double_click_starts_its_own_action()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades"); // the first click of the two picks the card
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "7 of Spades", doubleClick: true).Outcome);
        Assert.Contains("7 of Spades", Names(game, Table));
        Assert.Equal(2, game.Room.Grid[Hand].Cards.Count);
        Assert.Empty(game.Room.Drafts);
    }

    [Fact]
    public void The_board_is_told_what_can_start_what_is_picked_and_what_to_read()
    {
        var game = CaptureGame();
        var idle = PickEngine.View(game.Room, Me)!;
        Assert.Equal(new[] { -1, -2 }, idle.Starts.Select(s => s.ActionId));
        Assert.All(idle.Starts, s => Assert.Equal(3, s.Cards.Count)); // the three hand cards
        Assert.Empty(PickEngine.View(game.Room, -2)!.Starts); // not Seat 2's actions

        Click(game, Hand, "7 of Spades");
        var one = PickEngine.View(game.Room, Me)!;
        Assert.Equal(-1, one.ActionId);
        Assert.Equal("Add up to 7: 0 so far", one.Prompt);
        Assert.Empty(one.CanPick); // this pick doesn't show what can be picked
        Assert.False(one.CanConfirm);
        Assert.Equal("Throw", one.Quick.Single().Name); // the double-click action, as a button

        Click(game, Table, "3 of Clubs");
        var two = PickEngine.View(game.Room, Me)!;
        Assert.Equal(new[] { 1, 2 }, two.Picked.Select(p => p.Order));
        Assert.Equal(new[] { 1, 2 }, two.Picked.Select(p => p.Pick));
        Assert.Equal("Add up to 7: 3 so far", two.Prompt);
        Assert.Empty(two.Quick);
    }

    [Fact]
    public void A_draft_never_names_a_card_that_has_left()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "3 of Clubs");
        game.Place("3 of Clubs", Won); // someone else took it meanwhile
        Assert.Equal(1, PickEngine.Current(game.Room, Me)!.Picks.Total);
        game.Place("7 of Spades", Won);
        Assert.Null(PickEngine.Current(game.Room, Me));
    }

    [Fact]
    public void Formulas_read_picks_where_a_cell_goes()
    {
        var game = CaptureGame();
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "3 of Clubs");
        var context = new ExpressionContext(game.Room, GameSnapshot.LiveOf(game.Room), Me, picks: game.Room.Drafts[Me].Picks);
        string Eval(string formula) => Expression.Evaluate(formula, context).ToString();
        Assert.Equal("2", Eval("cards(game.Played, game.Took)"));
        Assert.Equal("1", Eval("cards(game.Took)"));
        Assert.Equal("7", Eval("game.Played.first.Rank"));
        Assert.Equal("Clubs", Eval("game.Took.first.Suit"));
        Assert.Equal("10", Eval("total(c => c.Rank, game.Played, game.Took)"));
        Assert.Equal("1", Eval("from(game.Played)"));
        Assert.Equal("2", Eval("from(game.Took)"));
        Assert.Equal("1", Eval("suit(game.Played, game.Took, Clubs)"));

        // Outside the action the picks' variables are empty again: nothing was stored in the game
        Assert.Equal("0", game.Eval("cards(game.Played)").ToString());
        Assert.Contains("holds no card", Assert.ThrowsAny<ExpressionException>(() => game.Eval("from(game.Played)")).Message);
    }

    [Fact]
    public void An_action_that_always_asks_waits_for_the_confirm()
    {
        var game = Game("""
            {"id": -1, "name": "Pass 2", "visibleTo": [-1], "startsWith": 1, "alwaysConfirm": true,
             "picks": [{"variable": 2, "from": [1], "min": 2, "max": 2}]}
            """, """
            {"description": "Pass", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "5"}]}], "rules": []}
            """);
        Click(game, Hand, "7 of Spades");
        Assert.False(PickEngine.View(game.Room, Me)!.CanConfirm);
        Assert.Equal(PickOutcomeEnum.Changed, PickEngine.Confirm(game.Room, Me).Outcome); // not ready: nothing happens
        Click(game, Hand, "4 of Clubs");
        Assert.True(PickEngine.View(game.Room, Me)!.CanConfirm);
        Click(game, Hand, "10 of Diamonds"); // a third card: refused, the two stay
        Assert.Equal(2, game.Room.Drafts[Me].Picks.Total);

        var done = PickEngine.Confirm(game.Room, Me);
        Assert.Equal(PickOutcomeEnum.Done, done.Outcome);
        game.Room.RuleService.FireAction(done.Action!, User, done.Picks!);
        Assert.Equal(3, game.Room.Grid[Other].Cards.Count);
        Assert.Equal(new[] { "10 of Diamonds" }, Names(game, Hand));
    }

    [Fact]
    public void Two_cards_swap_with_two_moves_because_a_pick_remembers_its_cell()
    {
        var game = Game("""
            {"id": -1, "name": "Swap", "visibleTo": [-1], "startsWith": 1,
             "picks": [{"variable": 2, "from": [1]}, {"variable": 3, "from": [2]}]}
            """, """
            {"description": "Swap", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "from(game.Took)"}]},
               {"id": 2, "parameters": [{"id": 1, "value": "game.Took"}, {"id": 2, "value": "from(game.Played)"}]}], "rules": []}
            """);
        Click(game, Hand, "7 of Spades");
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Table, "5 of Diamonds").Outcome);
        Assert.Contains("7 of Spades", Names(game, Table));
        Assert.Contains("5 of Diamonds", Names(game, Hand));
        Assert.Equal(3, game.Room.Grid[Hand].Cards.Count);
        Assert.Equal(4, game.Room.Grid[Table].Cards.Count);
    }

    [Fact]
    public void In_a_cell_picks_condition_this_is_the_card_on_top_there()
    {
        // (v0.54: it said that there is no card, so a "pick one of your face-down places" could never be picked)
        var game = Game("""
            {"id": -1, "name": "Point", "visibleTo": [-1], "picks": [{"variable": 4, "from": [2, 3, 4, 5], "which": "this.Rank = 2"}]}
            """, """
            {"description": "Point", "triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": []}
            """);
        Assert.True(PickEngine.StartByButton(game.Room, Me, game.Room.ManualTriggers[0]));
        Assert.Equal(new[] { Other }, PickEngine.View(game.Room, Me)!.CanPickCells); // the 2 of Hearts; empty cells have none
        Assert.True(game.Room.PendingProblems.Count == 0, string.Join("; ", game.Room.PendingProblems));
    }

    [Fact]
    public void A_cell_can_be_picked_and_is_simply_that_cell_in_the_rules()
    {
        var game = Game("""
            {"id": -1, "name": "Lay down", "visibleTo": [-1], "startsWith": 1,
             "picks": [{"variable": 2, "from": [1], "min": 2, "max": 0}, {"variable": 4, "from": [3, 4], "which": "cards(here) = 0"}]}
            """, """
            {"description": "Lay down", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "game.Spot"}]}], "rules": []}
            """);
        Click(game, Hand, "7 of Spades");
        // One card is not enough yet: the cell can't be picked before the first pick has its minimum
        PickEngine.Click(game.Room, Me, Spare, null, null, null, false);
        Assert.Null(game.Room.Drafts[Me].Picks.Groups[1].Cell);
        Click(game, Hand, "4 of Clubs");
        var view = PickEngine.View(game.Room, Me)!;
        Assert.Equal(new[] { Won, Spare }, view.CanPickCells); // both empty

        var done = PickEngine.Click(game.Room, Me, Spare, null, null, null, false);
        Assert.Equal(PickOutcomeEnum.Done, done.Outcome);
        game.Room.RuleService.FireAction(done.Action!, User, done.Picks!);
        Assert.Equal(new[] { "4 of Clubs", "7 of Spades" }, Names(game, Spare).OrderBy(n => n));
    }

    [Fact]
    public void A_button_that_asks_for_cards_starts_the_picking()
    {
        var game = Game("""
            {"id": -1, "name": "Discard", "visibleTo": [-1], "picks": [{"variable": 2, "from": [1]}]}
            """, """
            {"description": "Discard", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "3"}]}], "rules": []}
            """);
        // Without the button, a click on the card is not this action's
        Assert.Equal(PickOutcomeEnum.NotMine, Click(game, Hand, "7 of Spades").Outcome);
        Assert.True(PickEngine.StartByButton(game.Room, Me, game.Room.ManualTriggers[0]));
        Assert.Equal(3, PickEngine.View(game.Room, Me)!.CanPick.Count);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "7 of Spades").Outcome);
        Assert.Equal(new[] { "7 of Spades" }, Names(game, Won));
    }

    [Fact]
    public void Inner_rules_and_chained_rules_read_the_picks_while_the_event_runs()
    {
        var game = Game(Capture, """
            {"description": "Capture", "triggers": [{"id": -1, "parameters": []}], "actions": [], "rules": [
               {"description": "Two cards taken", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards(game.Took) = 2"}]}],
                "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "5"}]}], "rules": []}]},
            {"description": "Then the cards go", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Taken = 5"}]}],
             "actions": [{"id": 2, "parameters": [{"id": 7, "value": "game.Played, game.Took"}, {"id": 2, "value": "3"}]}], "rules": []}
            """);
        Click(game, Hand, "7 of Spades");
        Click(game, Table, "3 of Clubs");
        Click(game, Table, "4 of Spades");
        Assert.Equal("5", game.Shown("Taken"));
        Assert.Equal(3, game.Room.Grid[Won].Cards.Count);
        Assert.Null(game.Room.RuleService.Current); // the event is over, and its picks with it
    }

    [Fact]
    public void Bots_make_a_whole_selection_and_do_it_like_a_person()
    {
        for (var i = 0; i < 30; i++)
        {
            var game = Game(Capture, CaptureRules);
            // The seat may also move a hand card: ask until it chooses the action
            BotIntention intention;
            do intention = BotService.Pick(game.Room, Me)!;
            while (intention.ButtonId != -1);
            Assert.NotNull(intention.Picks);
            Assert.True(PickEngine.Valid(game.Room, Me, game.Room.ManualTriggers[0], intention.Picks!));
            Assert.Null(BotService.Perform(game.Room, Me, intention));
            // A capture always takes the hand card and table cards worth the same
            var won = game.Room.Grid[Won].Cards;
            Assert.True(won.Count >= 2);
            Assert.Equal(2 * won.Max(c => c.FaceValue), won.Sum(c => c.FaceValue));
        }
    }

    [Fact]
    public void Turn_cards_changes_who_sees_a_card_where_it_lies_and_tells_only_those_it_changes_for()
    {
        var game = Game("""
            {"id": -1, "name": "Peek", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 2, "from": [5]}]}
            """, """
            {"description": "Peek", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 14, "parameters": [{"id": 5, "value": "game.Played"}, {"id": 4, "value": "4"}]}], "rules": []}
            """);
        var card = game.Room.Grid[Other].Cards.Single();
        Assert.False(game.Room.CanSee(card, game.Room.Grid[Other], Me));
        game.Room.PendingMotions.Clear();

        // A face-down card is picked by its place: the picker never learns its id
        var done = PickEngine.Click(game.Room, Me, Other, 0, null, null, false);
        Assert.Equal(PickOutcomeEnum.Done, done.Outcome);
        game.Room.RuleService.FireAction(done.Action!, User, done.Picks!);

        Assert.True(game.Room.CanSee(card, game.Room.Grid[Other], Me));
        Assert.False(game.Room.CanSee(card, game.Room.Grid[Other], -2)); // only the mover now
        Assert.Single(game.Room.Grid[Other].Cards); // it didn't move
        var flip = Assert.Single(game.Room.PendingMotions);
        Assert.Equal(CardMotionKindEnum.Flip, flip.Kind);
        Assert.Contains(Me, flip.SeenBy);
        Assert.Contains(-2, flip.SeenBefore);
    }

    [Fact]
    public void A_rule_keeps_cards_and_a_cell_for_later_in_variables_of_its_own()
    {
        // Throw notes the card it played (Kept) and the cell it came from (Spot); a later button reads both
        var game = Game(Throw + """
            , {"id": -3, "name": "Back", "visibleTo": [-1]}
            """, """
            {"description": "Throw", "triggers": [{"id": -2, "parameters": []}], "actions": [
               {"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "game.Played"}]},
               {"id": 6, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "from(game.Played)"}]},
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "2"}]}], "rules": []},
            {"description": "Back", "triggers": [{"id": -3, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Kept"}, {"id": 2, "value": "game.Spot"}]},
               {"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": ""}]}], "rules": []}
            """);
        var done = Click(game, Hand, "7 of Spades", doubleClick: true);
        Assert.Equal(PickOutcomeEnum.Done, done.Outcome);
        Assert.Contains("7 of Spades", Names(game, Table));
        // The pick is gone with its action; the rule's own variable still names the card, wherever it lies
        Assert.Equal("0", game.Eval("cards(game.Played)").ToString());
        Assert.Equal("1", game.Eval("cards(game.Kept)").ToString());
        Assert.Equal("7", game.Eval("game.Kept.first.Rank").ToString());
        Assert.Equal("1", game.Eval("game.Spot").ToString());
        Assert.Equal("1 card", game.Shown("Kept")); // players read how many, never which

        game.Room.RuleService.FireTriggerIfFound(-3, User);
        Assert.Contains("7 of Spades", Names(game, Hand));
        Assert.Equal("0", game.Eval("cards(game.Kept)").ToString());
    }

    [Fact]
    public void A_cards_variable_can_be_filled_from_cells()
    {
        var game = Game("""
            {"id": -1, "name": "Note", "visibleTo": [-1]}
            """, """
            {"description": "Note", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "2"}]}], "rules": []}
            """);
        game.Room.RuleService.FireTriggerIfFound(-1, User);
        Assert.Equal(game.Room.Grid[Table].Cards.Count.ToString(), game.Eval("cards(game.Kept)").ToString());
        Assert.Equal("2", game.Eval("from(game.Kept)").ToString());
    }

    [Fact]
    public void Without_ready_when_an_action_with_an_open_last_pick_waits_for_confirm()
    {
        var game = Game("""
            {"id": -1, "name": "Gather", "visibleTo": [-1], "startsWith": 1,
             "picks": [{"variable": 2, "from": [1], "max": 0}]}
            """, """
            {"description": "Gather", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 2, "parameters": [{"id": 1, "value": "game.Played"}, {"id": 2, "value": "3"}]}], "rules": []}
            """);
        // No Ready when and no limit: it never ends by itself, not even when nothing more can be picked
        foreach (var card in Names(game, Hand))
            Assert.Equal(PickOutcomeEnum.Changed, Click(game, Hand, card).Outcome);
        Assert.True(PickEngine.View(game.Room, Me)!.CanConfirm);
        Assert.Equal(PickOutcomeEnum.Done, PickEngine.Confirm(game.Room, Me).Outcome);
    }

    [Fact]
    public void Turn_cards_takes_cells_too()
    {
        var game = Game("""
            {"id": -1, "name": "Show", "visibleTo": [-1]}
            """, """
            {"description": "Show", "triggers": [{"id": -1, "parameters": []}], "actions": [
               {"id": 14, "parameters": [{"id": 5, "value": "0"}, {"id": 23, "value": "this.Rank = 9"}]}], "rules": []}
            """);
        game.Room.RuleService.FireTriggerIfFound(-1, User);
        var deck = game.Room.Grid[Deck];
        Assert.All(deck.Cards, c => Assert.Equal(c.FaceValue == 9, game.Room.CanSee(c, deck, -2)));
    }
}

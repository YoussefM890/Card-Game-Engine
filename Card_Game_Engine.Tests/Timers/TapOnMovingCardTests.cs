using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>
/// v0.61: a tap still counts for a card that a timer moved on while the tap was on its way, and for no other card and in no
/// other game: a card that was played or taken starts nothing where it lies now.
/// </summary>
public class TapOnMovingCardTests
{
    private const int Deck = 0, A = 1, B = 2, C = 3, Hand = 4, Pile = 5, Covered = 6, Row = 7;
    private const int Ann = -1, Ben = -2;

    // Every step of the timer moves the top card of game.From to game.To. Which click actions there are: game.Mode.
    // 0 Hit (a card on the squares or in the row) and Beside (a square itself); 1 Pair (two of those cards); 2 Any (a card
    // anywhere); 3 Catch (it goes to the pile); 4 One action for the hand and the pile; 5 Play from the hand, Take from the pile.
    private const string Game = """
        {
          "width": 4, "height": 2, "startingPosition": 0, "modules": ["variables"], "allowUndo": true,
          "players": [{"id": -1, "role": "Ann"}, {"id": -2, "role": "Ben"}],
          "variables": [{"id": 1, "name": "Mode", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 2, "name": "Picked", "type": 5, "scope": 0}, {"id": 3, "name": "Spot", "type": 6, "scope": 0},
                        {"id": 4, "name": "From", "type": 6, "scope": 0}, {"id": 5, "name": "To", "type": 6, "scope": 0}],
          "timers": [{"id": 1, "name": "Step", "time": 0.3, "place": "hidden"}],
          "grid": {
            "0": {"id": 0, "visibility": 3, "label": "Deck"}, "1": {"id": 1, "visibility": 2, "label": "A"},
            "2": {"id": 2, "visibility": 2, "label": "B"}, "3": {"id": 3, "visibility": 2, "label": "C"},
            "4": {"id": 4, "visibility": 4, "visibleTo": [-1], "layout": "fan", "label": "Hand"},
            "5": {"id": 5, "visibility": 2, "label": "Pile"}, "6": {"id": 6, "visibility": 3, "label": "Covered"},
            "7": {"id": 7, "visibility": 2, "layout": "row", "label": "Row"}
          },
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}],
          "manualTriggers": [
            {"id": -1, "name": "Hit", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 0", "picks": [{"variable": 2, "from": [1, 2, 3, 7]}]},
            {"id": -2, "name": "Beside", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 0", "picks": [{"variable": 3, "from": [1, 2, 3]}]},
            {"id": -3, "name": "Pair", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 1", "picks": [{"variable": 2, "from": [1, 2, 3, 7], "min": 2, "max": 2}]},
            {"id": -4, "name": "Any", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 2", "picks": [{"variable": 2}]},
            {"id": -5, "name": "Catch", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 3", "picks": [{"variable": 2, "from": [1, 2, 3]}]},
            {"id": -6, "name": "Hand or pile", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 4", "picks": [{"variable": 2, "from": [4, 5]}]},
            {"id": -7, "name": "Play", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 5", "picks": [{"variable": 2, "from": [4]}]},
            {"id": -8, "name": "Take", "visibleTo": [-1, -2], "startsWith": 1, "availableWhen": "game.Mode = 5", "picks": [{"variable": 2, "from": [5]}]}
          ],
          "rules": [
            {"description": "Start", "triggers": [{"id": 0, "parameters": []}], "rules": [], "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}]}]},
            {"description": "Step", "triggers": [{"id": 12, "parameters": [{"id": 70, "value": "1"}]}], "rules": [],
             "actions": [{"id": 30, "parameters": [{"id": 70, "value": "1"}]}, {"id": 2, "parameters": [{"id": 1, "value": "game.From"}, {"id": 2, "value": "game.To"}]}]},
            {"description": "To the pile", "triggers": [{"id": -5, "parameters": []}, {"id": -7, "parameters": []}], "rules": [],
             "actions": [{"id": 2, "parameters": [{"id": 7, "value": "game.Picked"}, {"id": 2, "value": "5"}]}]}
          ]
        }
        """;

    private readonly TimerTests.Wall _wall = new();
    private readonly TestGame _game;

    public TapOnMovingCardTests()
    {
        _game = new TestGame(Game, () => _wall.Now);
        foreach (var player in new[] { Ann, Ben }) _game.Room.Bots.Add(new BotSeat(player));
        _game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
    }

    private int IdOf(int cell, int place = 0) => _game.Room.Grid[cell].Cards[place].Id;

    private int Put(int cell)
    {
        _game.Place(_game.Room.Grid[Deck].Cards[0].Name, cell);
        return IdOf(cell);
    }

    /// <summary>The timer comes again, and moves a card.</summary>
    private void Step(int from, int to)
    {
        var values = _game.Room.VariableValues;
        values.Set(4, 0, from.ToString());
        values.Set(5, 0, to.ToString());
        Assert.True(_game.Room.RuleService.EndNextTimer());
    }

    /// <summary>A tap as the page sends it: the cell, the place and the card the player saw there. A finished action runs its rules.</summary>
    private string? Tap(int cell, int card, int player = Ann, int place = 0, int? action = null)
    {
        var result = PickEngine.Click(_game.Room, player, cell, place, card, action, false);
        if (result.Outcome != PickOutcomeEnum.Done) return null;
        var picked = result.Picks!.Groups[0].Cards.Select(c => c.CardId).ToList();
        _game.Room.RuleService.FireAction(result.Action!, BotSeat.UserIdFor(player), result.Picks!);
        return $"{result.Action!.Name} {string.Join(" ", picked)}";
    }

    [Fact]
    public void It_counts_for_the_card_however_many_steps_it_went_on()
    {
        var card = Put(A);
        Step(A, B);
        Assert.Equal($"Hit {card}", Tap(A, card));
        Step(B, C);
        Assert.Equal($"Hit {card}", Tap(A, card));
        Assert.Equal($"Hit {card}", Tap(B, card));
        Step(C, A);
        Step(A, B);
        Assert.Equal($"Hit {card}", Tap(A, card)); // (round and round: it was there twice)
    }

    [Fact]
    public void Not_for_the_next_one_that_lies_there_now()
    {
        var first = Put(B);
        var next = Put(A);
        Step(B, C);
        Step(A, B);
        Assert.Equal($"Hit {first}", Tap(B, first));
        Assert.Equal($"Hit {next}", Tap(B, next));
    }

    /// <summary>The cards of a row move up when one leaves or comes: whoever moved them, a card is known by what it is.</summary>
    [Fact]
    public void It_counts_when_the_card_only_has_another_place_in_its_cell()
    {
        var card = Put(Row);
        Put(Row);
        Put(Row);
        Assert.Equal(2, _game.Room.Grid[Row].Cards.FindIndex(c => c.Id == card));
        Assert.Equal($"Hit {card}", Tap(Row, card, place: 0));
    }

    [Fact]
    public void The_first_of_two_players_gets_it_and_the_second_tap_does_nothing()
    {
        _game.Set("Mode", "3");
        var card = Put(A);
        Step(A, B);
        Assert.Equal($"Catch {card}", Tap(A, card, Ben));
        Assert.Null(Tap(A, card, Ann));
        Assert.Null(Tap(B, card, Ann));
        _game.Set("Mode", "0");
        Assert.Null(Tap(A, card, Ann, action: -1)); // (nor is it a click beside)
        Assert.Null(Tap(A, card, Ann));
    }

    /// <summary>The second tap of a double tap: the card I have just played lies on the pile, and the tap must not take it back.</summary>
    [Fact]
    public void A_card_that_was_played_starts_nothing_where_it_lies_now()
    {
        _game.Set("Mode", "5");
        var card = Put(Hand);
        Assert.Equal($"Play {card}", Tap(Hand, card));
        Assert.Equal(card, IdOf(Pile));
        Assert.Null(Tap(Hand, card));
        foreach (var mode in new[] { "2", "4" }) // (nor where one action takes cards from both)
        {
            _game.Set("Mode", mode);
            Assert.Null(Tap(Hand, card));
        }
    }

    /// <summary>The time was up and the timer played my card while I tapped on it.</summary>
    [Fact]
    public void Nor_does_one_that_a_timer_took_out_of_my_hand()
    {
        var card = Put(Hand);
        Step(Hand, Pile);
        foreach (var mode in new[] { "2", "4", "5" })
        {
            _game.Set("Mode", mode);
            Assert.Null(Tap(Hand, card));
        }

        Assert.Equal(card, IdOf(Pile));
    }

    [Fact]
    public void Nor_one_that_went_where_the_action_takes_no_cards()
    {
        var card = Put(A);
        Step(A, Pile);
        Assert.Null(Tap(A, card));
        _game.Set("Mode", "5"); // (Take would take it from the pile, but not from A)
        Assert.Null(Tap(A, card));
    }

    [Fact]
    public void Nor_one_that_a_play_moved_after_the_timer()
    {
        _game.Set("Mode", "2");
        var card = Put(A);
        Step(A, B);
        _game.Place(_game.Room.Grid[B].Cards[0].Name, C);
        Assert.Null(Tap(A, card));
    }

    /// <summary>A tap would tell where a card lies that was turned over; and of a face-down one nobody knows which card was meant.</summary>
    [Fact]
    public void A_card_the_player_does_not_see_is_not_followed()
    {
        _game.Set("Mode", "2");
        var card = Put(A);
        Step(A, Covered);
        Assert.Null(Tap(A, card));
        Step(Covered, B);
        Assert.Equal($"Any {card}", Tap(A, card));
        _game.Room.Grid[B].Cards[0].Visibility = CardVisibilityEnum.Hidden; // (turned over by itself, on an open square)
        Assert.Null(Tap(A, card));
    }

    [Fact]
    public void Only_for_a_moment()
    {
        var card = Put(A);
        Step(A, B);
        _wall.Pass(TimerMoves.KeptMs / 1000.0);
        Assert.Equal($"Hit {card}", Tap(A, card));
        _wall.Pass(0.1);
        Assert.Null(Tap(A, card));
        Assert.Equal($"Hit {card}", Tap(B, card));
    }

    [Fact]
    public void A_picked_card_stays_picked_when_a_timer_moves_it_on()
    {
        _game.Set("Mode", "1");
        var (one, two) = (Put(A), Put(C));
        Assert.Null(Tap(A, one));
        Step(A, B);
        Assert.Equal((B, 0), PickEngine.View(_game.Room, Ann)!.Picked.Select(p => (p.Cell, p.Index)).Single());
        Step(C, A);
        Assert.Equal($"Pair {one} {two}", Tap(C, two)); // (the second one had gone on too)
    }

    [Fact]
    public void A_tap_on_a_picked_card_that_went_on_puts_it_down()
    {
        _game.Set("Mode", "1");
        var card = Put(A);
        Tap(A, card);
        Step(A, B);
        Tap(A, card);
        Assert.Null(PickEngine.View(_game.Room, Ann)!.ActionId);
    }

    /// <summary>What was undone is no way a card went: it counts where it lies again, and no more where it was for a moment.</summary>
    [Fact]
    public void After_an_undo_it_counts_where_it_lies()
    {
        _game.Room.Started = true;
        var card = Put(A);
        Assert.Equal($"Hit {card}", Tap(A, card));
        Step(A, B);
        Assert.Null(_game.Room.Undo(BotSeat.UserIdFor(Ann)));
        Assert.Equal(card, IdOf(A));
        Assert.Null(Tap(B, card));
        Assert.Equal($"Hit {card}", Tap(A, card));
    }
}

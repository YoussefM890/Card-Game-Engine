using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// Rummy 51 (Library) checks its melds with today's formulas only: laying down card by card in order, adding to a
/// meld and taking a joker back in any order. These guard those formulas against engine changes.
/// </summary>
public class Rummy51Tests
{
    private const int South = -1, Hand = 57, Stock = 27, Discard = 28, Spot = 49, Spot2 = 51, NorthSpot = 9;
    private static readonly string User = BotSeat.UserIdFor(South);
    private readonly ITestOutputHelper _output;

    public Rummy51Tests(ITestOutputHelper output) => _output = output;

    private static string Json([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets", "library",
            "rummy-51.json"));
    }

    /// <summary>South to play, cards still in the stock unless placed.</summary>
    private static TestGame Game(bool opened = false)
    {
        var game = new TestGame(Json());
        game.Room.Bots.Add(new BotSeat(South));
        game.Room.RuleService.FireTriggerIfFound(0);
        // Every card back in the stock: each test lays out its own
        foreach (var cell in game.Room.Grid.Where(c => c.Id != Stock))
        {
            game.Room.Grid[Stock].Cards.AddRange(cell.Cards);
            cell.Cards.Clear();
        }

        game.Set("Phase", "Play");
        game.Set("Turn", "South");
        game.Set("Turns", "4"); // the first lap is over
        SetFor(game, "Opened", South, opened ? "Yes" : "No");
        return game;
    }

    private static void SetFor(TestGame game, string variable, int player, string value)
    {
        var def = game.Var(variable);
        var context = new ExpressionContext(game.Room, GameSnapshot.LiveOf(game.Room));
        game.Room.VariableValues.Set(def.Id, player, Expression.ValueFor(def, value, context));
    }

    /// <summary>Puts a card from the stock on a cell (on top). A second copy is taken from the stock, not a hand.</summary>
    private static void Put(TestGame game, string card, int cell)
    {
        var stock = game.Room.Grid[Stock].Cards;
        var found = stock.First(c => c.Name == card);
        stock.Remove(found);
        game.Room.Grid[cell].Cards.Insert(0, found);
    }

    private static PickResult Click(TestGame game, int cell, string card, bool doubleClick = false)
    {
        var index = game.Room.Grid[cell].Cards.FindIndex(c => c.Name == card);
        Assert.True(index >= 0, $"{card} is not at {cell}");
        var result = PickEngine.Click(game.Room, South, cell, index, null, null, doubleClick);
        if (result.Outcome == PickOutcomeEnum.Done) game.Room.RuleService.FireAction(result.Action!, User, result.Picks!);
        return result;
    }

    private static PickResult ClickCell(TestGame game, int cell)
    {
        var result = PickEngine.Click(game.Room, South, cell, null, null, null, false);
        if (result.Outcome == PickOutcomeEnum.Done) game.Room.RuleService.FireAction(result.Action!, User, result.Picks!);
        return result;
    }

    /// <summary>South clicks the stock's top card (it is face down: by its place).</summary>
    private static PickResult DrawTop(TestGame game)
    {
        var result = PickEngine.Click(game.Room, South, Stock, 0, null, null, false);
        if (result.Outcome == PickOutcomeEnum.Done) game.Room.RuleService.FireAction(result.Action!, User, result.Picks!);
        return result;
    }

    private static void Press(TestGame game, string action) =>
        Assert.True(PickEngine.StartByButton(game.Room, South,
            game.Room.ManualTriggers.First(t => t.Name == action && t.VisibleTo.Contains(South))));

    private static List<string> Names(TestGame game, int cell) =>
        game.Room.Grid[cell].Cards.AsEnumerable().Reverse().Select(c => c.Name).ToList(); // left to right

    private static List<string> Picked(TestGame game) =>
        PickEngine.Current(game.Room, South)?.Picks.Groups.SelectMany(g => g.Cards)
            .Select(p => game.Room.Grid.SelectMany(c => c.Cards).First(c => c.Id == p.CardId).Name).ToList() ?? new();

    private static double Number(TestGame game, string formula) => game.Eval(formula).AsNumber();

    private void NoProblems(TestGame game)
    {
        foreach (var problem in game.Room.PendingProblems) _output.WriteLine(problem);
        Assert.Empty(game.Room.PendingProblems);
    }

    private static TestGame WithHand(bool opened, params string[] cards)
    {
        var game = Game(opened);
        foreach (var card in cards) Put(game, card, Hand);
        return game;
    }

    [Fact]
    public void A_run_is_laid_down_in_order_and_counts_its_points()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "9 of Hearts", "2 of Clubs");
        Click(game, Hand, "5 of Hearts");
        Click(game, Hand, "7 of Hearts"); // not next: refused
        Click(game, Hand, "6 of Hearts");
        Click(game, Hand, "7 of Hearts");
        Assert.Equal(new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }, Picked(game));
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }, Names(game, Spot));
        Assert.Equal(18, Number(game, "game.Turn_Points"));
        NoProblems(game);
    }

    [Fact]
    public void A_joker_stands_in_its_place_and_counts_as_that_card()
    {
        var game = WithHand(false, "5 of Hearts", "Joker", "7 of Hearts", "2 of Clubs");
        Click(game, Hand, "Joker"); // a meld starts with a real card
        Assert.Empty(Picked(game));
        Click(game, Hand, "5 of Hearts");
        Click(game, Hand, "Joker");
        Click(game, Hand, "7 of Hearts");
        ClickCell(game, Spot);
        Assert.Equal(new[] { "5 of Hearts", "Joker", "7 of Hearts" }, Names(game, Spot));
        Assert.Equal(18, Number(game, "game.Turn_Points"));
        NoProblems(game);
    }

    [Theory]
    [InlineData("Queen of Spades,King of Spades,Ace of Spades", 30)]
    [InlineData("Ace of Spades,2 of Spades,3 of Spades", 6)]
    [InlineData("9 of Clubs,10 of Clubs,Jack of Clubs,Queen of Clubs", 39)]
    [InlineData("7 of Spades,7 of Hearts,7 of Diamonds", 21)]
    [InlineData("Ace of Spades,Ace of Hearts,Ace of Diamonds,Ace of Clubs", 40)]
    public void Melds_count_what_the_rules_say(string cards, int points)
    {
        var list = cards.Split(',');
        var game = WithHand(false, list.Append("2 of Clubs").ToArray());
        foreach (var card in list) Click(game, Hand, card);
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(points, Number(game, "game.Turn_Points"));
        NoProblems(game);
    }

    [Fact]
    public void A_set_takes_each_suit_once_and_no_king_ace_two()
    {
        var game = WithHand(false, "7 of Spades", "7 of Hearts", "King of Spades", "Ace of Spades", "2 of Spades",
            "8 of Spades");
        Put(game, "7 of Spades", Hand); // the second deck's
        Click(game, Hand, "7 of Spades");
        var twin = game.Room.Grid[Hand].Cards.FindLastIndex(c => c.Name == "7 of Spades");
        PickEngine.Click(game.Room, South, Hand, twin, null, null, false); // the other deck's 7 of Spades: refused
        Click(game, Hand, "8 of Spades");
        Click(game, Hand, "7 of Hearts");
        Assert.Equal(new[] { "7 of Spades", "8 of Spades" }, Picked(game));
        PickEngine.Cancel(game.Room, South);
        Click(game, Hand, "King of Spades");
        Click(game, Hand, "Ace of Spades");
        Click(game, Hand, "2 of Spades");
        Assert.Equal(new[] { "King of Spades", "Ace of Spades" }, Picked(game));
    }

    [Fact]
    public void Reaching_51_opens()
    {
        var game = WithHand(false, "King of Spades", "King of Hearts", "King of Diamonds", "9 of Clubs", "10 of Clubs",
            "Jack of Clubs", "2 of Hearts");
        foreach (var card in new[] { "King of Spades", "King of Hearts", "King of Diamonds" }) Click(game, Hand, card);
        ClickCell(game, Spot);
        Assert.False(game.Eval("South.Opened").AsBool());
        foreach (var card in new[] { "9 of Clubs", "10 of Clubs", "Jack of Clubs" }) Click(game, Hand, card);
        ClickCell(game, Spot2);
        Assert.True(game.Eval("South.Opened").AsBool());
        NoProblems(game);
    }

    [Fact]
    public void Under_51_the_turn_cant_end_until_it_is_given_back()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "2 of Clubs", "9 of Spades");
        foreach (var card in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Click(game, Hand, card);
        ClickCell(game, Spot);
        var discard = game.Room.ManualTriggers.First(t => t.Name == "Discard" && t.VisibleTo.Contains(South));
        Assert.False(PickEngine.Usable(game.Room, discard, South));
        var back = game.Room.ManualTriggers.First(t => t.Name == "Give back" && t.VisibleTo.Contains(South));
        game.Room.RuleService.FireTriggerIfFound(back.Id, User);
        Assert.Equal(5, game.Room.Grid[Hand].Cards.Count);
        Assert.Empty(game.Room.Grid[Spot].Cards);
        Assert.True(PickEngine.Usable(game.Room, discard, South));
        NoProblems(game);
    }

    [Theory]
    [InlineData("8 of Hearts", true)]
    [InlineData("4 of Hearts", true)]
    [InlineData("9 of Hearts", false)]
    [InlineData("8 of Spades", false)]
    [InlineData("6 of Hearts", false)]
    [InlineData("Joker", true)]
    public void A_card_is_added_where_it_fits(string card, bool fits)
    {
        var game = WithHand(true, card, "2 of Clubs");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, Spot);
        Press(game, "Add to a meld");
        Click(game, Hand, card);
        var result = ClickCell(game, Spot);
        Assert.Equal(fits, result.Outcome == PickOutcomeEnum.Done);
        if (fits && card == "4 of Hearts")
            Assert.Equal(new[] { "4 of Hearts", "5 of Hearts", "6 of Hearts", "7 of Hearts" }, Names(game, Spot));
        NoProblems(game);
    }

    [Fact]
    public void A_card_added_to_a_run_with_a_joker_keeps_the_joker_in_its_gap()
    {
        var game = WithHand(true, "4 of Hearts", "2 of Clubs");
        foreach (var c in new[] { "5 of Hearts", "Joker", "7 of Hearts" }) Put(game, c, Spot);
        Press(game, "Add to a meld");
        Click(game, Hand, "4 of Hearts");
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(new[] { "4 of Hearts", "5 of Hearts", "Joker", "7 of Hearts" }, Names(game, Spot));
        NoProblems(game);
    }

    [Fact]
    public void An_ace_goes_on_top_of_a_king()
    {
        var game = WithHand(true, "Ace of Clubs", "2 of Hearts");
        foreach (var c in new[] { "Jack of Clubs", "Queen of Clubs", "King of Clubs" }) Put(game, c, Spot);
        Press(game, "Add to a meld");
        Click(game, Hand, "Ace of Clubs");
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(new[] { "Jack of Clubs", "Queen of Clubs", "King of Clubs", "Ace of Clubs" }, Names(game, Spot));
        NoProblems(game);
    }

    [Theory]
    [InlineData("6 of Hearts", true)]
    [InlineData("6 of Spades", false)]
    [InlineData("8 of Hearts", false)]
    public void A_joker_is_taken_back_for_the_card_it_stands_for(string card, bool fits)
    {
        var game = WithHand(true, card, "2 of Clubs");
        foreach (var c in new[] { "5 of Hearts", "Joker", "7 of Hearts" }) Put(game, c, Spot);
        Press(game, "Take a joker");
        Click(game, Hand, card);
        var result = Click(game, Spot, "Joker");
        Assert.Equal(fits, result.Outcome == PickOutcomeEnum.Done);
        if (fits)
        {
            Assert.Equal(new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }, Names(game, Spot));
            Assert.Contains("Joker", Names(game, Hand));
        }

        NoProblems(game);
    }

    [Fact]
    public void A_joker_in_a_set_is_taken_back_only_by_the_cards_that_complete_it()
    {
        var game = WithHand(true, "9 of Clubs", "9 of Diamonds", "9 of Hearts", "2 of Clubs");
        foreach (var c in new[] { "9 of Spades", "9 of Hearts", "Joker" }) Put(game, c, Spot);
        Press(game, "Take a joker");
        Click(game, Hand, "9 of Clubs");
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Spot, "Joker").Outcome); // one 9 is not enough
        PickEngine.Cancel(game.Room, South);
        Press(game, "Take a joker");
        Click(game, Hand, "9 of Clubs");
        Click(game, Hand, "9 of Hearts"); // a suit already there
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Spot, "Joker").Outcome);
        PickEngine.Cancel(game.Room, South);
        Press(game, "Take a joker");
        Click(game, Hand, "9 of Clubs");
        Click(game, Hand, "9 of Diamonds");
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Spot, "Joker").Outcome);
        Assert.Equal(4, game.Room.Grid[Spot].Cards.Count);
        Assert.Contains("Joker", Names(game, Hand));
        NoProblems(game);
    }

    [Fact]
    public void A_missing_suit_goes_on_a_set_and_its_joker_stays()
    {
        var game = WithHand(true, "9 of Clubs", "2 of Clubs");
        foreach (var c in new[] { "9 of Spades", "9 of Hearts", "Joker" }) Put(game, c, Spot);
        Press(game, "Add to a meld");
        Click(game, Hand, "9 of Clubs");
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(4, game.Room.Grid[Spot].Cards.Count);
        NoProblems(game);
    }

    [Fact]
    public void Melds_go_only_on_your_own_spots()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "2 of Clubs");
        foreach (var card in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Click(game, Hand, card);
        Assert.NotEqual(PickOutcomeEnum.Done, ClickCell(game, NorthSpot).Outcome);
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, 43).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void Nobody_lays_down_in_the_first_lap()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "2 of Clubs");
        game.Set("Turns", "3");
        var lay = game.Room.ManualTriggers.First(t => t.Name == "Lay down" && t.VisibleTo.Contains(South));
        Assert.False(PickEngine.Usable(game.Room, lay, South));
        game.Set("Turns", "4");
        Assert.True(PickEngine.Usable(game.Room, lay, South));
    }

    [Fact]
    public void An_opening_counts_every_meld_of_the_turn_and_the_next_needs_one_more()
    {
        var game = WithHand(false, "King of Spades", "King of Hearts", "King of Diamonds", "9 of Clubs", "10 of Clubs",
            "Jack of Clubs", "3 of Spades", "4 of Spades", "5 of Spades", "9 of Hearts", "2 of Diamonds");
        Put(game, "3 of Clubs", 15); // East plays next
        foreach (var card in new[] { "King of Spades", "King of Hearts", "King of Diamonds" }) Click(game, Hand, card);
        ClickCell(game, Spot);
        foreach (var card in new[] { "9 of Clubs", "10 of Clubs", "Jack of Clubs" }) Click(game, Hand, card);
        ClickCell(game, Spot2); // 30 + 29: opened
        Assert.True(game.Eval("South.Opened").AsBool());
        foreach (var card in new[] { "3 of Spades", "4 of Spades", "5 of Spades" }) Click(game, Hand, card);
        ClickCell(game, 53); // + 12, still this opening: 30 + 29 + 12
        Assert.Equal(71, Number(game, "game.Turn_Points"));
        Assert.True(game.Eval("game.Opening").AsBool(), "opening");
        Click(game, Hand, "9 of Hearts", doubleClick: true);
        Assert.Equal(72, Number(game, "game.Target"));
        NoProblems(game);
    }

    [Fact]
    public void Tolerant_a_card_that_fits_a_meld_cant_be_discarded()
    {
        var game = WithHand(false, "8 of Hearts", "2 of Clubs", "9 of Spades");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, 9); // North's meld
        Put(game, "3 of Clubs", 15);
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Hand, "8 of Hearts", doubleClick: true).Outcome);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "9 of Spades", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Theory]
    [InlineData(9, "9 of Diamonds,10 of Diamonds,Joker,Queen of Diamonds")]
    [InlineData(21, "9 of Diamonds,10 of Diamonds,Joker,Queen of Diamonds")]
    [InlineData(37, "10 of Diamonds,Joker,Queen of Diamonds,King of Diamonds")]
    [InlineData(37, "Joker,10 of Diamonds,Queen of Diamonds,King of Diamonds")]
    public void Tolerant_the_card_a_joker_stands_for_is_a_plus_too(int spot, string meld)
    {
        var game = WithHand(false, "Jack of Diamonds", "2 of Clubs", "9 of Spades");
        foreach (var c in meld.Split(',')) Put(game, c, spot);
        Put(game, "3 of Clubs", 15);
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Hand, "Jack of Diamonds", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void A_full_set_is_complete_its_joker_stays_and_nothing_is_a_plus()
    {
        var game = WithHand(true, "Jack of Diamonds", "2 of Clubs", "9 of Spades");
        foreach (var c in new[] { "Joker", "Jack of Hearts", "Jack of Clubs", "Jack of Spades" }) Put(game, c, NorthSpot);
        Put(game, "3 of Clubs", 15);
        Press(game, "Take a joker");
        Click(game, Hand, "Jack of Diamonds");
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, NorthSpot, "Joker").Outcome); // the set is complete
        PickEngine.Cancel(game.Room, South);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "Jack of Diamonds", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void Tolerant_the_missing_suit_of_a_set_of_three_with_a_joker_is_a_plus()
    {
        var game = WithHand(false, "Jack of Diamonds", "2 of Clubs", "9 of Spades");
        foreach (var c in new[] { "Joker", "Jack of Hearts", "Jack of Clubs" }) Put(game, c, NorthSpot);
        Put(game, "3 of Clubs", 15);
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Hand, "Jack of Diamonds", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void A_full_set_with_two_jokers_has_no_plus()
    {
        var game = WithHand(false, "Jack of Diamonds", "2 of Clubs", "9 of Spades");
        foreach (var c in new[] { "Joker", "Joker", "Jack of Clubs", "Jack of Spades" }) Put(game, c, NorthSpot);
        Put(game, "3 of Clubs", 15);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "Jack of Diamonds", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void Penalty_discarding_a_card_that_fits_a_meld_costs_50()
    {
        var game = WithHand(false, "Queen of Diamonds", "2 of Clubs");
        foreach (var c in new[] { "Queen of Spades", "Queen of Hearts", "Queen of Clubs" }) Put(game, c, 9);
        Put(game, "3 of Clubs", 15);
        game.Set("Mistakes", "Penalty");
        Click(game, Hand, "Queen of Diamonds", doubleClick: true);
        Assert.Equal(50, Number(game, "South.Score"));
        NoProblems(game);
    }

    [Fact]
    public void After_the_discard_a_last_joker_may_go_on_a_meld_to_win()
    {
        var game = WithHand(true, "Joker", "2 of Clubs");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, Spot);
        Put(game, "3 of Clubs", 15);
        Click(game, Hand, "2 of Clubs", doubleClick: true);
        Assert.Equal("Last Joker", game.Shown("Phase"));
        Press(game, "Add to a meld");
        Click(game, Hand, "Joker");
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome);
        Assert.Equal(-10, Number(game, "South.Score"));
        NoProblems(game);
    }

    [Fact]
    public void Penalty_taking_the_piles_card_and_not_opening_costs_50()
    {
        var game = WithHand(false, "5 of Hearts", "9 of Spades");
        Put(game, "3 of Clubs", 15); // East, who plays next, has cards (as in every real game)
        game.Set("Mistakes", "Penalty");
        game.Set("Took_Discard", "Yes");
        Click(game, Hand, "9 of Spades", doubleClick: true);
        Assert.Equal(50, Number(game, "South.Score"));
        Assert.Equal("Draw", game.Shown("Phase"));
        NoProblems(game);
    }

    [Fact]
    public void Penalty_laying_down_under_51_ends_the_round_with_100_for_that_player()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "2 of Clubs", "9 of Spades");
        game.Set("Mistakes", "Penalty");
        foreach (var card in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Click(game, Hand, card);
        ClickCell(game, Spot);
        Click(game, Hand, "9 of Spades", doubleClick: true);
        Assert.Equal(100, Number(game, "South.Score"));
        Assert.Equal(0, Number(game, "East.Score"));
        Assert.NotNull(game.Room.RuleService.Asking); // (the next round waits until everybody has read the scores)
        foreach (var player in game.Room.Players) game.Room.RuleService.Answer(player.Id, "1");
        Assert.Equal(2, Number(game, "game.Round"));
        NoProblems(game);
    }

    [Fact]
    public void Going_out_wins_the_round_and_the_others_count_their_hands()
    {
        var game = WithHand(true, "9 of Spades");
        foreach (var c in new[] { "King of Hearts", "Joker", "3 of Clubs" }) Put(game, c, 15); // East: opened
        foreach (var c in new[] { "2 of Clubs" }) Put(game, c, 1);                            // North: not opened
        SetFor(game, "Opened", -2, "Yes");
        Click(game, Hand, "9 of Spades", doubleClick: true);
        Assert.Equal(-10, Number(game, "South.Score"));
        Assert.Equal(63, Number(game, "East.Score"));
        Assert.Equal(100, Number(game, "North.Score"));
        Assert.Equal(100, Number(game, "West.Score"));
        NoProblems(game);
    }

    [Fact]
    public void A_player_drags_their_own_hand_into_their_own_order_and_nobody_else_can()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts");
        var cards = game.Room.Grid[Hand].Cards;
        var seven = cards.First(c => c.Name == "7 of Hearts");
        Assert.True(game.Room.ReorderCard(South, Hand, seven.Id, cards.Count - 1)); // to the bottom: the left end
        Assert.Equal("7 of Hearts", Names(game, Hand)[0]);
        Assert.False(game.Room.ReorderCard(-3, Hand, seven.Id, 0));        // North doesn't see South's hand
        Assert.False(game.Room.ReorderCard(South, Spot, seven.Id, 0));     // a meld spot doesn't let players reorder
        Assert.Equal(0, Number(game, "game.Turn_Points"));
        NoProblems(game);
    }

    [Fact]
    public void When_every_card_fits_a_meld_any_may_be_discarded()
    {
        var game = WithHand(false, "8 of Hearts", "4 of Spades");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, 9);
        foreach (var c in new[] { "Queen of Spades", "Queen of Hearts", "Queen of Clubs" }) Put(game, c, 11);
        Put(game, "3 of Clubs", 15);
        Put(game, "Queen of Diamonds", Stock); // on top: drawn next
        game.Set("Phase", "Draw");
        Assert.Equal(PickOutcomeEnum.Done, DrawTop(game).Outcome);
        Assert.False(game.Eval("game.All_Plus").AsBool()); // the 4 of Spades fits nothing
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Hand, "8 of Hearts", doubleClick: true).Outcome);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "4 of Spades", doubleClick: true).Outcome);
        NoProblems(game);

        game = WithHand(false, "8 of Hearts");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, 9);
        foreach (var c in new[] { "Queen of Spades", "Queen of Hearts", "Queen of Clubs" }) Put(game, c, 11);
        Put(game, "3 of Clubs", 15);
        Put(game, "Queen of Diamonds", Stock);
        game.Set("Phase", "Draw");
        DrawTop(game);
        Assert.True(game.Eval("game.All_Plus").AsBool());
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "8 of Hearts", doubleClick: true).Outcome);
        NoProblems(game);
    }

    [Fact]
    public void Bots_put_a_last_joker_on_a_meld()
    {
        var game = WithHand(true, "Joker", "2 of Clubs");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, Spot);
        Put(game, "3 of Clubs", 15);
        Click(game, Hand, "2 of Clubs", doubleClick: true);
        Assert.Equal("Last Joker", game.Shown("Phase"));
        var add = game.Room.ManualTriggers.First(t => t.Name == "Add to a meld" && t.VisibleTo.Contains(South));
        var found = Enumerable.Range(0, 20).Count(_ => PickEngine.RandomSelection(game.Room, South, add, Random.Shared) != null);
        foreach (var problem in game.Room.PendingProblems) _output.WriteLine(problem);
        Assert.True(found > 0);
    }

    [Fact]
    public void The_last_card_may_be_a_plus()
    {
        var game = WithHand(true, "8 of Hearts");
        foreach (var c in new[] { "5 of Hearts", "6 of Hearts", "7 of Hearts" }) Put(game, c, 9);
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Hand, "8 of Hearts", doubleClick: true).Outcome);
        Assert.Equal(-10, Number(game, "South.Score"));
        NoProblems(game);
    }

    [Fact]
    public void With_every_card_on_the_table_the_discard_comes_off_an_end_of_your_own_meld_of_four()
    {
        var game = WithHand(true, "5 of Hearts");
        foreach (var c in new[] { "6 of Hearts", "7 of Hearts", "8 of Hearts" }) Put(game, c, Spot);
        Put(game, "3 of Clubs", 15);
        Press(game, "Add to a meld");
        Click(game, Hand, "5 of Hearts");
        Assert.Equal(PickOutcomeEnum.Done, ClickCell(game, Spot).Outcome); // the meld becomes 4: allowed
        Assert.Empty(game.Room.Grid[Hand].Cards);
        Assert.NotEqual(PickOutcomeEnum.Done, Click(game, Spot, "7 of Hearts", doubleClick: true).Outcome); // a middle card
        Assert.Equal(PickOutcomeEnum.Done, Click(game, Spot, "8 of Hearts", doubleClick: true).Outcome);
        Assert.Equal(-10, Number(game, "South.Score"));
        NoProblems(game);
    }

    [Fact]
    public void The_last_card_isnt_laid_on_the_table_with_no_meld_of_four_to_discard_from()
    {
        var queen = WithHand(true, "Queen of Diamonds");
        foreach (var c in new[] { "Queen of Spades", "Queen of Hearts", "Queen of Clubs" }) Put(queen, c, 9);
        Press(queen, "Add to a meld");
        Click(queen, Hand, "Queen of Diamonds");
        Assert.NotEqual(PickOutcomeEnum.Done, ClickCell(queen, 9).Outcome); // North's meld, and South has no meld of 4
        NoProblems(queen);
    }

    [Fact]
    public void Bots_find_a_meld_by_picking_at_random()
    {
        var game = WithHand(false, "5 of Hearts", "6 of Hearts", "7 of Hearts", "2 of Clubs", "9 of Spades");
        var lay = game.Room.ManualTriggers.First(t => t.Name == "Lay down" && t.VisibleTo.Contains(South));
        var found = Enumerable.Range(0, 50).Count(_ => PickEngine.RandomSelection(game.Room, South, lay, Random.Shared) != null);
        foreach (var problem in game.Room.PendingProblems) _output.WriteLine(problem);
        Assert.True(found > 0);
    }
}

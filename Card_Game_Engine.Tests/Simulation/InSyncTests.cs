using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// In Sync (Library, v0.41) is built with today's formulas only. Bots play it blind and lose, so Simulate never
/// reaches the win: these tests play it as two people in sync would (always the lowest card held, or the highest
/// in Ebb) and make the mistakes on purpose.
/// </summary>
public class InSyncTests
{
    private const int South = -1, North = -2, NorthHand = 0, Deck = 6, Pile = 7, Out = 8, SouthHand = 10, ReadySouth = -1, ReadyNorth = -5,
        LowTide = -4;

    private static string Json([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets", "library",
            "in-sync.json"));
    }

    private static string User(int player) => BotSeat.UserIdFor(player);

    /// <summary>A game with both seats taken (by bots that the test moves itself), started with these options.</summary>
    private static TestGame Start(params (string Option, string Value)[] options)
    {
        var game = new TestGame(Json());
        game.Room.Bots.Add(new BotSeat(South));
        game.Room.Bots.Add(new BotSeat(North));
        foreach (var (option, value) in options)
            Assert.Null(game.Room.SetOption(game.Var(option).Id, value));
        game.Room.RuleService.FireTriggerIfFound(0);
        return game;
    }

    private static void BothReady(TestGame game)
    {
        // Only a player who holds cards gets Ready (an empty hand counts as ready)
        Assert.Equal("Get ready", game.Shown("Phase"));
        if (Hand(game, South).Count > 0) game.Room.RuleService.FireTriggerIfFound(ReadySouth, User(South));
        if (Hand(game, North).Count > 0) game.Room.RuleService.FireTriggerIfFound(ReadyNorth, User(North));
        Assert.Equal("Play", game.Shown("Phase"));
    }

    private static int Number(Card card) => int.Parse(card.Name!);
    private static List<Card> Hand(TestGame game, int player) => game.Room.Grid[player == South ? SouthHand : NorthHand].Cards;

    private static void Play(TestGame game, int player) =>
        game.Room.RuleService.ProcessActions(
            new List<Action> { BotService.HandMove(player == South ? SouthHand : NorthHand, Pile, 1) }, User(player),
            "plays");

    /// <summary>The player whose next card comes first: the lowest held (the highest in Ebb).</summary>
    private static int Next(TestGame game, bool ebb)
    {
        var south = Hand(game, South).Select(Number).DefaultIfEmpty(ebb ? 0 : 101);
        var north = Hand(game, North).Select(Number).DefaultIfEmpty(ebb ? 0 : 101);
        return ebb ? (south.Max() > north.Max() ? South : North) : (south.Min() < north.Min() ? South : North);
    }

    /// <summary>Plays level after level in the right order until the game ends.</summary>
    private static void PlayInSync(TestGame game, bool ebb)
    {
        for (var moves = 0; !game.Room.Ended && moves < 2000; moves++)
        {
            if (game.Shown("Phase") == "Get ready") BothReady(game);
            else Play(game, Next(game, ebb));
        }
    }

    [Fact]
    public void Playing_in_sync_wins_at_the_goal()
    {
        var game = Start(("Goal", "Level 8"));
        PlayInSync(game, ebb: false);
        Assert.True(game.Room.Ended);
        Assert.Equal("In sync!", game.Room.EndTitle);
        Assert.Equal("8", game.Shown("Level"));
        Assert.Equal("3", game.Shown("Lives")); // never a mistake: the top card of a hand is its lowest
        Assert.Equal("3", game.Shown("Shells")); // a Shell for every clean level, at most 3
    }

    [Fact]
    public void Ebb_counts_down_from_100()
    {
        var game = Start(("Goal", "Level 8"), ("Count", "Ebb"));
        var hand = Hand(game, South).Concat(Hand(game, North)).Select(Number).ToList();
        Assert.Equal(2, hand.Count);
        PlayInSync(game, ebb: true);
        Assert.Equal("In sync!", game.Room.EndTitle);
        Assert.Equal("3", game.Shown("Lives"));
    }

    [Fact]
    public void A_full_climb_ends_at_level_50_with_every_card_played()
    {
        var game = Start(("Goal", "Full climb"));
        foreach (var cell in new[] { SouthHand, NorthHand })
        {
            game.Room.Grid[Deck].Cards.AddRange(game.Room.Grid[cell].Cards);
            game.Room.Grid[cell].Cards.Clear();
        }

        // Level 50: all 100 cards, odd numbers to South, even to North (the lowest on top)
        for (var n = 100; n >= 1; n--) game.Place(n.ToString(), n % 2 == 1 ? SouthHand : NorthHand);
        game.Set("Level", "50");
        PlayInSync(game, ebb: false);
        Assert.Equal("In sync!", game.Room.EndTitle);
        Assert.Equal("50", game.Shown("Level"));
        Assert.Equal(100, game.Room.Grid[Pile].Cards.Count);
    }

    /// <summary>Level 3 with South holding 10, 20, 30 and North 15, 25, 35.</summary>
    private static TestGame Dealt(params (string Option, string Value)[] options)
    {
        var game = Start(options);
        foreach (var cell in new[] { SouthHand, NorthHand })
        {
            game.Room.Grid[Deck].Cards.AddRange(game.Room.Grid[cell].Cards); // back to the deck
            game.Room.Grid[cell].Cards.Clear();
        }

        foreach (var n in new[] { 30, 20, 10 }) game.Place(n.ToString(), SouthHand);
        foreach (var n in new[] { 35, 25, 15 }) game.Place(n.ToString(), NorthHand);
        game.Set("Level", "3");
        BothReady(game);
        return game;
    }

    [Fact]
    public void A_mistake_costs_a_life_and_sends_the_skipped_cards_out()
    {
        var game = Dealt();
        Play(game, South); // 10
        Play(game, South); // 20, while North still holds 15
        Assert.Equal("2", game.Shown("Lives"));
        Assert.Equal(new[] { "15" }, game.Room.Grid[Out].Cards.Select(c => c.Name));
        Assert.Equal("Get ready", game.Shown("Phase")); // Easy: the level goes on after Ready
        Assert.Equal("3", game.Shown("Level"));
        BothReady(game);
        Play(game, North); // 25
        Play(game, South); // 30
        Play(game, North); // 35: the level is done, but not clean
        Assert.Equal("4", game.Shown("Level"));
        Assert.Equal("1", game.Shown("Shells"));
    }

    [Theory]
    [InlineData("Hard", "2")]
    [InlineData("Very hard", "1")]
    public void A_mistake_in_a_harder_game_goes_back_levels(string mistakes, string level)
    {
        var game = Dealt(("Mistakes", mistakes));
        Play(game, North); // 15, while South still holds 10
        Assert.Equal("2", game.Shown("Lives"));
        Assert.Equal(level, game.Shown("Level"));
        Assert.Equal("Get ready", game.Shown("Phase"));
        Assert.Equal(int.Parse(level), Hand(game, South).Count); // dealt again
    }

    [Fact]
    public void The_last_life_lost_ends_the_game()
    {
        var game = Dealt(("Lives", "1"));
        Play(game, North);
        Assert.True(game.Room.Ended);
        Assert.Equal("Out of lives", game.Room.EndTitle);
    }

    /// <summary>A double click on a hand card (the Play action): done at once when the card may be played.</summary>
    private static PickResult DoubleClick(TestGame game, int player, string card)
    {
        var hand = player == South ? SouthHand : NorthHand;
        var index = game.Room.Grid[hand].Cards.FindIndex(c => c.Name == card);
        Assert.True(index >= 0, $"{card} is not in the hand");
        var result = PickEngine.Click(game.Room, player, hand, index, null, null, true);
        if (result.Outcome == PickOutcomeEnum.Done)
            game.Room.RuleService.FireAction(result.Action!, User(player), result.Picks!);
        return result;
    }

    [Fact]
    public void A_double_click_plays_the_next_card_only()
    {
        var game = Dealt();
        Assert.NotEqual(PickOutcomeEnum.Done, DoubleClick(game, South, "20").Outcome); // not South's next card
        Assert.Empty(game.Room.Grid[Pile].Cards);
        Assert.Equal(PickOutcomeEnum.Done, DoubleClick(game, South, "10").Outcome);
        Assert.Equal("10", game.Room.Grid[Pile].Cards[0].Name);
        Assert.Equal("Play", game.Shown("Phase")); // checked like any card played: no mistake
        Assert.Equal("South", game.Shown("Last_Player")); // who played it, for a Wave
        DoubleClick(game, South, "20"); // now the next card, but North still holds 15
        Assert.Equal("2", game.Shown("Lives"));
        Assert.Equal(new[] { "15" }, game.Room.Grid[Out].Cards.Select(c => c.Name));
    }

    [Fact]
    public void After_a_mistake_an_empty_hand_counts_as_ready()
    {
        var game = Start();
        foreach (var cell in new[] { SouthHand, NorthHand })
        {
            game.Room.Grid[Deck].Cards.AddRange(game.Room.Grid[cell].Cards);
            game.Room.Grid[cell].Cards.Clear();
        }

        foreach (var n in new[] { 40, 10 }) game.Place(n.ToString(), SouthHand);
        game.Place("20", NorthHand);
        game.Set("Level", "2");
        BothReady(game);
        Play(game, North); // 20 while South holds 10: a mistake, North's hand is empty
        Assert.Equal("Get ready", game.Shown("Phase"));
        Assert.Empty(Hand(game, North));
        Assert.False(game.Room.IsManualTriggerAvailable(game.Room.ManualTriggers.First(t => t.Id == ReadyNorth), North));
        game.Room.RuleService.FireTriggerIfFound(ReadySouth, User(South));
        Assert.Equal("Play", game.Shown("Phase")); // South alone was enough
    }

    [Fact]
    public void A_wave_and_low_tide_trade_shells()
    {
        var game = Start();
        foreach (var cell in new[] { SouthHand, NorthHand })
        {
            game.Room.Grid[Deck].Cards.AddRange(game.Room.Grid[cell].Cards);
            game.Room.Grid[cell].Cards.Clear();
        }

        foreach (var n in new[] { 41, 40 }) game.Place(n.ToString(), SouthHand);
        foreach (var n in new[] { 42, 39 }) game.Place(n.ToString(), NorthHand);
        game.Set("Level", "2");
        BothReady(game);

        game.Room.RuleService.FireTriggerIfFound(LowTide, User(South)); // (a bot that doesn't think says yes)
        Assert.Equal("0", game.Shown("Shells"));
        Assert.Equal("Yes", game.Shown("Low_Tide"));

        Play(game, North); // 39
        Play(game, South); // 40: the next number, by the other player
        Assert.Equal("1", game.Shown("Shells"));
        Play(game, South); // 41: the next number, but by the same player
        Assert.Equal("1", game.Shown("Shells"));
        Play(game, North); // 42: a Wave, and a clean level
        Assert.Equal("3", game.Shown("Shells"));
        Assert.Equal("3", game.Shown("Level"));
    }

    /// <summary>v0.60: whoever presses Low tide says yes, the others are asked; one yes and one no is a tie, and the Shell stays.</summary>
    [Theory]
    [InlineData("true", "Passed", "0", "Yes", "Low tide! A Shell is spent.")]
    [InlineData("false", "Tie", "1", "No", "As many yes as no: the Shell stays")]
    public void Low_tide_is_a_vote_that_everybody_reads(string answer, string result, string shells, string lowTide, string said)
    {
        var game = Dealt();
        game.Room.Bots.Clear(); // the seats answer for themselves
        game.Room.PendingMessages.Clear();

        game.Room.RuleService.FireTriggerIfFound(LowTide, SeatUser.IdFor(South));
        Assert.Equal(new[] { North }, game.Room.RuleService.Asking!.Waiting);
        Assert.Null(game.Room.RuleService.Asking.Vote!.Shown(game.Room, over: false)); // who said what: once it is over
        Assert.Null(game.Room.RuleService.Answer(North, answer));

        Assert.Equal(result, game.Shown("Tide_Vote"));
        Assert.Equal(shells, game.Shown("Shells"));
        Assert.Equal(lowTide, game.Shown("Low_Tide"));
        Assert.Equal("Play", game.Shown("Phase"));
        var votes = Assert.Single(game.Room.PendingMessages, m => m.Vote != null).Vote!.Votes;
        Assert.Equal(new bool?[] { true, answer == "true" }, votes.Select(v => v.Yes));
        Assert.Contains(game.Room.PendingMessages, m => m.Text == said);
    }
}

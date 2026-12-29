using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>
/// v0.61: where nothing is hidden a bot learns in its pretend games what the others would answer, and keeps what is sure. Three
/// in a row shows it: where one good answer springs a trap, a bot that expects careless rivals walks into it, however long it
/// thinks.
/// </summary>
public class OpenThinkerTests
{
    private static Room Play(params int[] squares)
    {
        var room = BotGames.Start(BotGames.ThreeInARow, 1);
        foreach (var square in squares)
        {
            var seat = room.Players.Select(p => p.Id).First(p => SeatOptions.Quick(room, p) != null);
            Assert.Null(BotService.Perform(room, seat, SeatOptions.Of(room, seat, new Random(1)).Single(o => On(o) == square).Intention!));
        }

        return room;
    }

    /// <summary>The square (0 to 8) an option puts a mark on.</summary>
    private static int On(SeatOption option) => option.Intention!.Picks!.Groups[0].Cell!.Value;

    private static Thought Think(Room room, int games, int seed, int minds = 1)
    {
        var seat = room.Players.Select(p => p.Id).First(p => SeatOptions.Quick(room, p) != null);
        var judge = Judge.Practise(room, null, null, TimeSpan.Zero, new Random(1), default);
        return Thinker.Think(room, GameState.Capture(room), seat, judge, new ThinkingBudget(TimeSpan.FromMinutes(5), games, minds), new Random(seed), default);
    }

    /// <summary>The game itself: a row across, down and both ways aslant ends it, and so does a full board.</summary>
    [Theory]
    [InlineData(1.0, 3, 0, 4, 1, 5)]
    [InlineData(1.0, 2, 0, 5, 1, 8)]
    [InlineData(1.0, 0, 1, 4, 2, 8)]
    [InlineData(0.0, 0, 2, 1, 4, 5, 6)]
    [InlineData(0.5, 0, 4, 8, 1, 7, 6, 2, 5, 3)]
    public void Three_in_a_row_ends_it(double first, params int[] squares)
    {
        Assert.False(Play(squares[..^1]).Ended);
        var room = Play(squares);
        Assert.True(room.Ended);
        Assert.Equal(first, room.Won.WorthTo(-1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(8)]
    public void Only_the_middle_holds_against_a_corner(int corner)
    {
        for (var seed = 0; seed < 4; seed++) Assert.Equal(4, On(Think(Play(corner), 500, seed).Choice!));
    }

    /// <summary>X in two corners across from each other, O between them: a third corner loses, an edge holds.</summary>
    [Fact]
    public void The_trap_of_two_corners_is_seen()
    {
        for (var seed = 0; seed < 4; seed++) Assert.Contains(On(Think(Play(0, 4, 8), 500, seed).Choice!), new[] { 1, 3, 5, 7 });
        // (and it is the answers that do it: with careless rivals a corner looks best, however many pretend games)
        Assert.Contains(On(Think(Play(0, 4, 8), 6000, 1, minds: 0).Choice!), new[] { 2, 6 });
    }

    [Fact]
    public void It_takes_a_win_and_stops_one()
    {
        Assert.Equal(2, On(Think(Play(0, 3, 1, 4), 200, 1).Choice!)); // X has the top row but one
        Assert.Equal(2, On(Think(Play(0, 4, 1), 200, 1).Choice!)); // O must be there first
    }

    [Fact]
    public void The_same_chance_gives_the_same_thought()
    {
        var (one, two) = (Think(Play(), 60, 5), Think(Play(), 60, 5));
        Assert.Equal(one.Options.Select(o => (o.Worth, o.Games)), two.Options.Select(o => (o.Worth, o.Games)));
        Assert.Equal(180, one.Options.Sum(o => o.Games)); // (three times as many where nothing is hidden)
    }

    /// <summary>O has two ways to win and X can stop only one: it is lost, whatever X does. X knows it of all but one, and takes that.</summary>
    [Fact]
    public void What_is_sure_is_known_as_sure()
    {
        // X X O     X to move: the right column and the slant are both open to O
        // . O .
        // . X O
        // With one answer left there is nothing to choose any more, so it stops thinking after a few games
        for (var seed = 0; seed < 10; seed++)
        {
            var stuck = Think(Play(1, 4, 7, 2, 0, 8), 500, seed);
            Assert.True(stuck.Games < 50);
            Assert.All(stuck.Options.Where(o => o.Option != stuck.Choice), o => Assert.Equal(0, o.Worth));
        }
    }

    /// <summary>One move holds, the others lose: it takes the one, also when that looked bad in the few games it needed to find out.</summary>
    [Fact]
    public void A_sure_loss_is_never_taken_while_something_else_is_left()
    {
        for (var seed = 0; seed < 30; seed++) Assert.Equal(2, On(Think(Play(0, 4, 1), 500, seed).Choice!));
    }

    /// <summary>A win on the spot needs no more thinking.</summary>
    [Fact]
    public void A_win_on_the_spot_is_taken_at_once()
    {
        var thought = Think(Play(0, 4, 6, 2, 7, 8), 500, 1); // X has the left column but one, O the right one
        Assert.Equal(3, On(thought.Choice!));
        Assert.True(thought.Games < 50);
    }

    /// <summary>With the clock several lines of thought run beside each other and tell each other what they found.</summary>
    [Fact]
    public void Several_lines_of_thought_come_to_one_answer()
    {
        var room = Play(0, 4, 8);
        var seat = room.Players.Select(p => p.Id).First(p => SeatOptions.Quick(room, p) != null);
        var judge = Judge.Practise(room, null, null, TimeSpan.Zero, new Random(1), default);
        var thought = Thinker.Think(room, GameState.Capture(room), seat, judge, new ThinkingBudget(TimeSpan.FromSeconds(3), Minds: 4), new Random(1), default);
        Assert.Contains(On(thought.Choice!), new[] { 1, 3, 5, 7 });
    }

    /// <summary>With hidden cards Hard thinks as it did: number by number what a bot does that learns no answers.</summary>
    [Theory]
    [InlineData("chkobba")]
    [InlineData("crazy-eights")]
    [InlineData("hearts")]
    [InlineData("spades")]
    [InlineData("go-fish")]
    [InlineData("mau-stack")]
    [InlineData("old-maid")]
    [InlineData("rummy-51")]
    [InlineData("blackjack")]
    public void Where_cards_are_hidden_nothing_changes(string id)
    {
        // (a hand of Blackjack may be over before anyone does anything)
        var room = Enumerable.Range(3, 20).Select(seed => BotGames.Start(id, seed)).First(r => r.Players.Any(p => SeatOptions.Quick(r, p.Id) != null));
        var seat = room.Players.Select(p => p.Id).First(p => SeatOptions.Quick(room, p) != null);
        var judge = Judge.Practise(room, null, new[] { "0" }, TimeSpan.Zero, new Random(1), default);
        Thought With(int minds) => Thinker.Think(room, GameState.Capture(room), seat, judge, new ThinkingBudget(TimeSpan.FromMinutes(5), 40, minds), new Random(2), default);
        var (plain, open) = (With(0), With(1));
        Assert.Equal(plain.Options.Select(o => (o.Worth, o.Games)), open.Options.Select(o => (o.Worth, o.Games)));
    }

    /// <summary>What is left to guess is about which cards are unknown, never about how they really lie.</summary>
    [Theory]
    [InlineData(BotGames.ThreeInARow, true)]
    [InlineData("chkobba", false)]
    [InlineData("spades", false)]
    public void Whether_there_is_anything_to_guess(string id, bool nothing)
    {
        var room = BotGames.Start(id, 3);
        for (var seed = 0; seed < 20; seed++)
        {
            var now = GameState.Capture(room);
            var other = room.Pretend(new Random(seed));
            now.Restore(other);
            Assert.Equal(nothing, Guess.Deal(other, room.Players[0].Id, now.Memory, new Random(seed)).Nothing);
        }
    }
}

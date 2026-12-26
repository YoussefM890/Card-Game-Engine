using Card_Game_Engine.Engine.Bots;

namespace Card_Game_Engine.Tests.Bots;

using Looks = Card_Game_Engine.Engine.Bots.Looks; // (the tests have a folder of that name too)

/// <summary>v0.58: how a thinking bot weighs what it sees soon in a pretend game against what it sees at the end.</summary>
public class LooksTests
{
    /// <summary>Two options over many guesses: how each stands after a round and at the end, with luck in it.</summary>
    private static Looks Seen(int guesses, (double A, double B, double Luck) soon, (double A, double B, double Luck) end)
    {
        var looks = new Looks(2);
        var random = new Random(3);
        double Luck(double much) => (random.NextDouble() - 0.5) * 2 * much;
        for (var g = 0; g < guesses; g++)
        {
            for (var option = 0; option < 2; option++)
            {
                var seen = looks.Start(option);
                seen[0] = (option == 0 ? soon.A : soon.B) + Luck(soon.Luck);
                seen[^1] = (option == 0 ? end.A : end.B) + Luck(end.Luck);
            }

            looks.Compare();
        }

        looks.Weigh();
        return looks;
    }

    [Fact]
    public void What_a_move_brings_soon_is_not_drowned_by_the_luck_of_what_comes_after()
    {
        // Option 0 is a little better at once; the ends say the opposite, but only by luck (far apart from guess to guess)
        var looks = Seen(20, (0.55, 0.50, 0.01), (0.45, 0.50, 0.5));
        Assert.True(looks.Worth(0) > looks.Worth(1));
        Assert.Equal(20, looks.Games(0));
    }

    [Fact]
    public void What_shows_only_at_the_end_decides_when_all_stand_the_same_before()
    {
        var looks = Seen(40, (0.5, 0.5, 0), (0.60, 0.30, 0.2));
        Assert.True(looks.Worth(0) > looks.Worth(1));
    }

    [Fact]
    public void With_many_games_the_end_wins_over_a_small_gain_soon()
    {
        // Taking something now, and losing by it later: seen clearly, the end counts
        var looks = Seen(4000, (0.52, 0.50, 0.01), (0.40, 0.50, 0.2));
        Assert.True(looks.Worth(0) < looks.Worth(1));
    }
}

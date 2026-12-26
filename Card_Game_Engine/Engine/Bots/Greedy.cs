using System.Diagnostics;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: a bot for games in which several players act at the same time, where there is no "my move, then yours" to think
/// ahead about. It tries each thing its seat may do once, on guesses of the cards it doesn't know
/// (<see cref="Guess"/>), and does the one after which it stands best by what counts in the game (<see cref="Judge.Stands"/>).
/// Things that come to the same are left to chance. When even the best one makes it stand worse than leaving things as they
/// are, it says how often (<see cref="Thought.Wait"/>), and lets the others go first.
/// </summary>
public static class Greedy
{
    /// <param name="room">Only its settings are used, which don't change while playing: safe while the real game goes on.</param>
    /// <param name="now">The real table, saved while nobody could change it. What the seat can't know is never used.</param>
    /// <param name="budget">Its games are the guesses each thing is tried on.</param>
    public static Thought Choose(Room room, GameState now, int seat, Judge judge, ThinkingBudget budget, Random random, CancellationToken stop)
    {
        using var hush = QuietConsole.Hush();
        var game = new PretendGame(room, random);
        now.Restore(game.Room);
        var proposed = game.Room.RuleService.Asking?.Defaults.GetValueOrDefault(seat);
        var options = SeatOptions.Of(game.Room, seat, random, stop);
        if (options.Count == 0) return new Thought(null, Array.Empty<(SeatOption, double, int)>(), 0);

        var gains = new double[options.Count];
        var (tried, worse) = (new int[options.Count], new int[options.Count]);
        var watch = Stopwatch.StartNew();
        var played = 0;
        for (var n = 0; n < budget.Games && !stop.IsCancellationRequested && (n == 0 || watch.Elapsed < budget.Time); n++)
        {
            now.Restore(game.Room);
            game.Room.Random = random;
            var guess = Guess.Deal(game.Room, seat, now.Memory, random);
            if (judge.Stands(game.Room, seat) is not { } still) break; // the formula doesn't work here: left to chance
            var table = GameState.Capture(game.Room);
            var luck = random.Next();
            var after = new (double? Stands, double? Won)[options.Count];
            for (var o = 0; o < options.Count; o++)
            {
                table.Restore(game.Room);
                game.Room.Random = new Random(luck);
                if (!game.Try(seat, options[o], guess)) continue;
                played++;
                after[o] = game.Room.Ended && game.Room.Won.WorthTo(seat) is { } won ? (null, won) : (judge.Stands(game.Room, seat), null);
            }

            // Winning is better than anything else seen here, losing worse, by as much as the rest differs
            var numbers = after.Select(a => a.Stands).OfType<double>().Append(still).ToList();
            var (low, high) = (numbers.Min(), numbers.Max());
            var step = Math.Max(1, high - low);
            for (var o = 0; o < options.Count; o++)
            {
                var gain = after[o] switch
                {
                    (null, { } won) => won > 0.5 ? high + step - still : won < 0.5 ? low - step - still : 0,
                    ({ } stands, _) => stands - still,
                    _ => double.NaN,
                };
                if (double.IsNaN(gain)) continue;
                gains[o] += gain;
                tried[o]++;
                if (gain < -Same(still)) worse[o]++;
            }
        }

        var all = options.Select((option, o) => (option, tried[o] == 0 ? double.NegativeInfinity : gains[o] / tried[o], tried[o])).ToList();
        var best = all.Max(x => x.Item2);
        var equal = Enumerable.Range(0, all.Count).Where(o => all[o].Item2 >= best - Same(best)).ToList();
        if (double.IsNegativeInfinity(best)) equal = Enumerable.Range(0, all.Count).ToList();
        // (a question all of whose answers come to the same gets the one that is proposed, as from any other bot)
        var choice = equal.Count == options.Count && options.FindIndex(o => o.Answer != null && o.Answer == proposed) is >= 0 and var asked
            ? asked
            : equal[random.Next(equal.Count)];
        return new Thought(options[choice], all, played, options[choice].Answer != null || tried[choice] == 0 ? 0 : (double)worse[choice] / tried[choice]);
    }

    private static double Same(double number) => 1e-9 * Math.Max(1, double.IsInfinity(number) ? 1 : Math.Abs(number));
}

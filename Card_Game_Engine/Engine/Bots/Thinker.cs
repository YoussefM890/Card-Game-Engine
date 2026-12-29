using System.Diagnostics;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>How long a bot may think about one move: until the time is over or that many pretend games were played.</summary>
/// <param name="Minds">v0.61: where nothing is hidden it learns what the others would answer, in so many lines of thought at most beside
/// each other (<see cref="OpenThinker"/>). 0: it thinks there as everywhere else.</param>
public sealed record ThinkingBudget(TimeSpan Time, int Games = int.MaxValue, int Minds = 0);

/// <summary>What came out of thinking: the choice, and how each option did (for the lab, the tests and the panel).</summary>
/// <param name="Wait">0: do it now. Above it: in this part of what may be so (up to 1) the seat would stand worse by it,
/// so others may go first (<see cref="Greedy"/>; only where several players act at once).</param>
public sealed record Thought(SeatOption? Choice, IReadOnlyList<(SeatOption Option, double Worth, int Games)> Options, int Games, double Wait = 0)
{
    /// <summary>Nothing speaks for one thing or another: the bot does what a bot that doesn't think would do.</summary>
    public static readonly Thought None = new(null, Array.Empty<(SeatOption, double, int)>(), 0);
}

/// <summary>
/// v0.58: a bot that thinks ahead (Monte Carlo search). For each thing its seat may do it plays pretend games: the cards
/// it doesn't know are guessed (<see cref="Guess"/>), the thing is done, everyone goes on at random for a while, and the
/// position is judged (<see cref="Judge"/>) at the end and on the way there. Every option is tried on the same guesses, so none is just lucky;
/// after each part of the time the worse half drops out, and what is left gets the rest of it.
/// Nothing here knows any particular game.
/// </summary>
public static class Thinker
{
    /// <summary>Pretend games an option should get before it may drop out, in <see cref="UsualTime"/>; the length of a
    /// pretend game follows from it. More time gives both: more games and longer ones.</summary>
    private const int GamesPerOption = 14;

    private static readonly TimeSpan UsualTime = TimeSpan.FromMilliseconds(250);

    /// <param name="room">Only its settings are used, which don't change while playing: safe while the real game goes on.</param>
    /// <param name="now">The real table, saved while nobody could change it. What the seat can't know is never used.</param>
    public static Thought Think(Room room, GameState now, int seat, Judge judge, ThinkingBudget budget, Random random,
        CancellationToken stop)
    {
        using var hush = QuietConsole.Hush();
        var game = new PretendGame(room, random);
        now.Restore(game.Room);
        var watch = Stopwatch.StartNew();
        List<SeatOption> options;
        using (var enough = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            if (budget.Games == int.MaxValue) enough.CancelAfter(budget.Time / 5);
            options = SeatOptions.Of(game.Room, seat, random, enough.Token);
        }

        if (options.Count <= 1) return new Thought(options.FirstOrDefault(), options.Select(o => (o, 0.5, 0)).ToList(), 0);

        if (budget.Minds > 0 && Guess.Deal(game.Room, seat, now.Memory, new Random(0)).Nothing)
            return OpenThinker.Think(room, now, seat, judge, options, budget, watch, random, stop);

        var looks = new Looks(options.Count);
        // (in any order: when the time is too short to try them all, it isn't always the same ones that are left out)
        var alive = Enumerable.Range(0, options.Count).OrderBy(_ => random.Next()).ToList();
        var played = 0;
        var length = judge.Knows ? Length(judge.Speed > 0 ? judge.Speed : 5) : 4000;
        var parts = (int)Math.Ceiling(Math.Log2(options.Count));

        // How many moves a pretend game goes on: as many as leave time for enough games of every option. In a slow game
        // rather a few games that get once round the table than many that stop at once.
        // By a number of games (Simulate) it doesn't look at the clock at all: the same seed gives the same game anywhere.
        int Length(double speed)
        {
            if (budget.Games != int.MaxValue) return Math.Clamp(4 * game.Seats.Count, 8, 40);
            var moves = speed * budget.Time.TotalMilliseconds / options.Count;
            var games = GamesPerOption * Math.Sqrt(Math.Max(1, budget.Time / UsualTime));
            return (int)Math.Clamp(moves / games / 2, Math.Max(1, Math.Min(game.Seats.Count, moves / 4)), 400);
        }

        double Used() => Math.Max(watch.Elapsed / budget.Time, (double)played / budget.Games);

        for (var part = 1; part <= parts && !stop.IsCancellationRequested && Used() < 1; part++)
        {
            do
            {
                now.Restore(game.Room);
                game.Room.Random = random;
                var guess = Guess.Deal(game.Room, seat, now.Memory, random);
                var table = GameState.Capture(game.Room);
                var luck = random.Next();
                var before = (Time: watch.Elapsed.TotalMilliseconds, game.Moves);
                foreach (var o in alive)
                {
                    if (stop.IsCancellationRequested || (Used() >= 1 && played > 0)) break;
                    table.Restore(game.Room);
                    game.Room.Random = new Random(luck);
                    if (!game.Try(seat, options[o], guess)) continue;
                    Look(game, seat, judge, length, looks.Start(o), stop);
                    played++;
                }

                looks.Compare();

                if (judge.Knows)
                    length = Length((game.Moves - before.Moves) / Math.Max(0.01, watch.Elapsed.TotalMilliseconds - before.Time));
            } while (!stop.IsCancellationRequested && Used() < (double)part / parts);

            looks.Weigh();
            alive = alive.Where(o => looks.Games(o) > 0).OrderByDescending(looks.Worth).ThenBy(_ => random.Next()).Take(Math.Max(2, (alive.Count + 1) / 2)).ToList();
        }

        if (alive.Count == 0) return new Thought(options[random.Next(options.Count)], options.Select(o => (o, 0.5, 0)).ToList(), 0);
        var best = alive.OrderByDescending(looks.Worth).First();
        var worths = options.Select((o, i) => (o, looks.Worth(i), looks.Games(i))).ToList();
        // A game that never says who won (one from before v0.58) and not what counts either: no reason for anything
        var noReason = !judge.Knows && worths.All(w => w.Item3 == 0 || Math.Abs(w.Item2 - 0.5) < 1e-9);
        return new Thought(noReason ? null : options[best], worths, played);
    }

    /// <summary>
    /// Plays on and judges how the seat stands after one round of the table, after two, four, eight and so on, and at
    /// the end (always the last place of <paramref name="seen"/>; looks not reached stay empty).
    /// </summary>
    private static void Look(PretendGame game, int seat, Judge judge, int length, double[] seen, CancellationToken stop)
    {
        var at = 0;
        var next = game.Seats.Count;
        game.Play(seat, length, stop, !judge.Knows ? null : moves =>
        {
            if (moves != next || moves >= length || at >= seen.Length - 1 || game.Room.Ended) return;
            seen[at++] = judge.Of(game.Room, seat);
            next *= 2;
        });

        // A game that ended before its time stays as it ended
        var end = judge.Of(game.Room, seat);
        for (; judge.Knows && next < length && at < seen.Length - 1; next *= 2) seen[at++] = end;
        seen[^1] = end;
    }
}

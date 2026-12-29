using System.Diagnostics;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.61: how a bot thinks ahead where nothing is hidden from it (<see cref="Guess.Nothing"/>): three in a row, chess. There
/// is no luck of the cards then, so instead of random moves by everybody it learns what each player would answer: every
/// position soon after its move remembers how each answer went for the player who gave it, and the more pretend games
/// came by, the more that player takes what is best for itself (a search tree). What is sure is kept as sure: an answer that wins
/// on the spot, a move after which every answer loses. Further on the moves are drawn at random, but what went well in the
/// pretend games before is taken more often (<see cref="Experience"/>). Nothing here knows any particular game.
/// </summary>
public static class OpenThinker
{
    /// <summary>Pretend games that came by a position before its answers are compared; until then they are random (and noted).</summary>
    private const int Enough = 2;

    /// <summary>How much something seldom tried is worth a try, in chance to win.</summary>
    private const double Curious = 0.5;

    /// <summary>How much an answer's experience elsewhere counts, in pretend games of its own.</summary>
    private const double Elsewhere = 5;

    /// <summary>
    /// A move further on is the best of so many drawn at random. By the clock only one is drawn where finding them takes much
    /// longer than doing them (chess): more pretend games are worth more then.
    /// </summary>
    private const int Drawn = 3;

    /// <summary>So many moves are timed to find that out.</summary>
    private const int Timed = 40;

    /// <summary>Pretend games that should fit into the time; how far each one goes follows from it.</summary>
    private const int Wanted = 200;

    /// <summary>How far a pretend game goes when there is no clock (Simulate, matches).</summary>
    private const int UsualLength = 60;

    /// <summary>
    /// So many times the pretend games by number (Simulate, matches): every one of them tells something sure about the
    /// answers, while with hidden cards most of it is the luck of the guess.
    /// </summary>
    private const int MoreGames = 3;

    /// <param name="options">What the seat may do now (more than one thing).</param>
    /// <param name="watch">Runs since the thinking began.</param>
    public static Thought Think(Room room, GameState now, int seat, Judge judge, List<SeatOption> options, ThinkingBudget budget, Stopwatch watch, Random random, CancellationToken stop)
    {
        var byClock = budget.Games == int.MaxValue;
        var minds = Enumerable.Range(0, byClock ? Math.Clamp(Environment.ProcessorCount / 3, 1, budget.Minds) : 1)
            .Select(_ => new Mind(room, now, seat, judge, options, new Random(random.Next()), byClock)).ToList();
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);

        void Run(Mind mind)
        {
            using var hush = QuietConsole.Hush();
            var length = judge.Knows ? UsualLength : 4000;
            var begun = watch.Elapsed;
            for (var played = 0; !over.IsCancellationRequested && (played == 0 || watch.Elapsed < budget.Time && (byClock || played < MoreGames * budget.Games)); played++)
            {
                if (mind.Decided) break;
                mind.Play(length, over.Token);
                if (!byClock || !judge.Knows) continue;
                var moves = mind.Moves / Math.Max(0.01, (watch.Elapsed - begun).TotalMilliseconds) * budget.Time.TotalMilliseconds;
                length = (int)Math.Clamp(moves / Wanted, Math.Max(1, Math.Min(room.Players.Count, moves / options.Count / 4)), 400);
            }

            if (mind.Decided) over.Cancel(); // (nothing is left to find out: the others needn't go on)
        }

        if (minds.Count == 1) Run(minds[0]);
        else Task.WaitAll(minds.Select(mind => Task.Run(() => Run(mind), CancellationToken.None)).ToArray(), CancellationToken.None);

        // What all of them found out together
        var games = options.Select((_, o) => minds.Sum(m => m.Games[o])).ToArray();
        var sure = options.Select((_, o) => minds.Select(m => m.Sure(o)).FirstOrDefault(s => s != null)).ToArray();
        var worth = options.Select((_, o) => sure[o]?.Worth ?? (games[o] == 0 ? 0 : minds.Sum(m => m.Sums[o]) / games[o])).ToArray();
        // (one that was hardly tried may only have been lucky, and still it is better than a loss that is sure; a win soon is
        // better than one late, a loss late better than one soon)
        var order = Enumerable.Range(0, options.Count).OrderBy(_ => random.Next())
            .OrderByDescending(o => sure[o] is { Worth: <= 0 } ? -2 : sure[o] != null ? worth[o] : games[o] == 0 ? -1 : worth[o] - 0.5 / Math.Sqrt(games[o]))
            .ThenBy(o => sure[o] is { } s ? s.Worth >= 1 ? s.Moves : -s.Moves : 0).ToList();
        var best = order[0];
        if (sure[best] is { Worth: <= 0 and >= 0 } lost)
        {
            var same = order.TakeWhile(o => sure[o] == lost).ToList();
            if (same.Count is > 1 and <= 20) best = same.MaxBy(minds[0].Hope);
        }

        return new Thought(options[best], options.Select((o, i) => (o, worth[i], games[i])).ToList(), games.Sum());
    }

    /// <summary>How the game ends for certain: what it is worth to each seat, and after how many moves.</summary>
    private sealed record Outcome(double[] Worth, int Moves);

    /// <summary>An answer in a position.</summary>
    private sealed class Reply
    {
        public required BotIntention Does;
        public required long Key;
        public int Games;
        public double Sum;
        public Position? Next;

        /// <summary>What it brings each seat for certain (null: not known).</summary>
        public Outcome? Sure;

        /// <summary>The rules drew something by chance after it (a die): it doesn't always lead to the same position.</summary>
        public bool Chance;
    }

    /// <summary>A position soon after the bot's move, and what the player whose turn it is may answer.</summary>
    private sealed class Position
    {
        public int Seat = -1;
        public int Games;
        public double Sum;
        public Outcome? Sure;
        public List<Reply> Replies = new();

        /// <summary>All that may be answered is in <see cref="Replies"/> (not only what came up by chance).</summary>
        public bool Open;

        /// <summary><see cref="Open"/>, and nothing was left out because there is too much of it.</summary>
        public bool Whole;
    }

    /// <summary>Counts what is drawn by chance, so the thinking knows where the same move may lead somewhere else.</summary>
    private sealed class Chance : Random
    {
        private readonly Random _random;
        public Chance(Random random) => _random = random;
        public int Drawn { get; set; }

        private Random Draw()
        {
            Drawn++;
            return _random;
        }

        public override int Next() => Draw().Next();
        public override int Next(int max) => Draw().Next(max);
        public override int Next(int min, int max) => Draw().Next(min, max);
        public override long NextInt64() => Draw().NextInt64();
        public override long NextInt64(long max) => Draw().NextInt64(max);
        public override long NextInt64(long min, long max) => Draw().NextInt64(min, max);
        public override double NextDouble() => Draw().NextDouble();
        public override float NextSingle() => Draw().NextSingle();
        public override void NextBytes(byte[] buffer) => Draw().NextBytes(buffer);
        public override void NextBytes(Span<byte> buffer) => Draw().NextBytes(buffer);
        protected override double Sample() => Draw().NextDouble();
    }

    /// <summary>One line of thought, with its own pretend room: several may run beside each other.</summary>
    private sealed class Mind
    {
        private readonly PretendGame _game;
        private readonly GameState _table;
        private readonly Guess _guess;
        private readonly Chance _chance;
        private readonly Judge _judge;
        private readonly int _seat;
        private readonly int _me;
        private readonly List<SeatOption> _options;
        private readonly long[] _keys;
        private readonly Experience _experience = new();
        private readonly Position?[] _after;
        private readonly Outcome?[] _sure;
        private readonly List<(Position At, Reply Reply)> _path = new();
        private readonly double[] _worth;
        private readonly double[] _sum;

        private int _drawn = Drawn;
        private int _timed;
        private long _drawing, _doing;

        public double[] Sums { get; }
        public int[] Games { get; }
        public long Moves => _game.Moves;

        public Mind(Room room, GameState now, int seat, Judge judge, List<SeatOption> options, Random random, bool byClock)
        {
            _timed = byClock ? 0 : Timed;
            _game = new PretendGame(room, random);
            now.Restore(_game.Room);
            // (nothing to guess: every deal of the cards it doesn't know looks the same, so one is enough)
            _guess = Guess.Deal(_game.Room, seat, now.Memory, random);
            _table = GameState.Capture(_game.Room);
            _chance = new Chance(random);
            (_judge, _seat, _options) = (judge, seat, options);
            _me = _game.Seats.ToList().IndexOf(seat);
            _keys = options.Select(o => o.Intention is { } does ? Experience.KeyOf(seat, does) : 0).ToArray();
            _after = new Position?[options.Count];
            _sure = new Outcome?[options.Count];
            Sums = new double[options.Count];
            Games = new int[options.Count];
            _worth = new double[_game.Seats.Count];
            _sum = new double[_game.Seats.Count];
        }

        /// <summary>What an option brings for certain, and after how many moves (null: not known).</summary>
        public (double Worth, int Moves)? Sure(int option) => _sure[option] is { } sure ? (sure.Worth[_me], sure.Moves) : null;

        /// <summary>One thing wins for certain, or all but one are known.</summary>
        public bool Decided { get; private set; }

        /// <summary>One pretend game: the option worth trying most, then the answers as far as they are known, then random moves.</summary>
        public void Play(int length, CancellationToken stop)
        {
            var o = NextOption();
            var room = _game.Room;
            _table.Restore(room);
            room.Random = _chance;
            _chance.Drawn = 0;
            Games[o]++;
            if (!_game.Try(_seat, _options[o], _guess))
            {
                _sure[o] = new Outcome(Enumerable.Repeat(-1.0, _game.Seats.Count).ToArray(), 0); // (it can't be done after all)
                Settle();
                return;
            }

            var at = _chance.Drawn > 0 ? null : _after[o] ??= new Position();
            var tree = at != null; // every move so far is one of the tree
            var fresh = 0;
            var last = _seat;
            var before = _keys[o];
            _experience.Begin();
            if (_options[o].Intention is { } first) _experience.Note(_seat, 0, before, first);
            var (looks, next) = (0, _game.Seats.Count);
            Array.Clear(_sum);
            _path.Clear();
            for (var moves = 1; moves <= length && !room.Ended && !stop.IsCancellationRequested; moves++)
            {
                if (room.RuleService.GoesOnByItself)
                {
                    // A short timer may end before anybody answers, or not: nothing from here on is certain
                    (at, tree) = (null, false);
                    if (room.RuleService.ShortTimerIsFirst() && room.RuleService.EndNextTimer()) continue;
                }

                if (at is { Open: false } && at.Games >= Enough) OpenUp(at, last);
                BotIntention does;
                long key;
                var alone = false;
                var began = Stopwatch.GetTimestamp();
                Reply? reply = null;
                if (at is { Open: true })
                {
                    reply = Best(at, before);
                    (last, does, key) = (at.Seat, reply.Does, reply.Key);
                }
                else if (Draw(last, before) is var (who, what))
                {
                    alone = _timed < Timed;
                    (last, does) = (who, what);
                    key = Experience.KeyOf(last, does);
                    if (at != null)
                    {
                        at.Seat = who;
                        if ((reply = at.Replies.Find(r => r.Key == key)) == null) at.Replies.Add(reply = new Reply { Does = does, Key = key });
                    }
                }
                else
                {
                    // Nobody can do anything until a timer ends
                    if (!room.RuleService.EndNextTimer()) break;
                    (at, tree) = (null, false);
                    continue;
                }

                _experience.Note(last, before, key, does);
                before = key;
                _chance.Drawn = 0;
                var found = Stopwatch.GetTimestamp();
                _game.Do(last, does);
                if (alone)
                {
                    _drawing += found - began;
                    _doing += Stopwatch.GetTimestamp() - found;
                    if (++_timed == Timed && _drawing > 2 * _doing) _drawn = 1;
                }

                if (reply == null) tree = false;
                else
                {
                    _path.Add((at!, reply));
                    reply.Chance |= _chance.Drawn > 0;
                    if (reply.Chance) at = null;
                    else if (reply.Next == null && fresh++ >= 2) at = null; // (remembered a little further than is known: a win there is noticed)
                    else at = reply.Next ??= new Position();
                }

                if (moves < next || !_judge.Knows || room.Ended) continue; // (a timer's end may have been the very one)
                Look();
                looks++;
                next *= 2;
            }

            Look();
            looks++;
            var ended = room.Ended && _game.Seats.All(s => room.Won.WorthTo(s) != null);
            for (var s = 0; s < _sum.Length; s++) _sum[s] = ended ? _worth[s] : _sum[s] / looks;
            _experience.End(seat => _sum[IndexOf(seat)]);
            Remember(o, ended && tree ? new Outcome((double[])_worth.Clone(), 0) : null);
        }

        /// <summary>Whose turn it is where nothing is worked out yet, and what that player does.</summary>
        private (int Seat, BotIntention Does)? Draw(int last, long before)
        {
            using var look = Expressions.Expression.Look(); // (nothing changes in between: what the formulas need is worked out once)
            return _game.Next(last) is var (seat, drawn) ? (seat, _experience.Choose(_game.Room, seat, before, drawn, _drawn)) : null;
        }

        private void Look()
        {
            _judge.Of(_game.Room, _game.Seats, _worth);
            for (var s = 0; s < _sum.Length; s++) _sum[s] += _worth[s];
        }

        /// <param name="sure">How the game ends for certain after the last answer, by seat (null: chance or random moves had a part in it).</param>
        private void Remember(int option, Outcome? sure)
        {
            var worth = _sum;
            for (var i = _path.Count - 1; i >= 0; i--)
            {
                var (at, reply) = _path[i];
                var who = IndexOf(at.Seat);
                if (reply.Chance) sure = null;
                if (sure != null) (reply.Sure, worth) = (sure = sure with { Moves = sure.Moves + 1 }, sure.Worth);
                reply.Games++;
                reply.Sum += worth[who];
                at.Games++;
                at.Sum += worth[who];
                if (sure == null) continue;
                // The player takes a win that is sure; without one, all of it must be known to know the best of it
                if (sure.Worth[who] >= 1) at.Sure = sure;
                else if (at.Open && at.Whole && at.Replies.TrueForAll(r => r.Sure != null)) at.Sure = at.Replies.MaxBy(r => (r.Sure!.Worth[who], r.Sure.Moves))!.Sure;
                sure = at.Sure;
                if (sure != null) worth = sure.Worth;
            }

            Sums[option] += worth[_me];
            if (sure == null) return;
            _sure[option] = sure;
            Settle();
        }

        private void Settle()
        {
            var open = _sure.Count(s => s == null);
            Decided = open == 0 || _sure.Any(s => s?.Worth[_me] >= 1) || open == 1 && _sure.All(s => s == null || s.Worth[_me] <= 0);
        }

        private int IndexOf(int seat)
        {
            for (var i = 0; i < _game.Seats.Count; i++) if (_game.Seats[i] == seat) return i;
            return 0;
        }

        private int NextOption()
        {
            var (best, most, all) = (0, double.MinValue, Games.Sum());
            var usual = all == 0 ? 0.5 : Sums.Sum() / all;
            var log = Math.Log(all + 2);
            for (var o = 0; o < _options.Count; o++)
            {
                if (_sure[o] != null) continue;
                var worth = Worth(Sums[o], Games[o], usual, log, _experience.Went(0, _keys[o]));
                if (worth > most) (best, most) = (o, worth);
            }

            return best;
        }

        /// <param name="went">How the same move went in other positions (null: it never came up).</param>
        private double Worth(double sum, int games, double usual, double log, double? went)
        {
            var mean = went is { } known ? (sum + usual + Elsewhere * known) / (games + 1 + Elsewhere) : (sum + usual) / (games + 1); // (one that was never tried counts as the usual one)
            return mean + Curious * Math.Sqrt(log / (games + 1)) + _chance.NextDouble() * 1e-6;
        }

        /// <summary>
        /// The part of the others' answers that don't win at once after this option: when all is lost, what a careless rival
        /// could still miss.
        /// </summary>
        public double Hope(int option)
        {
            var room = _game.Room;
            BotIntention[]? answers = null;
            var (who, missed) = (0, 0);
            for (var i = 0; answers == null || i < answers.Length; i++)
            {
                _table.Restore(room);
                room.Random = _chance;
                if (!_game.Try(_seat, _options[option], _guess) || room.Ended) return 0;
                if (answers == null)
                {
                    if (_game.Next(_seat) is not var (seat, _)) return 0;
                    (who, answers) = (seat, SeatOptions.Of(room, seat, _chance).Select(o => o.Intention).OfType<BotIntention>().ToArray());
                    if (answers.Length == 0) return 0;
                }

                _game.Do(who, answers[i]);
                if (!room.Ended || room.Won.WorthTo(who) is not >= 1) missed++;
            }

            return (double)missed / answers.Length;
        }

        private Reply Best(Position at, long before)
        {
            var (best, most, who) = (at.Replies[0], double.MinValue, IndexOf(at.Seat));
            var (usual, log) = (at.Sum / Math.Max(1, at.Games), Math.Log(at.Games + 1));
            foreach (var reply in at.Replies)
            {
                if (reply.Sure is { } sure && sure.Worth[who] >= 1) return reply;
                var worth = reply.Sure != null ? reply.Sure.Worth[who] : Worth(reply.Sum, reply.Games, usual, log, _experience.Went(before, reply.Key));
                if (worth > most) (best, most) = (reply, worth);
            }

            return best;
        }

        /// <summary>Finds everything the player whose turn it is may answer here.</summary>
        private void OpenUp(Position at, int last)
        {
            if (_game.Next(last) is not var (who, _)) return;
            var all = SeatOptions.Of(_game.Room, who, _chance, out var whole);
            var replies = new List<Reply>();
            foreach (var option in all)
            {
                if (option.Intention is not { } does) whole = false;
                else
                {
                    var key = Experience.KeyOf(who, does);
                    replies.Add(at.Replies.Find(r => r.Key == key) ?? new Reply { Does = does, Key = key });
                }
            }

            if (replies.Count == 0) return;
            (at.Seat, at.Replies, at.Open, at.Whole) = (who, replies, true, whole);
        }
    }
}

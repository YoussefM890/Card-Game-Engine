using System.Diagnostics;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: how good a position is for a seat, from 0 (lost) to 1 (won), when a pretend game stops before its end. In
/// this order: who won, when it did end; the game's own formula of what counts, against the other seats'; else what
/// practice taught. Practice: some quick random games are played, and every number, yes/no and hand size a player or
/// side has is compared with who won in the end (a logistic model on "mine less the others'"). So a bot finds out by
/// itself that points are bad in Hearts and good in Spades, and that few cards in hand are good in Crazy Eights.
/// When the maker wrote several lines of what counts, practice weighs those lines and the cards in hand, nothing else.
/// </summary>
public sealed class Judge
{
    /// <summary>
    /// One thing every player has a number of: a variable of theirs or their side's, the cards only they see, or a line
    /// of what counts (a formula; <paramref name="Shared"/>: one number for everybody, it doesn't say me).
    /// </summary>
    private sealed record Feature(string Name, VariableDefinition? Def, string? Line = null, bool Shared = false);

    private const string InHand = "cards in hand";

    private readonly List<Feature> _features;
    private double[] _weights = Array.Empty<double>();
    private double[] _scale = Array.Empty<double>();
    /// <summary>Where a number that is everybody's usually stands (0 for the others: they are compared with the rivals').</summary>
    private double[] _middle = Array.Empty<double>();
    private double _start;
    /// <summary>Lines that gave a number at least once, and what was wrong the first time one didn't.</summary>
    private readonly bool[] _worked;
    private readonly string?[] _wrong;

    private Judge(List<Feature> features, string? counts)
    {
        (_features, Counts, Knows) = (features, counts, counts != null);
        (_worked, _wrong) = (new bool[features.Count], new string?[features.Count]);
        _shared = counts != null && IsShared(counts);
    }

    /// <summary>The one line of what counts, followed exactly (null: nothing said, or several lines: see <see cref="Findings"/>).</summary>
    public string? Counts { get; }

    /// <summary>What practice found about the maker's several lines (null: the game has one line or none).</summary>
    public WhatCountsFindings? Findings { get; private set; }

    /// <summary>The maker says what counts, and it can be used: one line, or several that practice could weigh.</summary>
    public bool ByWhatCounts => Counts != null || Findings != null && Knows;

    /// <summary>Practice taught something: positions can be judged (or the maker said what counts).</summary>
    public bool Knows { get; private set; }

    /// <summary>Why the maker's formula could not be worked out when it was tried (null: it works), to tell the host.</summary>
    public string? CountsProblem { get; private set; }

    /// <summary>It did practise (whatever came out of it); false: it had no game to practise with, or that went wrong.</summary>
    public bool Practised { get; private set; }

    /// <summary>
    /// Practice games ended, but none said who won, and the maker doesn't say what counts either (a game from before
    /// v0.58): thinking ahead can't tell one thing from another.
    /// </summary>
    public bool NothingToGoBy { get; private set; }

    /// <summary>Practice games that ended, and how many moves one took.</summary>
    public int Games { get; private set; }

    public double AverageMoves { get; private set; }

    /// <summary>Moves of pretend games played in a millisecond while practising (0: not known).</summary>
    public double Speed { get; private set; }

    /// <summary>Most of the time several seats could act at once: a game without turns.</summary>
    public bool NoTurns { get; private set; }

    /// <summary>What practice found, most telling first ("Score -1.8"), for the lab and the tests.</summary>
    public string Learned => string.Join(", ", _features.Select((f, i) => (f.Name, W: i < _weights.Length ? _weights[i] : 0))
        .Where(x => Math.Abs(x.W) > 0.05).OrderByDescending(x => Math.Abs(x.W)).Select(x => $"{x.Name} {x.W:0.0}"));

    /// <summary>
    /// What counts is one number for everybody (it doesn't say me): a game everyone plays together. It is then compared
    /// with how the table usually stands, not with the other seats.
    /// </summary>
    public static bool IsShared(string counts) => !System.Text.RegularExpressions.Regex.IsMatch(counts, @"(?<![\p{L}\p{N}_.])me(?![\p{L}\p{N}_])",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private readonly bool _shared;

    /// <summary>What counts, as practice usually saw it: the middle and how far it goes from there (a shared one only).</summary>
    private (double Middle, double Spread) _usual = (0, 10);

    /// <summary>What the position is worth to a seat.</summary>
    public double Of(Room room, int seat)
    {
        if (room.Ended && room.Won.WorthTo(seat) is { } worth) return worth;
        if (!Knows) return 0.5;
        if (Counts != null) return ByFormula(room, seat);
        var values = Read(room);
        return ByPractice(values, IndexOf(room, seat), Rivals(room, seat));
    }

    /// <summary>What the position is worth to each of these seats.</summary>
    public void Of(Room room, IReadOnlyList<int> seats, double[] worth)
    {
        double[][]? values = null;
        for (var i = 0; i < seats.Count; i++)
            worth[i] = room.Ended && room.Won.WorthTo(seats[i]) is { } end ? end
                : !Knows ? 0.5
                : Counts != null ? ByFormula(room, seats[i])
                : ByPractice(values ??= Read(room), IndexOf(room, seats[i]), Rivals(room, seats[i]));
    }

    private static int IndexOf(Room room, int seat) => room.Players.FindIndex(p => p.Id == seat);

    /// <summary>The seats playing against a seat: those of the other sides (everyone else when each plays alone).</summary>
    private static List<int> Rivals(Room room, int seat)
    {
        var team = room.GetTeamOf(seat);
        var rivals = Enumerable.Range(0, room.Players.Count).Where(i => room.Players[i].Id != seat && room.Players[i].TeamId != team).ToList();
        return rivals.Count > 0 ? rivals : Enumerable.Range(0, room.Players.Count).Where(i => room.Players[i].Id != seat).ToList();
    }

    // ---------------------------------------------------------------- the maker's formula

    /// <summary>What counts, worked out for one player (null: the formula doesn't work, see <see cref="CountsProblem"/>).</summary>
    private double? Count(Room room, int player)
    {
        try
        {
            return Expression.Evaluate(Counts!, new ExpressionContext(room, GameSnapshot.LiveOf(room), player)).AsNumber();
        }
        catch (ExpressionException e)
        {
            CountsProblem ??= e.Message;
            return null;
        }
    }

    /// <summary>A seat's number and those of the seats it plays against (none when the number is everybody's).</summary>
    private (double Mine, List<double> Others)? Numbers(Room room, int seat)
    {
        if (Count(room, seat) is not { } mine) return null;
        return (mine, _shared
            ? new()
            : Rivals(room, seat).Select(i => Count(room, room.Players[i].Id)).OfType<double>().ToList());
    }

    /// <summary>Ahead of the best rival counts most, ahead of the average a little.</summary>
    private static double Ahead(double mine, List<double> others) =>
        others.Count == 0 ? mine : 0.7 * (mine - others.Max()) + 0.3 * (mine - others.Average());

    /// <summary>
    /// How a seat stands by the maker's formula, as a plain number to compare two positions of one game with: the higher
    /// the better. Null: the game doesn't say what counts, or the formula doesn't work.
    /// </summary>
    public double? Stands(Room room, int seat)
    {
        if (Counts != null) return Numbers(room, seat) is var (mine, others) ? Ahead(mine, others) : null;
        return Findings != null && Knows ? Sum(Read(room), IndexOf(room, seat), Rivals(room, seat)) : null;
    }

    private double ByFormula(Room room, int seat)
    {
        if (Numbers(room, seat) is not var (mine, others)) return 0.5;
        if (others.Count == 0) return 1 / (1 + Math.Exp(-(mine - _usual.Middle) / _usual.Spread));
        // (measured against how big the numbers are)
        var size = Math.Max(1, others.Append(mine).Average(Math.Abs));
        return 1 / (1 + Math.Exp(-3 * Ahead(mine, others) / size));
    }

    // ---------------------------------------------------------------- practice

    private double ByPractice(double[][] values, int seat, List<int> rivals) => 1 / (1 + Math.Exp(-Sum(values, seat, rivals)));

    private double Sum(double[][] values, int seat, List<int> rivals)
    {
        var sum = _start;
        for (var f = 0; f < _features.Count; f++)
            if (_weights[f] != 0) sum += _weights[f] * Mine(f, values[f], seat, rivals) / _scale[f];
        return sum;
    }

    /// <summary>A seat's number of a feature less the others'; one that is everybody's less how it usually stands.</summary>
    private double Mine(int feature, double[] of, int seat, List<int> rivals)
    {
        // (a line that can't be worked out in this position says nothing about it)
        if (_features[feature].Line != null && (double.IsNaN(of[seat]) || rivals.Any(r => double.IsNaN(of[r])))) return 0;
        if (_features[feature].Shared) return of[seat] - _middle[feature];
        double others = 0;
        foreach (var r in rivals) others += of[r];
        return of[seat] - (rivals.Count == 0 ? 0 : others / rivals.Count);
    }

    /// <summary>Every feature's number, seat by seat.</summary>
    private double[][] Read(Room room)
    {
        var values = new double[_features.Count][];
        for (var f = 0; f < _features.Count; f++)
        {
            var row = values[f] = new double[room.Players.Count];
            if (_features[f].Line is { } line)
            {
                for (var p = 0; p < row.Length; p++) row[p] = p > 0 && _features[f].Shared ? row[0] : LineOf(f, line, room, room.Players[p].Id);
                continue;
            }

            if (_features[f].Def is { } def)
            {
                for (var p = 0; p < row.Length; p++)
                {
                    var player = room.Players[p];
                    var stored = room.VariableValues.Get(def.Id, def.Scope == VariableScopeEnum.Team ? player.TeamId ?? 0 : player.Id);
                    row[p] = def.Type == VariableTypeEnum.Boolean ? stored == "true" ? 1 : 0 : double.TryParse(stored, out var n) ? n : 0;
                }

                continue;
            }

            foreach (var cell in room.Grid)
                if (cell.Cards.Count > 0 && room.HandOf(cell) is { } owner && IndexOf(room, owner) is >= 0 and var at)
                    row[at] += cell.Cards.Count;
        }

        return values;
    }

    private double LineOf(int feature, string line, Room room, int player)
    {
        try
        {
            var value = Expression.Evaluate(line, new ExpressionContext(room, GameSnapshot.LiveOf(room), player)).AsNumber();
            _worked[feature] = true;
            return value;
        }
        catch (ExpressionException e)
        {
            _wrong[feature] ??= e.Message;
            return double.NaN;
        }
    }

    /// <summary>Practice games played to weigh several lines, and how few that ended are too few to say anything.</summary>
    private const int LineGames = 150, FewGames = 8;

    /// <summary>Simulate's practice ends after this many moves (Crazy Eights: about 60 games, a game of Rummy 51: most of it).</summary>
    private const int PracticeMoves = 40_000;

    /// <summary>
    /// What a bot knows of a game before it thinks: the maker's formula or, without one, what practice games teach.
    /// Takes at most <paramref name="time"/>, on one thread. The room is only read (its opening is shared, not changed).
    /// </summary>
    /// <param name="lines">What counts, as the maker says: one line is followed exactly; practice finds how much each of
    /// several counts, always in the same number of games, so the builder shows what the bots in a room go by.</param>
    /// <param name="games">This many practice games, fewer only when they are long: counted in moves, not by the clock
    /// (Simulate: the same seed gives the same games, also on a busy computer).</param>
    public static Judge Practise(Room room, GameState? opening, IReadOnlyList<string>? lines, TimeSpan time, Random random, CancellationToken stop, int? games = null)
    {
        lines ??= Array.Empty<string>();
        var counts = lines.Count == 1 ? lines[0].Trim() : null;
        var several = lines.Count > 1;
        if (several) games = LineGames;
        var features = room.Variables
            .Where(v => v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team && v.Type is VariableTypeEnum.Number or VariableTypeEnum.Boolean)
            .Where(v => v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team)
            .Select(v => new Feature(v.Name, v)).Take(24).Append(new Feature(InHand, null)).ToList();
        // (the cards in hand count beside the lines too: bots that forget them play worse than bots with nothing written)
        if (several) features = lines.Select(l => new Feature(l.Trim(), null, l.Trim(), IsShared(l))).Append(new Feature(InHand, null)).ToList();
        var judge = new Judge(features, counts);
        if (opening == null) return judge;

        using var hush = QuietConsole.Hush();
        var game = new PretendGame(room, random);
        var watch = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(3 * time); // (a game so slow that few games ended in the time gets some more)
        var rows = new List<(double[][] Values, double[] Worth, int Game)>();
        var usual = new List<double>();
        int atOnce = 0, looked = 0, played = 0, silent = 0;
        long moves = 0;
        // With the maker's formula a few games are enough: only whether the game has turns is still to find out
        var most = counts == null ? games ?? 150 : 3;
        bool Enough() => games != null ? game.Moves > PracticeMoves : watch.Elapsed >= time;
        for (var n = 0; n < most && !limit.IsCancellationRequested && (!Enough() || judge.Games < 8); n++)
        {
            game.Start(opening);
            played++;
            var kept = new List<double[][]>();
            var every = 1;
            var made = game.Play(-1, 30_000, limit.Token, move =>
            {
                // About ten looks a game, spread over it whatever its length
                if (move % every != 0) return;
                kept.Add(judge.Read(game.Room));
                if (counts != null && looked < 40 && judge.Stands(game.Room, game.Seats[0]) is { } stands) usual.Add(stands); // does it work?
                if (looked < 200)
                {
                    looked++;
                    if (game.Seats.Count(s => SeatOptions.Quick(game.Room, s) != null) > 1) atOnce++;
                }

                if (kept.Count < 20) return;
                kept = kept.Where((_, i) => i % 2 == 1).ToList();
                every *= 2;
            });
            if (game.Room.Ended && game.Room.Won.Kind == WhoWonEnum.NotSaid) silent++;
            if (!game.Room.Ended || game.Room.Won.Kind == WhoWonEnum.NotSaid) continue;
            judge.Games++;
            moves += made;
            kept.Add(judge.Read(game.Room));
            var worth = game.Seats.Select(s => game.Room.Won.WorthTo(s) ?? 0.5).ToArray();
            rows.AddRange(kept.Select(values => (values, worth, judge.Games)));
        }

        judge.Speed = game.Moves / Math.Max(1, watch.Elapsed.TotalMilliseconds);
        judge.NoTurns = looked >= 5 && atOnce > 0.6 * looked;
        judge.AverageMoves = judge.Games == 0 ? 0 : (double)moves / judge.Games;
        if (judge._shared && usual.Count > 4)
        {
            var middle = usual.Average();
            judge._usual = (middle, Math.Max(1e-3, 2 * Math.Sqrt(usual.Average(v => (v - middle) * (v - middle)))));
        }

        if (several) judge.Weigh(game.Room, rows, played, silent);
        else if (counts == null && judge.Games >= 4) judge.Learn(game.Room, rows);
        judge.Practised = true;
        judge.NothingToGoBy = !judge.Knows && judge.Games == 0 && silent > 0;
        return judge;
    }

    /// <summary>
    /// How much each of the maker's lines counts, and honestly when practice can't tell: a line is only said to help
    /// when it still does with any tenth of the games left out. A line it isn't sure of keeps the little it seems to
    /// count, for the bots as in the bar that is shown, and is told as not sure.
    /// </summary>
    private void Weigh(Room room, List<(double[][] Values, double[] Worth, int Game)> rows, int played, int silent)
    {
        CountsProblem = _features.Select((f, i) => _worked[i] || _wrong[i] == null ? null : $"{f.Line}: {_wrong[i]}").FirstOrDefault(p => p != null);
        var worths = rows.SelectMany(r => r.Worth).ToList();
        var found = new LineEffect[_features.Count];
        string? problem = null;
        if (Games < FewGames)
            problem = silent > Games
                ? $"None of the {silent} practice games said who won. Fill in \"Who won?\" on the game's End Game steps."
                : $"Only {Games} of {played} practice games came to an end. That is too few.";
        else if (worths.Max() - worths.Min() < 1e-9)
            problem = (worths[0] <= 0 ? $"Nobody won any of the {Games} practice games" : worths[0] >= 1 ? $"Everyone won all {Games} practice games"
                : $"All {Games} practice games ended in a draw") + ".";
        else
        {
            found = Effects(room, rows);
            if (!found.Any(e => e.Sure)) problem = $"In {Games} practice games nothing in these lines told the winners from the others.";
        }

        var most = found.Max(e => Math.Abs(e.Weight));
        var says = _features.Select((f, i) =>
        {
            var line = f.Line ?? f.Name;
            if (!_worked[i] && _wrong[i] is { } wrong) return new LineFinding(line, "broken", 0, $"This line doesn't work, so it is left out: {wrong}");
            if (problem != null) return new LineFinding(line, "unclear", 0, "");
            var share = Math.Round(Math.Abs(found[i].Weight) / most, 2);
            var better = $"{(found[i].Weight > 0 ? "More" : "Less")} is better";
            return found[i] switch
            {
                { Sure: true } => new LineFinding(line, found[i].Weight > 0 ? "more" : "less", share, $"{better}, counts {(share >= 0.5 ? "a lot" : "some")}"),
                { Small: true } => new LineFinding(line, "none", share, "Makes almost no difference"),
                _ => new LineFinding(line, "unclear", share, "Not sure: practice games don't agree"),
            };
        }).ToList();
        // The hand is told only when it counts by itself: some games have no hands, in others a line says it already
        var hand = problem == null && double.IsFinite(_scale[^1]) ? says[^1] : null;
        Findings = new WhatCountsFindings(Games, problem, says.Take(says.Count - 1).ToList(), hand);
        Knows = problem == null;
    }

    /// <summary>What every feature weighs, one usual difference and one unit of it (for the lab).</summary>
    public string Weights => string.Join(", ", _features.Select((f, i) => i < _weights.Length ? $"{f.Name} {_weights[i]:0.00} ({_weights[i] / _scale[i]:0.0000} each)" : f.Name)) + $" start {_start:0.00}";

    /// <summary>Each line's weight and how far it may be off, for the lab.</summary>
    public List<string> Margins { get; } = new();

    /// <param name="Sure">It helps or harms, whichever games are left out.</param>
    /// <param name="Small">It can't be more than a little, whichever way.</param>
    private readonly record struct LineEffect(double Weight, bool Sure, bool Small);

    /// <summary>A weight below this hardly moves who wins: with a usual difference in it, 50% becomes 52%.</summary>
    private const double Hardly = 0.08;

    private LineEffect[] Effects(Room room, List<(double[][] Values, double[] Worth, int Game)> rows)
    {
        const int parts = 10;
        var (x, y, game) = Table(room, rows);
        var all = Fit(x, y);
        var without = Enumerable.Range(0, parts).Select(part =>
        {
            var kept = Enumerable.Range(0, x.Count).Where(i => game[i] % parts != part).ToList();
            return Fit(kept.Select(i => x[i]).ToList(), kept.Select(i => y[i]).ToList()).Weights;
        }).ToList();
        var found = new LineEffect[_features.Count];
        // "Almost no difference" is only said when it can't be more than a quarter of what counts most
        var small = Math.Max(2 * Hardly, all.Weights.Max(Math.Abs) / 4);
        for (var f = 0; f < _features.Count; f++)
        {
            var mean = without.Average(w => w[f]);
            var error = Math.Sqrt((parts - 1.0) / parts * without.Sum(w => (w[f] - mean) * (w[f] - mean)));
            var weight = Math.Abs(all.Weights[f]);
            found[f] = new LineEffect(all.Weights[f], weight > Math.Max(Hardly, 2.2 * error), weight + 2.2 * error <= small);
            Margins.Add($"{all.Weights[f]:0.00}+-{2.2 * error:0.00}");
        }

        (_weights, _start) = all;
        return found;
    }

    /// <summary>Fits the weights: which numbers, compared with the rivals', went with winning.</summary>
    private void Learn(Room room, List<(double[][] Values, double[] Worth, int Game)> rows)
    {
        var (x, y, _) = Table(room, rows);
        (_weights, _start) = Fit(x, y);
        var mean = Math.Clamp(y.Average(), 0.01, 0.99);

        // Worth something only when it tells winners better than knowing nothing does
        double with = 0, without = 0;
        for (var i = 0; i < x.Count; i++)
        {
            var sum = _start;
            for (var f = 0; f < _features.Count; f++) sum += _weights[f] * x[i][f];
            var p = Math.Clamp(1 / (1 + Math.Exp(-sum)), 1e-6, 1 - 1e-6);
            with -= y[i] * Math.Log(p) + (1 - y[i]) * Math.Log(1 - p);
            without -= y[i] * Math.Log(mean) + (1 - y[i]) * Math.Log(1 - mean);
        }

        Sharpness = without <= 0 ? 0 : 1 - with / without;
        Knows = Sharpness > 0.02;
    }

    /// <summary>What was seen, one row a seat: its features in their usual size, what the end was worth to it, and the game.</summary>
    private (List<double[]> X, List<double> Y, List<int> Game) Table(Room room, List<(double[][] Values, double[] Worth, int Game)> rows)
    {
        _middle = _features.Select((feature, f) =>
            feature.Shared ? rows.Select(r => r.Values[f][0]).Where(v => !double.IsNaN(v)).DefaultIfEmpty(0).Average() : 0).ToArray();
        var rivals = room.Players.Select(p => Rivals(room, p.Id)).ToList();
        var x = new List<double[]>();
        var y = new List<double>();
        var game = new List<int>();
        foreach (var (values, worth, number) in rows)
            for (var seat = 0; seat < room.Players.Count; seat++)
            {
                x.Add(_features.Select((_, f) => Mine(f, values[f], seat, rivals[seat])).ToArray());
                y.Add(worth[seat]);
                game.Add(number);
            }

        var count = _features.Count;
        _scale = Enumerable.Range(0, count).Select(f => Math.Max(1e-9, Math.Sqrt(x.Average(r => r[f] * r[f])))).ToArray();
        for (var f = 0; f < count; f++) if (_scale[f] < 1e-6) _scale[f] = double.PositiveInfinity; // never differs: says nothing
        if (_features.Any(f => f.Line != null) && Enumerable.Range(0, count - 1).Any(f => Same(x, f, count - 1))) _scale[^1] = double.PositiveInfinity;
        foreach (var row in x) for (var f = 0; f < count; f++) row[f] /= _scale[f];
        return (x, y, game);
    }

    /// <summary>Two columns say the same, the one going up (or down) whenever the other does: a line already says the cards in hand.</summary>
    private static bool Same(List<double[]> x, int a, int b)
    {
        double both = 0, first = 0, second = 0;
        foreach (var row in x) (both, first, second) = (both + row[a] * row[b], first + row[a] * row[a], second + row[b] * row[b]);
        return first > 0 && second > 0 && both * both > 0.98 * first * second;
    }

    private static (double[] Weights, double Start) Fit(List<double[]> x, List<double> y)
    {
        var count = x[0].Length;
        var weights = new double[count];
        var mean = Math.Clamp(y.Average(), 0.01, 0.99);
        var start = Math.Log(mean / (1 - mean));
        const double pull = 0.01; // towards 0: a number that only went with winning by chance stays small
        for (var round = 0; round < 300; round++)
        {
            var step = new double[count];
            double startStep = 0;
            for (var i = 0; i < x.Count; i++)
            {
                var sum = start;
                for (var f = 0; f < count; f++) sum += weights[f] * x[i][f];
                var miss = y[i] - 1 / (1 + Math.Exp(-sum));
                startStep += miss;
                for (var f = 0; f < count; f++) step[f] += miss * x[i][f];
            }

            start += startStep / x.Count;
            for (var f = 0; f < count; f++) weights[f] += step[f] / x.Count - pull * weights[f];
        }

        return (weights, start);
    }

    /// <summary>How much better than nothing practice tells who will win: 0 not at all, 1 always.</summary>
    public double Sharpness { get; private set; }
}

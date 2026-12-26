namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: what the pretend games of one thought showed, option by option, looked at soon and late. What a move brings
/// soon is clear at once and would drown in the luck of a long pretend game; what it brings late (points counted after
/// the last trick) shows only at the end, and until then all options stand the same. So each look counts as much as it
/// can be trusted: the less luck there is in it the more, but never fully, as only the last one saw everything.
/// The bot finds this out in every thought again; nothing here knows any game.
/// </summary>
public sealed class Looks
{
    /// <summary>Looks at one pretend game at most; the last place is its end.</summary>
    private const int Most = 9;

    /// <summary>How far an early look may be from the truth, in chance to win, however sure it seems.</summary>
    private const double Shortsighted = 0.01;

    private readonly double[][] _sums;
    private readonly int[][] _counts;
    private readonly List<(int Option, double[] Seen)> _guess = new();
    private readonly double[] _spread = new double[Most];
    private readonly int[] _compared = new int[Most];
    private readonly double[] _weights = Enumerable.Repeat(1.0, Most).ToArray();

    public Looks(int options)
    {
        _sums = Enumerable.Range(0, options).Select(_ => new double[Most]).ToArray();
        _counts = Enumerable.Range(0, options).Select(_ => new int[Most]).ToArray();
    }

    /// <summary>Pretend games this option had.</summary>
    public int Games(int option) => _counts[option][Most - 1];

    /// <summary>Where the looks at the next pretend game go (not a number: no look).</summary>
    public double[] Start(int option)
    {
        var seen = new double[Most];
        Array.Fill(seen, double.NaN);
        _guess.Add((option, seen));
        return seen;
    }

    /// <summary>All options were tried on one guess: how far apart they came out is the luck in each look.</summary>
    public void Compare()
    {
        for (var look = 0; look < Most; look++)
        {
            double sum = 0;
            var n = 0;
            foreach (var (option, seen) in _guess)
            {
                if (double.IsNaN(seen[look])) continue;
                _sums[option][look] += seen[look];
                _counts[option][look]++;
                sum += seen[look];
                n++;
            }

            if (n < 2) continue;
            foreach (var (_, seen) in _guess)
                if (!double.IsNaN(seen[look]))
                    _spread[look] += (seen[look] - sum / n) * (seen[look] - sum / n);
            _compared[look] += n - 1;
        }

        _guess.Clear();
    }

    /// <summary>Decides anew how much each look counts, from everything compared so far.</summary>
    public void Weigh()
    {
        for (var look = 0; look < Most; look++)
        {
            var games = _counts.Max(c => c[look]);
            var luck = _compared[look] == 0 ? 0.25 : _spread[look] / _compared[look];
            var doubt = look == Most - 1 ? 0 : Shortsighted * Shortsighted;
            _weights[look] = games == 0 ? 0 : 1 / (luck / games + doubt + 1e-9);
        }
    }

    /// <summary>The chance to win an option gives, all looks together.</summary>
    public double Worth(int option)
    {
        double sum = 0, all = 0;
        for (var look = 0; look < Most; look++)
        {
            if (_counts[option][look] == 0) continue;
            sum += _weights[look] * _sums[option][look] / _counts[option][look];
            all += _weights[look];
        }

        return all == 0 ? 0 : sum / all;
    }
}

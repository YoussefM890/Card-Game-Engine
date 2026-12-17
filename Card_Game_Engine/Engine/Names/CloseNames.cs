namespace Card_Game_Engine.Engine.Names;

/// <summary>
/// "Did you mean" (v0.49): which existing names a written one is close to. One rule for the builder's offer
/// (<see cref="NameGuess"/>) and the checker's missing-name errors, so both always suggest the same names.
///
/// The rule: both names are folded (lower case; spaces, _ - and ' dropped; a final s or es dropped). Equal after
/// folding is the same name written differently. Else the letters may differ by a few, a swap of two letters
/// counting one: up to 1 for a name of 3 to 5 letters, up to 2 for 6 or more (shorter names only by folding, else
/// every two-letter name would be close to every other). An existing name that starts with the written one (3
/// letters or more) is close too: a name typed half-way.
/// </summary>
public static class CloseNames
{
    /// <summary>A name with case, spaces, _ - and ' taken out ("Lead_Suit" and "lead suit" are both "leadsuit").</summary>
    public static string Fold(string name) =>
        new(name.Trim().ToLowerInvariant().Where(c => c is not (' ' or '_' or '-' or '\'')).ToArray());

    /// <summary>The folded name with and without a final s or es (Hand, Hands, Aces and Ace all meet).</summary>
    private static IEnumerable<string> Forms(string folded)
    {
        yield return folded;
        if (folded.Length > 1 && folded.EndsWith('s')) yield return folded[..^1];
        if (folded.Length > 2 && folded.EndsWith("es")) yield return folded[..^2];
    }

    /// <summary>
    /// How far an existing name is from the written one: 0 = the same name written differently, 1 or 2 = letters
    /// apart, 3 = it starts with what was written. Null: not close (or exactly the same name).
    /// </summary>
    public static int? Distance(string written, string existing)
    {
        if (string.Equals(written.Trim(), existing.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        var (a, b) = (Fold(written), Fold(existing));
        if (a.Length == 0 || b.Length == 0) return null;
        if (Forms(a).Intersect(Forms(b)).Any()) return 0;
        if (a.Length < 3) return null;
        var most = a.Length <= 5 ? 1 : 2;
        var letters = Forms(a).SelectMany(x => Forms(b).Select(y => Letters(x, y))).Min();
        if (letters <= most) return letters;
        return b.StartsWith(a, StringComparison.Ordinal) ? 3 : null;
    }

    /// <summary>
    /// The close ones among <paramref name="things"/>, at most <paramref name="most"/>: the preferred ones first
    /// (the kind and type the writing asks for), then the nearest, then the shorter difference in length.
    /// </summary>
    public static List<T> Nearest<T>(string written, IEnumerable<T> things, Func<T, string> name, Func<T, bool>? preferred = null, int most = 3) =>
        things.Select(t => (Thing: t, Distance: Distance(written, name(t))))
            .Where(x => x.Distance != null)
            .OrderBy(x => preferred?.Invoke(x.Thing) == true ? 0 : 1)
            .ThenBy(x => x.Distance)
            .ThenBy(x => Math.Abs(name(x.Thing).Length - written.Length))
            .ThenBy(x => name(x.Thing), StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Thing)
            .Take(most)
            .ToList();

    /// <summary>" Did you mean Score?" (or "Score or Scores", "A, B or C"), or "" when no name is close.</summary>
    public static string DidYouMean(string written, IEnumerable<string> names)
    {
        var close = Nearest(written, names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase), n => n);
        return close.Count switch
        {
            0 => "",
            1 => $" Did you mean {close[0]}?",
            _ => $" Did you mean {string.Join(", ", close.Take(close.Count - 1))} or {close[^1]}?",
        };
    }

    /// <summary>Letters to change, add or take out to make one text the other; two letters swapped count one.</summary>
    private static int Letters(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        for (var j = 1; j <= b.Length; j++)
        {
            var cost = a[i - 1] == b[j - 1] ? 0 : 1;
            d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
        }

        return d[a.Length, b.Length];
    }
}

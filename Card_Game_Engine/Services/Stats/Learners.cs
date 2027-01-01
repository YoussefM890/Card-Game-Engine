namespace Card_Game_Engine.Services.Stats;

/// <summary>v0.63: what the page of the tutorial says of who learns there.</summary>
/// <param name="Chapter">The key of the chapter; its number and title only the page knows.</param>
/// <param name="Step">At which of the <paramref name="Steps"/> of the chapter they are, from 1.</param>
/// <param name="Id">A random number of their browser. It comes with the name and the finished chapters only after the page has told them who sees it.</param>
/// <param name="Finished">The keys of all the chapters they finished.</param>
public sealed record LearnReport(string? Chapter, int Step, int Steps, string? Id = null, string? Name = null, IReadOnlyList<string>? Finished = null);

/// <summary>Somebody who learns with Sam, as their page said last.</summary>
/// <param name="Id">Null: they weren't told yet who sees it, so nothing of it is kept and nobody knows a name.</param>
/// <param name="Finished">Keys with a space between them (there is none in a key).</param>
public sealed record Learner(string? Id, string? Name, string Chapter, int Step, int Steps, string Finished)
{
    private const int LongestKey = 40, MostSteps = 500, MostFinished = 100, MostNames = 10;

    /// <summary>Null: this isn't what our page says.</summary>
    public static Learner? Of(LearnReport report)
    {
        if (!IsKey(report.Chapter) || report.Steps is < 1 or > MostSteps || report.Step < 1 || report.Step > report.Steps) return null;
        if (report.Id == null) return new Learner(null, null, report.Chapter!, report.Step, report.Steps, "");
        if (!Guid.TryParseExact(report.Id, "D", out var id)) return null;
        return new Learner(id.ToString(), RoomsService.NameIn(report.Name), report.Chapter!, report.Step, report.Steps, Together(report.Finished?.Where(IsKey) ?? []));
    }

    /// <summary>What was finished once stays finished, also when another tab or a browser that was emptied doesn't know of it.</summary>
    public static string Both(string before, string now) => Together(Keys(before).Concat(Keys(now)));

    public static string[] Keys(string finished) => finished.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// The other names that were used in this browser, the newest first: people change theirs, and two can share a browser. Only capitals
    /// make no other name.
    /// </summary>
    public static string Earlier(string earlier, string? before, string? now) => now == null || before == null
        ? earlier
        : string.Join('\n', Names(earlier).Prepend(before).Where(name => !Same(name, now)).Distinct(StringComparer.OrdinalIgnoreCase).Take(MostNames));

    public static string[] Names(string earlier) => earlier.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static bool Same(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static string Together(IEnumerable<string> keys) => string.Join(' ', keys.Distinct().Take(MostFinished));

    private static bool IsKey(string? key) => key is { Length: > 0 and <= LongestKey } && key.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}

/// <summary>Somebody who is in a chapter at this moment.</summary>
/// <param name="Id">The same as in <see cref="LearnerRow"/> (null: not kept).</param>
/// <param name="Chapter">Null: their page said nothing yet.</param>
/// <param name="Since">Since when they are in this chapter.</param>
public sealed record LearnsNow(string? Id, string? Name, string? Chapter, int Step, int Steps, long Since);

/// <summary>Somebody who learned with Sam.</summary>
/// <param name="Chapter">The one they were in last, at which step.</param>
/// <param name="Earlier">Other names that were used in the same browser, the newest first.</param>
public sealed record LearnerRow(string Id, string? Name, long First, long Last, string Chapter, int Step, int Steps, IReadOnlyList<string> Finished, IReadOnlyList<string> Earlier);

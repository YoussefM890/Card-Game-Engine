namespace Card_Game_Engine.Services.Stats;

/// <summary>What a page says of an answer of the AI ("Was this helpful?").</summary>
/// <param name="Chat">The random number of the chat.</param>
/// <param name="Answer">The number the page was given with the answer.</param>
/// <param name="Up">Null: the thumb is taken back.</param>
/// <param name="Reasons">Why not (<see cref="AnswerThumbs.Reasons"/>).</param>
public sealed record SentThumb(long Chat, long Answer, bool? Up, IReadOnlyList<string>? Reasons, string? Note);

public enum ThumbAnswerEnum { Kept, Off, Gone, TooLong, TooMany, NotWritten }

/// <summary>
/// v0.63: whether an answer of the AI helped, with a reason and a note when it didn't. It hangs on the saved answer (<see cref="SavedChats"/>)
/// and goes with it, so there is only one where chats are saved. Who pressed it is not kept; only the browser that had the chat knows both numbers.
/// </summary>
public sealed class AnswerThumbs(StatsStore stats, AppSwitches switches, SavedChats chats, TimeProvider? clock = null)
{
    public const int LongestNote = 1000, MostADay = 1000;

    /// <summary>What can be wrong with an answer. The page has the words for them.</summary>
    public static readonly string[] Reasons = { "wrong", "misunderstood", "notfound" };

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly PerAddress _from = new(MostADay, TimeSpan.FromDays(1), clock ?? TimeProvider.System);

    /// <summary>Takes the place of what was said of this answer before.</summary>
    /// <param name="address">Only to stop somebody who tries numbers.</param>
    public ThumbAnswerEnum Set(string address, SentThumb thumb)
    {
        if (switches.Saving == null) return ThumbAnswerEnum.Off;
        var note = thumb.Up == false && !string.IsNullOrWhiteSpace(thumb.Note) ? thumb.Note.Trim() : null;
        if (note?.Length > LongestNote) return ThumbAnswerEnum.TooLong;
        if (!_from.Allows(address)) return ThumbAnswerEnum.TooMany;
        if (!chats.Keeps(thumb.Chat)) return ThumbAnswerEnum.Gone;
        var row = thumb.Up is not { } up ? null : new ThumbRow(_clock.GetUtcNow().ToUnixTimeSeconds(), up, up ? Array.Empty<string>() : Reasons.Where(r => thumb.Reasons?.Contains(r) == true).ToArray(),
            note == null ? null : AppProblems.WithoutKeys(note, null));
        var found = false;
        return !stats.Change(d => found = d.Set(thumb.Chat, thumb.Answer, row)) ? ThumbAnswerEnum.NotWritten : found ? ThumbAnswerEnum.Kept : ThumbAnswerEnum.Gone;
    }
}

namespace Card_Game_Engine.Services.Stats;

/// <summary>A note as a page sends it.</summary>
/// <param name="Page">Where it was written (AppCounts.Pages).</param>
/// <param name="Game">The title of the game that was open there.</param>
/// <param name="Phone">A touch screen.</param>
public sealed record SentNote(string? Text, string? Page, string? Game, bool Phone);

public enum NoteAnswerEnum { Kept, Off, Empty, TooLong, TooMany, NotWritten }

/// <summary>
/// v0.62: what people write to the owner ("Send a note"), while the owner takes notes (<see cref="AppSwitches.SwitchNotes"/>). Kept as it
/// was written, without who wrote it; a key that slipped in is taken out.
/// </summary>
public sealed class SentNotes(StatsStore stats, AppSwitches switches, TimeProvider? clock = null)
{
    public const int LongestNote = 2000, MostADay = 20;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly PerAddress _from = new(MostADay, TimeSpan.FromDays(1), clock ?? TimeProvider.System);

    /// <param name="address">Only to stop somebody who fills the disk.</param>
    public NoteAnswerEnum Add(string address, SentNote note)
    {
        if (!switches.Now.Notes) return NoteAnswerEnum.Off;
        var text = note.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return NoteAnswerEnum.Empty;
        if (text.Length > LongestNote) return NoteAnswerEnum.TooLong;
        if (!_from.Allows(address)) return NoteAnswerEnum.TooMany;
        var game = string.IsNullOrWhiteSpace(note.Game) ? null : AppProblems.Cut(AppProblems.OnlyKeysOut(note.Game.Trim()), AppProblems.LongestTitle);
        var row = new NoteRow(0, _clock.GetUtcNow().ToUnixTimeSeconds(), AppProblems.OnlyKeysOut(text), AppCounts.Pages.Contains(note.Page) ? note.Page! : "home", game, note.Phone,
            Models.Global.AppVersion.Now, false);
        return stats.Change(d =>
        {
            d.Add(row);
            d.KeepNewestNotes();
        }) ? NoteAnswerEnum.Kept : NoteAnswerEnum.NotWritten;
    }
}

using Card_Game_Engine.Controllers;
using Microsoft.AspNetCore.SignalR;

namespace Card_Game_Engine.Services.Stats;

/// <summary>What every page is told of the app itself.</summary>
/// <param name="Message">What the owner says to everybody (null: nothing).</param>
/// <param name="MessageId">Another one for each message, so a page knows which one its reader has closed.</param>
/// <param name="Ai">Whether the AIs answer.</param>
/// <param name="Rooms">Whether new rooms can be made.</param>
/// <param name="SavesChats">Whether chats with the AI are saved: a page says so where one is written. (Not before the file is there that knows it.)</param>
/// <param name="Notes">Whether this page can send a note to the owner.</param>
public sealed record AppState(string? Message, long MessageId, bool Ai, bool Rooms, bool SavesChats, bool Notes);

/// <summary>
/// v0.62: what the owner switches in the app while it runs. The message and "no new rooms" are for a moment (before a new version), so
/// they end with the server; the AI, the saving of its chats and the notes stay as they were left.
/// </summary>
public sealed class AppSwitches
{
    public const int LongestMessage = 300;

    public const string NoRooms = "No new rooms can be made for a moment. Rooms that are open go on. Try again in a few minutes.";
    public const string NoAi = "Create with AI is switched off for now. \"Use your own AI (copy & paste)\" still works.";

    // (what a part of the app is set to is a word, so there can be more than two later: "testers")
    private const string AiKey = "ai", ChatsKey = "chats", NotesKey = "notes", Off = "off", On = "on";

    private readonly StatsStore _stats;
    private readonly IHubContext<GameEngineController>? _hub;
    private readonly object _sync = new();
    private readonly HashSet<string> _known = new(); // read from the file, or pressed since the start

    public AppState Now { get; private set; } = new(null, 0, true, true, false, false);

    /// <summary>The same thing for as long as chats are saved without a break. Null: they aren't.</summary>
    public object? Saving { get; private set; }

    public AppSwitches(StatsStore stats, IHubContext<GameEngineController>? hub = null)
    {
        (_stats, _hub) = (stats, hub);
        stats.WhenOpen(Opened);
    }

    /// <summary>The file is there: how the switches stood. (A new file in place of a damaged one: they stay as they are.)</summary>
    private void Opened(StatsDatabase database)
    {
        bool Stands(string key, bool now, bool atFirst)
        {
            if (IsNewsOf(key)) return database.Setting(key) is { } left ? left != Off : atFirst;
            database.Set(key, now ? On : Off);
            return now;
        }

        var (ai, chats, notes) = (Stands(AiKey, Now.Ai, true), Stands(ChatsKey, Now.SavesChats, true), Stands(NotesKey, Now.Notes, false));
        if ((ai, chats, notes) != (Now.Ai, Now.SavesChats, Now.Notes)) Change(now => now with { Ai = ai, SavesChats = chats, Notes = notes });
    }

    /// <summary>Whether nothing was known of this switch until now.</summary>
    private bool IsNewsOf(string key)
    {
        lock (_sync) return _known.Add(key);
    }

    private void Switch(string key, bool on, Func<AppState, AppState> change)
    {
        IsNewsOf(key); // (what was pressed counts, also when the file is only opened now)
        Change(change);
        _stats.Change(d => d.Set(key, on ? On : Off));
    }

    public void Say(string? message)
    {
        var text = string.Join(' ', (message ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > LongestMessage) text = text[..LongestMessage];
        Change(now => now with { Message = text.Length == 0 ? null : text, MessageId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
    }

    public void SwitchRooms(bool on) => Change(now => now with { Rooms = on });

    public void SwitchAi(bool on) => Switch(AiKey, on, now => now with { Ai = on });

    /// <summary>Whether chats with the AI are saved. Off: nothing is from now on, also not of a chat that is being written.</summary>
    public void SwitchChats(bool on) => Switch(ChatsKey, on, now => now with { SavesChats = on });

    /// <summary>Whether people can send the owner a note. Off until it is switched on for the first time.</summary>
    public void SwitchNotes(bool on) => Switch(NotesKey, on, now => now with { Notes = on });

    private void Change(Func<AppState, AppState> change)
    {
        AppState now;
        lock (_sync)
        {
            now = Now = change(Now);
            Saving = now.SavesChats ? Saving ?? new object() : null;
        }

        // (nobody waits for it: a page that misses it is told when it connects again)
        _ = _hub?.Clients.All.SendAsync("ReceiveAppState", now);
    }
}

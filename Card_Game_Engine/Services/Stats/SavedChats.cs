using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Ai;
using Card_Game_Engine.Services.Providers;

namespace Card_Game_Engine.Services.Stats;

/// <summary>
/// v0.62: saves the chats with the AI for the owner of the app, to test and fix it. Only while the owner's switch is on
/// (<see cref="AppSwitches.SwitchChats"/>), and only a chat whose page has said so since before the first message. What is saved is the
/// words, never who wrote them: no name, no browser, no room, no address, no key.
/// </summary>
public sealed partial class SavedChats
{
    /// <summary>Longest texts that are kept, in letters; the rest of a longer one is left out.</summary>
    public const int LongestSaid = 20_000, LongestSent = 200_000, LongestReply = 300_000;

    /// <summary>So many answers a day for one address.</summary>
    public const int MostADay = 600;

    private const long HighestId = (1L << 53) - 1; // (a page's numbers are exact up to here)
    private const int MostRefused = 5000;

    /// <summary>What a request can be for (AiProxyService): the page only names it.</summary>
    private static readonly string[] Phases = { "gathering", "confirming", "greeting", "generating", "facts", "settle", "review", "board" };

    private readonly StatsStore _stats;
    private readonly AppSwitches _switches;
    private readonly TimeProvider _clock;
    private readonly PerAddress _from;
    private readonly HashSet<long> _refused = new(); // chats that are never saved (again): only their random numbers, only in memory
    private readonly Queue<long> _refusedInOrder = new();

    public SavedChats(StatsStore stats, AppSwitches switches, TimeProvider? clock = null)
    {
        (_stats, _switches, _clock) = (stats, switches, clock ?? TimeProvider.System);
        _from = new PerAddress(MostADay, TimeSpan.FromDays(1), _clock);
    }

    /// <summary>A request goes to the AI. Null: nothing of it is kept.</summary>
    /// <param name="address">Only to stop somebody who fills the disk.</param>
    public SavedAnswer? Begin(AiChatRequest request, IAiProvider? provider, string address)
    {
        if (request.Chat is not { Id: > 0 and <= HighestId } chat) return null;
        var saving = _switches.Saving;
        if (!chat.Noted || saving == null)
        {
            Refuse(chat.Id);
            return null;
        }

        return IsRefused(chat.Id) || !_from.Allows(address) ? null : new SavedAnswer(this, request, chat, provider, saving);
    }

    /// <summary>Deletes a chat, also what may still come of it.</summary>
    public bool Delete(long chat)
    {
        Refuse(chat);
        return _stats.Change(d => d.DeleteChat(chat));
    }

    /// <summary>Whether something of this chat may be kept now.</summary>
    public bool Keeps(long chat) => _switches.Saving != null && !IsRefused(chat);

    private bool IsRefused(long chat)
    {
        lock (_refused) return _refused.Contains(chat);
    }

    private void Refuse(long chat)
    {
        lock (_refused)
        {
            if (!_refused.Add(chat)) return;
            _refusedInOrder.Enqueue(chat);
            if (_refusedInOrder.Count > MostRefused) _refused.Remove(_refusedInOrder.Dequeue());
        }
    }

    [GeneratedRegex(@"```(python|py)\b|```(json)?\s*\n\s*\{[\s\S]*?""(rules|players|startingDeck|changes|variantName)""\s*:")]
    private static partial Regex Game();

    /// <summary>One answer while it comes. Disposing of it saves it.</summary>
    public sealed class SavedAnswer : IDisposable
    {
        private readonly SavedChats _chats;
        private readonly AiChatRequest _request;
        private readonly AiChatPart _chat;
        private readonly string? _payer;
        private readonly object _saving;
        private readonly long _at;
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly StringBuilder _reply = new();
        private AiUsage _usage;
        private AnswerEndEnum? _end;
        private string? _error;
        private bool _done;
        private long? _mark;

        internal SavedAnswer(SavedChats chats, AiChatRequest request, AiChatPart chat, IAiProvider? provider, object saving)
        {
            (_chats, _request, _chat, _saving) = (chats, request, chat, saving);
            _payer = provider is not { TakesUserKey: true } ? null : !string.IsNullOrWhiteSpace(request.ApiKey) ? "own" : provider.HasServerKey ? "ours" : null;
            _usage = new AiUsage(string.IsNullOrWhiteSpace(request.Model) ? null : AppProblems.Cut(request.Model, 80));
            _at = chats._clock.GetUtcNow().ToUnixTimeSeconds();
        }

        public void Hears(AiChunk chunk)
        {
            if (chunk.Text is { } text && _reply.Length < LongestReply) _reply.Append(text);
            if (chunk.Usage is { } usage) _usage = _usage.Then(usage);
            if (chunk.Status == "length-limit") _end = AnswerEndEnum.TooLong;
        }

        /// <summary>It came to its end.</summary>
        public void Ended() => _end ??= AnswerEndEnum.Whole;
        public void Stopped() => _end = AnswerEndEnum.Stopped;
        public void Failed(string error) => (_end, _error) = (AnswerEndEnum.Failed, error);

        public void Dispose() => Keep();

        /// <summary>Saves it, once. The number the page may name it by from now on (null: it isn't saved).</summary>
        public long? Keep()
        {
            if (_done) return _mark;
            _done = true;
            if (_end is not { } end) (end, _error) = (AnswerEndEnum.Failed, "The server broke off.");
            // (switched off meanwhile, even if it is on again by now: this chat ends here)
            if (!ReferenceEquals(_chats._switches.Saving, _saving)) _chats.Refuse(_chat.Id);
            if (_chats.IsRefused(_chat.Id)) return null;
            var reply = Kept(_reply.ToString(), LongestReply);
            var said = string.IsNullOrWhiteSpace(_chat.Said) ? null : Kept(_chat.Said.Trim(), LongestSaid);
            var sent = Kept(_request.Messages.LastOrDefault(m => m.Role == "user")?.Content ?? "", LongestSent);
            var phase = Phases.Contains(_request.Phase) ? _request.Phase : "?";
            var mark = Math.Max(1, BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8)) & HighestId);
            var row = new AnswerRow(0, _chat.Id, _at, Math.Round(Stopwatch.GetElapsedTime(_started).TotalSeconds, 1), phase, AppProblems.Cut(_request.Provider, 40), _payer, _usage, end,
                end == AnswerEndEnum.Whole && phase is "gathering" or "confirming" or "greeting" or "generating" && Game().IsMatch(reply), _error == null ? null : AppProblems.Cut(AppProblems.Clean(_error, null), AppProblems.LongestText),
                said, sent.Length == 0 || sent == said ? null : SqliteFile.Pack(sent), reply.Length == 0 ? null : SqliteFile.Pack(reply), mark);
            return _chats._stats.LaterBig(d => d.Add(row), (row.Sent?.Length ?? 0) + (row.Reply?.Length ?? 0) + 2 * (row.Said?.Length ?? 0) + 500) ? _mark = mark : null;
        }

        private string Kept(string text, int most) => AppProblems.Cut(AppProblems.WithoutKeys(text, _request.ApiKey), most);
    }
}

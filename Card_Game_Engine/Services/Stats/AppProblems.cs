using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services.Stats;

/// <summary>
/// v0.62: what went wrong in the app, for its owner: a rule that stopped, a mistake of the server, a page that broke, an AI that didn't
/// answer. Each once, with how often. Names, ids, addresses and keys are taken out before anything is kept, also in memory.
/// </summary>
public sealed partial class AppProblems
{
    public const string Rule = "rule", Server = "server", Page = "page", Ai = "ai";

    public const int LongestText = 400, LongestDetail = 1500, LongestTitle = 80;

    /// <summary>So many different ones wait to be written; a server that breaks everywhere at once says the first of them.</summary>
    private const int MostWaiting = 200;

    private readonly StatsStore _stats;
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, ProblemRow> _waiting = new();
    private readonly PerAddress _pages;
    private bool _asked; // a job lies there that writes all that waits

    public AppProblems(StatsStore stats, RoomsService? rooms = null, TimeProvider? clock = null)
    {
        (_stats, _clock) = (stats, clock ?? TimeProvider.System);
        _pages = new PerAddress(20, TimeSpan.FromHours(1), _clock);
        if (rooms != null) rooms.Failed += (what, e, room) => Add(Server, $"{what}: {e.GetType().Name}: {e.Message}", $"{e}", room?.GameName, names: room == null ? null : rooms.NamesIn(room));
    }

    /// <param name="game">The title of the game it happened in.</param>
    /// <param name="library">The Library game it is.</param>
    /// <param name="names">What the people there are called: taken out of the text.</param>
    public void Add(string kind, string text, string? detail = null, string? game = null, string? library = null, IEnumerable<string>? names = null)
    {
        var called = names?.ToList();
        text = Cut(Clean(text, called), LongestText);
        if (text.Length == 0) return;
        detail = detail == null ? null : Cut(Clean(detail, called), LongestDetail);
        game = game == null ? null : Cut(Clean(game, null), LongestTitle);
        // (numbers differ from one time to the next: "in cell 12", "in cell 13")
        var mark = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}|{library ?? game}|{Numbers().Replace(text, "#")}")))[..32];
        var now = _clock.GetUtcNow().ToUnixTimeSeconds();
        lock (_waiting)
        {
            if (_waiting.TryGetValue(mark, out var same)) _waiting[mark] = same with { Times = same.Times + 1, Last = now };
            else if (_waiting.Count < MostWaiting) _waiting[mark] = new ProblemRow(0, mark, kind, text, detail, game, library, now, now, 1, false);
            if (_asked) return;
            _asked = _stats.Later(Write);
        }
    }

    /// <summary>A page of the app says that something in it broke.</summary>
    public void FromPage(string address, string? text, string? stack, string? where)
    {
        if (string.IsNullOrWhiteSpace(text) || !_pages.Allows(address)) return;
        var page = AppCounts.Pages.Contains(where) ? where : "?";
        Add(Page, text, $"v{Card_Game_Engine.Models.Global.AppVersion.Now}, page \"{page}\"\n{stack}");
    }

    private void Write(StatsDatabase database)
    {
        List<ProblemRow> rows;
        lock (_waiting)
        {
            rows = _waiting.Values.ToList();
            _waiting.Clear();
            _asked = false;
        }

        foreach (var row in rows) database.Add(row);
        database.KeepNewestProblems();
    }

    // ---- What must not be kept ----

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"\b(sk-[A-Za-z0-9_\-]{6,}|AIza[A-Za-z0-9_\-]{6,}|AQ\.[A-Za-z0-9_\-]{6,}|gh[a-z]_[A-Za-z0-9]{10,}|eyJ[A-Za-z0-9_\-.]{10,})")]
    private static partial Regex Keys();

    [GeneratedRegex(@"\b(x-api-key|api[ _\-]?key|x-goog-api-key|authorization|bearer|password|secret|token|cookie)(""?\s*[:=]\s*(bearer\s+)?[""']?[^\s""',;}]{4,}|\s+[""']?(?=[^\s""']*\d)[^\s""',;}]{8,})", RegexOptions.IgnoreCase)]
    private static partial Regex Named();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex Mail();

    [GeneratedRegex(@"\bu-[0-9a-f]{12,}|\b[0-9a-f]{8}-?([0-9a-f]{4}-?){3}[0-9a-f]{12}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ids();

    [GeneratedRegex(@"\b(\d{1,3}\.){3}\d{1,3}(:\d+)?\b|(?<![\w:.])([0-9a-f]{1,4}:){2,7}(:?[0-9a-f]{1,4}|:)(?![\w:])", RegexOptions.IgnoreCase)]
    private static partial Regex Addresses();

    /// <summary>What follows the ? of an address. (The line and place in a file stay.)</summary>
    [GeneratedRegex(@"(?<=[/\w])\?[\w\-.%]+=[^\s""')]*?(?=(:\d+){1,2}\)?(\s|$)|[\s""')]|$)")]
    private static partial Regex Queries();

    [GeneratedRegex(@"([\\/](Users|home)[\\/])[^\\/\s]+", RegexOptions.IgnoreCase)]
    private static partial Regex Homes();

    [GeneratedRegex(@"data:[a-z]+/[a-z0-9.+\-]+[;,][^\s""')]+|[A-Za-z0-9+_\-]{40,}={0,2}", RegexOptions.IgnoreCase)]
    private static partial Regex Long();

    /// <summary>The text without what belongs to a person: keys, passwords, mail and network addresses, ids, and the names given.</summary>
    public static string Clean(string text, IReadOnlyCollection<string>? names)
    {
        if (text.Length > 20_000) text = text[..20_000];
        foreach (var name in (names ?? Array.Empty<string>()).Where(n => n.Trim().Length > 1).OrderByDescending(n => n.Length))
            text = Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name.Trim())}(?![\p{{L}}\p{{N}}])", "[name]", RegexOptions.IgnoreCase);
        text = Named().Replace(text, "$1 [left out]");
        foreach (var what in new[] { Keys(), Mail(), Ids(), Queries(), Addresses(), Long() }) text = what.Replace(text, "[left out]");
        return Homes().Replace(text, "$1[left out]").Trim();
    }

    /// <summary>
    /// What somebody wrote to the AI, or it to them, without keys, mail addresses and ids. The rest stays as it is: a game is full of
    /// words like "secret" and "token".
    /// </summary>
    /// <param name="key">The key this was sent with: taken out whatever it looks like.</param>
    public static string WithoutKeys(string text, string? key)
    {
        if (key?.Trim() is { Length: > 3 } own) text = text.Replace(own, "[left out]");
        foreach (var what in new[] { Keys(), Mail(), Ids() }) text = what.Replace(text, "[left out]");
        return text;
    }

    /// <summary>A note to the owner stays as it was written, also with a mail address for an answer.</summary>
    public static string OnlyKeysOut(string text) => Keys().Replace(text, "[left out]");

    public static string Cut(string text, int most) => text.Length <= most ? text : text[..(most - 1)] + "…";
}

/// <summary>What the framework reports as an error by itself: a hub call or an address that failed. Beside the log, not in its place.</summary>
public sealed class ProblemLog(Func<AppProblems> problems) : ILoggerProvider
{
    public ILogger CreateLogger(string category) => new One(problems, category);
    public void Dispose() { }

    private sealed class One(Func<AppProblems> problems, string category) : ILogger
    {
        // (the store of the numbers says itself what is wrong with it, and an error of it must not make another one)
        private readonly bool _heard = !category.StartsWith("Card_Game_Engine.Services.Stats", StringComparison.Ordinal);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => _heard && level >= LogLevel.Error;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> text)
        {
            if (!IsEnabled(level) || e is OperationCanceledException or BadHttpRequestException or Microsoft.AspNetCore.Connections.ConnectionResetException) return;
            try
            {
                var said = text(state, e);
                problems().Add(AppProblems.Server, e == null ? said : $"{e.GetType().Name}: {e.Message}", e == null ? category : $"{said}\n{e}");
            }
            catch (Exception)
            {
                // (whoever logs must never fail because of it)
            }
        }
    }
}

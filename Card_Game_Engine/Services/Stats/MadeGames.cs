using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Services.Library;

namespace Card_Game_Engine.Services.Stats;

/// <summary>
/// v0.62: keeps the games people make (what they put at a table), for the owner's page: the rules and the look as text, the same game
/// once. Their own pictures and sounds are only counted, never copied: they can be private. All of it happens beside the game: the
/// hub only hands over the text it was sent.
/// </summary>
public sealed class MadeGames : BackgroundService
{
    /// <summary>Longest text of a game that is kept, and how much of it packed. Of a bigger one only the facts are.</summary>
    public const int LongestText = 2_000_000, MostPacked = 600_000;

    private const int MostWaiting = 30, MostWaitingBytes = 16_000_000, MostFindings = 12;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 64, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Arrival(MadeFrom From, byte[] Game, long At);

    private readonly StatsStore _stats;
    private readonly ILogger<MadeGames> _log;
    private readonly TimeProvider _clock;
    private readonly PerAddress _from;
    private readonly Channel<Arrival> _arrived = Channel.CreateBounded<Arrival>(new BoundedChannelOptions(MostWaiting) { SingleReader = true });
    private readonly LibraryStore? _library;
    private int _waitingBytes;

    public MadeGames(StatsStore stats, ILogger<MadeGames> log, TimeProvider? clock = null, LibraryStore? library = null)
    {
        (_stats, _log, _clock, _library) = (stats, log, clock ?? TimeProvider.System, library);
        _from = new PerAddress(200, TimeSpan.FromHours(1), _clock);
    }

    /// <summary>The game as it was sent, before a room begins to use it.</summary>
    public static byte[] TextOf(CreateGame game) => JsonSerializer.SerializeToUtf8Bytes(game, Options);

    /// <summary>A game was put at a table. Never waits: when too much is waiting already, this one isn't kept.</summary>
    public void Arrived(MadeFrom from, byte[] game, string address)
    {
        if (!_from.Allows(address) || Volatile.Read(ref _waitingBytes) + game.Length > MostWaitingBytes) return;
        if (_arrived.Writer.TryWrite(new Arrival(from, game, _clock.GetUtcNow().ToUnixTimeSeconds()))) Interlocked.Add(ref _waitingBytes, game.Length);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await Task.Yield();
        await foreach (var arrival in _arrived.Reader.ReadAllAsync(stop).ConfigureAwait(false)) Keep(arrival);
    }

    /// <summary>Keeps what waits, now (tests).</summary>
    public void KeepAll()
    {
        while (_arrived.Reader.TryRead(out var arrival)) Keep(arrival);
    }

    private void Keep(Arrival arrival)
    {
        Interlocked.Add(ref _waitingBytes, -arrival.Game.Length);
        try
        {
            var (game, made) = Look(arrival.From, arrival.Game, arrival.At, OursIn(arrival.From.Library));
            _stats.LaterBig(d => d.Add(game, made), (game.Json?.Length ?? 0) + 2000);
        }
        catch (Exception e)
        {
            _log.LogError(e, "A game could not be kept");
        }
    }

    /// <summary>Which pictures and sounds everyone gets from the Library anyway: a file by its hash, or a picture in the text of the game it was made from.</summary>
    private Func<string, bool> OursIn(string? game)
    {
        if (_library is not { } library) return _ => false;
        var now = library.Now;
        var text = game != null && now.Games.GetValueOrDefault(game) is { Everyone: true } from ? library.Text(game, from.Current.Number) : null;
        var pictures = text == null ? null : PicturesIn(JsonNode.Parse(text)).ToHashSet();
        return what => now.OpenFiles.Contains(what) || pictures?.Contains(what) == true;
    }

    private static IEnumerable<string> PicturesIn(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => PicturesIn(p.Value)),
        JsonArray a => a.SelectMany(PicturesIn),
        JsonValue v when v.TryGetValue<string>(out var text) && text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) => new[] { text },
        _ => Array.Empty<string>(),
    };

    /// <summary>What is kept of a game: worked out once, on its own thread (the checker can take a second).</summary>
    public static (GameRow Game, MadeRow Made) Look(MadeFrom from, byte[] sent, long at, Func<string, bool> isOurs)
    {
        var json = JsonNode.Parse(sent, documentOptions: new JsonDocumentOptions { MaxDepth = 64 })!.AsObject();
        var (pictures, sounds) = LeaveOutFiles(json, isOurs);
        var text = json.ToJsonString(Options);
        var game = JsonSerializer.Deserialize<CreateGame>(text, Options)!;
        List<GameCheck>? checks = null;
        try
        {
            checks = GameChecker.Check(game).Where(c => c.Severity != CheckSeverityEnum.Tip && !c.Safe).ToList();
        }
        catch (Exception)
        {
            // (a game the checker breaks on is still a game that was made)
        }

        var packed = text.Length <= LongestText ? SqliteFile.Pack(text) : null;
        var title = game.Name?.Trim() is { Length: > 0 } name ? name.Length > 80 ? name[..80] : name : "Untitled game";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        return (new GameRow(hash, packed?.Length <= MostPacked ? packed : null, text.Length, game.Players.Count, game.StartingDeck.Count, game.Rules.Count, game.Variants?.Count ?? 0, pictures, sounds,
            checks?.Count(c => c.Severity == CheckSeverityEnum.Error), checks?.Count(c => c.Severity == CheckSeverityEnum.Warning),
            checks?.OrderBy(c => c.Severity).Take(MostFindings).Select(c => c.Message.Length > 400 ? c.Message[..400] + "…" : c.Message).ToList() ?? new()),
            new MadeRow(from.Id, at, title, from.Source, from.Library, from.Chat));
    }

    /// <param name="isOurs">Whether everyone gets this picture (its text) or file (its hash) from the Library: it stays.</param>
    /// <summary>
    /// Takes the game's own pictures and sounds out, wherever they are (its ways to play have some too), and counts them: a picture in
    /// the text itself goes, and an entry of "files" keeps its place without its name and its address. (The short id of a file stays:
    /// the rules and the look point at it. What comes from the app or its Library stays too.)
    /// </summary>
    public static (int Pictures, int Sounds) LeaveOutFiles(JsonNode game, Func<string, bool> isOurs)
    {
        HashSet<string> pictures = new(), sounds = new();

        void LeaveOut(JsonObject file)
        {
            if (Text(file, "src") != null || Text(file, "hash") is { } own && isOurs(own)) return;
            var set = Text(file, "kind") is "sound" or "music" ? sounds : pictures;
            if (Text(file, "hash") is { } hash) set.Add(hash);
            foreach (var what in new[] { "name", "hash", "size", "type" }) file.Remove(what);
            file["name"] = set == sounds ? "A sound" : "A picture";
        }

        void Look(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    foreach (var (key, value) in o.ToList())
                        if (IsPicture(value)) o.Remove(key);
                        else if (key == "files" && value is JsonObject files) foreach (var file in files.Select(f => f.Value).OfType<JsonObject>()) LeaveOut(file);
                        else Look(value);
                    break;
                case JsonArray a:
                    for (var i = a.Count - 1; i >= 0; i--)
                        if (IsPicture(a[i])) a.RemoveAt(i);
                        else Look(a[i]);
                    break;
            }
        }

        bool IsPicture(JsonNode? node)
        {
            if (node is not JsonValue value || !value.TryGetValue<string>(out var text) || !text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || isOurs(text)) return false;
            (text.StartsWith("data:audio", StringComparison.OrdinalIgnoreCase) ? sounds : pictures).Add(text);
            return true;
        }

        static string? Text(JsonObject o, string key) => o[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

        Look(game);
        return (pictures.Count, sounds.Count);
    }
}

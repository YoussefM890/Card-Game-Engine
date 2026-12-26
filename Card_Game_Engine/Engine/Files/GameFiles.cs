using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Files;

/// <summary>
/// v0.57: one of a game's own files ("files" in the game JSON, by id): what it is, never its bytes. The bytes travel
/// beside the game and are found by <see cref="Hash"/>: in the maker's browser, in a downloaded game file
/// ("fileData") and, while a room is open, in <see cref="RoomFiles"/>.
/// </summary>
public class GameFile
{
    /// <summary>What people read ("Thunder"). The id stays when it changes.</summary>
    public string? Name { get; set; }

    /// <summary>"picture", "sound" or "music" (see <see cref="GameFiles.Limits"/>).</summary>
    public string? Kind { get; set; }

    /// <summary>What the file is ("audio/mpeg"), as the maker's browser found it. The server looks for itself when it arrives.</summary>
    public string? Type { get; set; }

    /// <summary>How many bytes it has.</summary>
    public int Size { get; set; }

    /// <summary>SHA-256 of the bytes, 64 small hex letters: the file's address. Null: nobody has added it yet.</summary>
    public string? Hash { get; set; }

    /// <summary>A file the app itself serves instead (a Library game's own: assets/game-files/...). Nothing to send then.</summary>
    public string? Src { get; set; }

    /// <summary>How long a sound or tune is.</summary>
    public double? Seconds { get; set; }

    /// <summary>How loud, 0 to 100 (null: 100).</summary>
    public int? Volume { get; set; }

    /// <summary>A sound's moment, in seconds from its start: what a card lands on. Null: each browser finds it by itself.</summary>
    public double? Moment { get; set; }

    /// <summary>There is something to show or play (else it is a place that waits for its file).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasFile => Hash != null || Src != null;
}

/// <summary>How big one file of a kind may be, and a sound how long.</summary>
public sealed record FileLimit(string Kind, int Bytes, double? Seconds = null);

/// <summary>
/// What a game's own files may be. The browser has the same numbers (ClientApp/src/app/shared/files/file-rules.ts; a
/// test compares them): it makes a file fit before it is added, the server refuses what doesn't.
/// </summary>
public static partial class GameFiles
{
    public const string Picture = "picture", Sound = "sound", Music = "music";

    public static readonly IReadOnlyList<FileLimit> Limits = new FileLimit[]
    {
        new(Picture, 700_000), new(Sound, 1_000_000, 15), new(Music, 5_000_000),
    };

    /// <summary>Most files of one game, and most bytes of all of them together.</summary>
    public const int MaxFiles = 40;
    public const int MaxTotal = 12_000_000;

    [GeneratedRegex(@"^[a-z0-9][a-z0-9_\-]{0,47}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();

    [GeneratedRegex(@"^assets/game-files/[a-z0-9_\-]+(/[a-z0-9_\-]+)*\.(webp|png|jpg|mp3|m4a|wav|aac)$")]
    private static partial Regex SrcPattern();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotId();

    public static bool IsId(string id) => IdPattern().IsMatch(id);

    public static bool IsHash(string? hash) => hash != null && HashPattern().IsMatch(hash);

    public static FileLimit? LimitOf(string? kind) => Limits.FirstOrDefault(l => l.Kind == kind);

    /// <summary>The id a name gives ("Victory march!": victory_march, one plain word, so a formula and code can say it).</summary>
    public static string IdOf(string? name)
    {
        var id = NotId().Replace((name ?? "").Trim().ToLowerInvariant(), "_").Trim('_');
        return id.Length > 48 ? id[..48].Trim('_') : id;
    }

    /// <summary>
    /// The game's file a rule or the look names, by its id or by its name (Victory march). Null: none. <paramref name="ofTheApp"/>:
    /// the app has something of that name too (its sound coin, its table walnut), which then means the app's; a file is only
    /// meant by its very id. The browser finds them the same way (shared/files/file-rules.ts, findFile).
    /// </summary>
    public static (string Id, GameFile File)? Find(IReadOnlyDictionary<string, GameFile>? files, string? name, Func<string, bool>? ofTheApp = null)
    {
        if (files == null || string.IsNullOrWhiteSpace(name)) return null;
        var wanted = name.Trim();
        if (files.TryGetValue(wanted, out var known) && known != null) return (wanted, known);
        if (wanted == "none" || ofTheApp?.Invoke(wanted) == true) return null;
        var id = IdOf(wanted);
        if (id.Length == 0) return null;
        if (files.TryGetValue(id, out known) && known != null) return (id, known);
        foreach (var (key, file) in files) // an id written with - (victory-march) is the same one
            if (file != null && IdOf(key) == id) return (key, file);
        foreach (var (key, file) in files)
            if (IdOf(file?.Name) == id) return (key, file!);
        return null;
    }

    /// <summary>What a room keeps of the files a game names, and what was left out (told to the host). Null when none is left.</summary>
    public static Dictionary<string, GameFile>? Clean(Dictionary<string, GameFile>? given, List<string> problems)
    {
        if (given is not { Count: > 0 }) return null;
        var kept = new Dictionary<string, GameFile>();
        var total = 0L;
        foreach (var (id, file) in given)
        {
            if (Wrong(id, file) is { } wrong)
            {
                problems.Add($"The file \"{file?.Name ?? id}\" was left out: {wrong}.");
                continue;
            }

            if (kept.Count >= MaxFiles)
            {
                problems.Add($"A game has {MaxFiles} files at most; the others were left out.");
                break;
            }

            var size = file.Hash == null || kept.Values.Any(k => k.Hash == file.Hash) ? 0 : file.Size;
            if (total + size > MaxTotal)
            {
                problems.Add($"The file \"{file.Name ?? id}\" was left out: a game's files are {MaxTotal / 1_000_000} MB together at most.");
                continue;
            }

            total += size;
            kept[id] = file;
        }

        return kept.Count == 0 ? null : kept;
    }

    /// <summary>Why a game can't have this file; null: it can.</summary>
    public static string? Wrong(string id, GameFile? file)
    {
        if (file == null || !IsId(id)) return $"its id \"{id}\" may have only small letters, numbers and -";
        if (LimitOf(file.Kind) is not { } limit) return $"its kind \"{file.Kind}\" is none of {string.Join(", ", Limits.Select(l => l.Kind))}";
        if (file.Hash != null && !IsHash(file.Hash)) return "its hash is not one";
        if (file.Src != null && !SrcPattern().IsMatch(file.Src)) return "its address is not one of the app's own files";
        if (file.Hash != null && (file.Size <= 0 || file.Size > limit.Bytes))
            return $"a {limit.Kind} file has {Megabytes(limit.Bytes)} at most";
        if (limit.Seconds is { } longest && file.Seconds > longest + 0.5) return $"a {limit.Kind} lasts {longest:0} seconds at most";
        return null;
    }

    /// <summary>The bytes of all of them together; the same file under two ids counts once.</summary>
    public static long TotalOf(IReadOnlyDictionary<string, GameFile>? files) =>
        (files?.Values ?? Enumerable.Empty<GameFile>()).Where(f => f?.Hash != null).DistinctBy(f => f.Hash).Sum(f => (long)f.Size);

    public static string Megabytes(int bytes) => bytes < 1_000_000 ? $"{bytes / 1000} KB" : $"{bytes / 1_000_000} MB";

    /// <summary>
    /// Every file any way to play of the game names: what a room must not throw away when the host picks another way.
    /// </summary>
    public static HashSet<string> HashesOf(global::CreateGame? file)
    {
        var hashes = (file?.Files?.Values.Select(f => (string?)f?.Hash) ?? Enumerable.Empty<string?>()).OfType<string>().ToHashSet();
        foreach (var variant in file?.Variants ?? new())
            if (variant.Changes?["files"] is JsonObject changed)
                foreach (var (_, value) in changed)
                    if (value is JsonObject one && one["hash"] is JsonValue hash && hash.TryGetValue<string>(out var text)) hashes.Add(text);
        return hashes;
    }
}

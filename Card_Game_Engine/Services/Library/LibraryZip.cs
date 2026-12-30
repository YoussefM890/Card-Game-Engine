using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Models.Global;

namespace Card_Game_Engine.Services.Library;

/// <summary>A game the owner deleted for good.</summary>
public sealed record RemovedGame(string Id, DateTime At);

/// <summary>
/// A version as the zip's list tells it, with all the Library has to know of it: a later app takes an old version in without
/// having to understand its game. <paramref name="Sha"/> is the SHA-256 of the game's text beside it.
/// </summary>
public sealed record ZipVersion(int Number, DateTime At, VersionSourceEnum Source, string App, string? Note, string Title, string Description,
    List<string> Tags, int Players, int? PlayersMax, int Teams, List<string> Pictures, List<string> Files, string Sha);

public sealed record ZipGame(string Id, bool Everyone, string Added, int Current, List<ZipVersion> Versions);

/// <summary>library.json in the zip.</summary>
public sealed record ZipList(int Format, string App, DateTime Made, List<ZipGame> Games, List<RemovedGame> Removed);

/// <summary>
/// v0.62: the whole Library as one zip ("Download everything"): every game with all its versions, the pictures and sounds, who
/// sees what. No password and no sign-in is in it. Reading one looks at all of it first: a zip that is damaged, or from a
/// newer app, is no LibraryZip at all.
/// </summary>
public sealed partial class LibraryZip : IDisposable
{
    public const int Format = 1;
    private const string List = "library.json", Check = "check.txt", About = "READ ME.txt";
    /// <summary>More than any Library will have: a zip can say it is small and unpack to anything.</summary>
    private const int MaxList = 60_000_000, MaxGameBytes = 3 * LibraryGate.MaxGame, MaxFileBytes = 5_000_000, MaxVersions = 50_000;
    private const long MaxUnpacked = 4_000_000_000;

    private static readonly JsonSerializerOptions Told = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly ZipArchive _zip;
    private readonly Dictionary<string, string> _files = new();
    private readonly Dictionary<string, Lazy<string?>> _problems = new();
    /// <summary>How much may still be unpacked while the zip is looked at for the first time (null: that is over).</summary>
    private long? _left = MaxUnpacked;

    /// <summary>The zip's list.</summary>
    public ZipList Said { get; private set; } = null!;

    /// <summary>What each version is, as one hash (see LibraryStore): by game and number.</summary>
    public IReadOnlyDictionary<(string Game, int Number), string> Contents => _contents;
    private readonly Dictionary<(string, int), string> _contents = new();

    private LibraryZip(ZipArchive zip) => _zip = zip;

    // ---- Writing ----

    /// <summary>Writes the zip. Gives the title of a game that couldn't be read whole; the zip is worth nothing then.</summary>
    public static string? Write(Stream to, IReadOnlyList<LibraryGame> games, IReadOnlyList<RemovedGame> removed, IReadOnlyDictionary<(string Game, int Number), List<string>> named,
        Func<string, int, string?> text, Func<string, KeptFile?> file)
    {
        using var zip = new ZipArchive(to, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8);
        void Add(string name, byte[] bytes, CompressionLevel level)
        {
            using var entry = zip.CreateEntry(name, level).Open();
            entry.Write(bytes);
        }

        Add(About, Encoding.UTF8.GetBytes($"""
            The Library of Card Game Engine v{AppVersion.Now}, {DateTime.UtcNow:yyyy-MM-dd HH:mm} (UTC).

            Every game with all its versions, also those only you see. There is no password in here.
            To put it back: open /manage in the app, sign in, "Add from a file", choose this zip as it is.
            """), CompressionLevel.Optimal);

        var told = new List<ZipGame>();
        foreach (var game in games.OrderBy(g => g.Id, StringComparer.Ordinal))
        {
            var versions = new List<ZipVersion>();
            foreach (var v in game.Versions.OrderBy(v => v.Number))
            {
                if (text(game.Id, v.Number) is not { } json) return game.Current.Title;
                var bytes = Encoding.UTF8.GetBytes(json);
                Add(NameOf(game.Id, v.Number), bytes, CompressionLevel.Optimal);
                versions.Add(new ZipVersion(v.Number, v.At, v.Source, v.App, v.Note, v.Title, v.Description, v.Tags.ToList(), v.Players, v.PlayersMax, v.Teams, v.Pictures.ToList(),
                    named.GetValueOrDefault((game.Id, v.Number)) ?? new(), Sha(bytes)));
            }

            told.Add(new ZipGame(game.Id, game.Everyone, game.Added, game.Current.Number, versions));
        }

        foreach (var hash in named.Values.SelectMany(n => n).Distinct().Order(StringComparer.Ordinal))
        {
            // (they are packed already: only sound without any packing gets smaller)
            if (file(hash) is not { } kept) return "one of the pictures or sounds";
            Add($"files/{hash}.{EndingOf(kept.Type)}", kept.Bytes, kept.Type == GameFileType.Wav ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
        }

        var list = JsonSerializer.SerializeToUtf8Bytes(new ZipList(Format, AppVersion.Now, DateTime.UtcNow, told, removed.ToList()), Told);
        Add(List, list, CompressionLevel.Optimal);
        Add(Check, Encoding.UTF8.GetBytes(Sha(list)), CompressionLevel.NoCompression);
        return null;
    }

    private static string NameOf(string game, int number) => $"games/{game}/{number}.json";

    private static string EndingOf(string type) => type switch
    {
        GameFileType.WebP => "webp", GameFileType.Png => "png", GameFileType.Jpeg => "jpg", GameFileType.Mp3 => "mp3", GameFileType.M4a => "m4a",
        GameFileType.Wav => "wav", GameFileType.Aac => "aac", _ => "bin",
    };

    // ---- Reading ----

    private const string NotOurs = "This zip wasn't made with \"Download everything\" of this app.";

    /// <summary>Opens a zip and looks at every piece of it. Null with the reason when it can't be used; the stream is closed then.</summary>
    public static (LibraryZip? Zip, string? Why) Read(Stream from)
    {
        LibraryZip? zip = null;
        string? why;
        try
        {
            zip = new LibraryZip(new ZipArchive(from, ZipArchiveMode.Read, leaveOpen: false, Encoding.UTF8));
            why = zip.Wrong();
        }
        catch (Exception e) when (e is InvalidDataException or IOException or JsonException or InvalidOperationException or NotSupportedException
                                      or ArgumentException or FormatException or NullReferenceException or KeyNotFoundException or OverflowException)
        {
            why = zip == null ? "This is no zip file, or it is damaged." : "This zip is damaged.";
        }

        if (why == null) return (zip, null);
        if (zip == null) from.Dispose(); else zip.Dispose();
        return (null, why);
    }

    private string? Wrong()
    {
        if (Bytes(List, MaxList) is not { } list) return _zip.GetEntry(List) == null ? NotOurs : Damaged("its list");
        // First what says who can read the rest
        if (Parsed(list) is not { } head || head["games"] is not JsonArray) return NotOurs;
        var app = $"{head["app"]}";
        if (!Version.TryParse(app, out var made) || !int.TryParse($"{head["format"]}", out var format)) return NotOurs;
        if (made > Version.Parse(AppVersion.Now) || format > Format) return $"This file was made with v{made} of the app, and this one is v{AppVersion.Now}. Bring the app up to date first.";
        if (Bytes(Check, 200) is not { } check || Encoding.UTF8.GetString(check).Trim() != Sha(list)) return Damaged("its list");

        Said = JsonSerializer.Deserialize<ZipList>(list, Told)!;
        foreach (var entry in _zip.Entries)
            if (FileName().Match(entry.FullName) is { Success: true } file) _files[file.Groups[1].Value] = entry.FullName;

        if (Said.Games.Sum(g => g.Versions.Count) > MaxVersions || Said.Games.Select(g => g.Id).Distinct().Count() != Said.Games.Count) return Damaged("its list");
        var known = new HashSet<string>();
        foreach (var game in Said.Games)
        {
            if (!Id().IsMatch(game.Id) || game.Versions.All(v => v.Number != game.Current) || game.Versions.Select(v => v.Number).Distinct().Count() != game.Versions.Count)
                return Damaged($"the game \"{game.Id}\"");
            foreach (var version in game.Versions)
            {
                if (!Enum.IsDefined(version.Source) || !Version.TryParse(version.App, out _) || ReadyOf(game.Id, version) is not { } ready) return Damaged($"\"{version.Title}\"");
                // (not the gate's own limits: a game of the app may have more words, and one that was let in once must come back)
                if (version.Title.Length is 0 or > 300 || version.Description.Length > 20_000 || version.Tags.Count > 50 || version.Pictures.Count > 50) return Damaged($"the game \"{game.Id}\"");
                _contents[(game.Id, version.Number)] = LibraryStore.Content(ready);
                if (version.Players < 0 || version.PlayersMax < version.Players || version.Teams < 0) return Damaged($"the game \"{game.Id}\"");
                foreach (var hash in ready.Files.Concat(ready.Draft.Pictures))
                    if (known.Add(hash) && FileOf(hash) == null) return Damaged($"a picture or sound of \"{version.Title}\"");
            }
        }

        if (Said.Removed.Any(r => !Id().IsMatch(r.Id))) return Damaged("its list");
        _left = null;
        return null;
    }

    private static string Damaged(string what) => $"This zip is damaged: {what} can't be read.";

    private static JsonObject? Parsed(byte[] text) =>
        JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { MaxDepth = 64, AllowDuplicateProperties = false }) as JsonObject;

    /// <summary>A version with its game, as it goes into the database (null: the zip hasn't got it as its list says).</summary>
    public LibraryReady? ReadyOf(string game, ZipVersion version)
    {
        if (Bytes(NameOf(game, version.Number), MaxGameBytes) is not { } text || Sha(text) != version.Sha || Parsed(text) is not { } json) return null;
        return new LibraryReady(new LibraryDraft(version.Title, version.Description, version.Tags, json, version.Pictures) { Note = version.Note }, Encoding.UTF8.GetString(text),
            version.Players, version.PlayersMax, version.Teams, version.Files);
    }

    public KeptFile? FileOf(string hash) =>
        _files.TryGetValue(hash, out var name) && Bytes(name, MaxFileBytes) is { } bytes && Sha(bytes) == hash && GameFileType.Find(bytes) is { } type ? new KeptFile(bytes, type) : null;

    /// <summary>Why the version the file's Library showed doesn't work with this app any more (null: it does). Worked out once.</summary>
    public string? Problem(ZipGame game, Func<JsonObject, string?> missingPicture)
    {
        lock (_problems)
        {
            if (!_problems.TryGetValue(game.Id, out var known))
                _problems[game.Id] = known = new Lazy<string?>(() => ReadyOf(game.Id, game.Versions.Single(v => v.Number == game.Current)) is not { } ready ? "It can't be read."
                    : LibraryGate.WhyNot(ready.Json) ?? (missingPicture(ready.Draft.Game) is { } picture ? $"The picture {picture} isn't in this version of the app." : null));
            return known.Value;
        }
    }

    /// <summary>An entry unpacked, as long as it isn't longer than it may be.</summary>
    private byte[]? Bytes(string name, int most)
    {
        if (_zip.GetEntry(name) is not { } entry || entry.Length > most) return null;
        using var from = entry.Open();
        using var to = new MemoryStream((int)entry.Length);
        var part = new byte[81920];
        for (int read; (read = from.Read(part)) > 0;)
        {
            if (to.Length + read > most || (_left -= read) < 0) return null;
            to.Write(part, 0, read);
        }

        return to.ToArray();
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public void Dispose() => _zip.Dispose();

    [GeneratedRegex("^[a-z0-9](-?[a-z0-9]){0,79}$")]
    private static partial Regex Id();

    [GeneratedRegex(@"^files/([0-9a-f]{64})\.[a-z0-9]{2,4}$")]
    private static partial Regex FileName();
}

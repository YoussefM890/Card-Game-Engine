using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Models.Global;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services.Library;

/// <summary>The Library as it is now: read without waiting for anybody, replaced as a whole by each change.</summary>
public sealed record LibrarySnapshot(IReadOnlyDictionary<string, LibraryGame> Games, IReadOnlySet<string> OpenFiles, string Mark)
{
    public LibraryGame? ForEveryone(string id) => Games.TryGetValue(id, out var game) && game.Everyone ? game : null;
}

/// <summary>
/// v0.62: the ready-made games. They are kept in a database on the host's volume, so a game can be added, changed or hidden
/// while the app runs; a room has its own copy of its game and is never touched. The app's own files (assets/library) fill a
/// new database and are the way out: without a volume, or with a file that can't be used, they are shown and nothing
/// can be changed. The app never fails to start because of the Library.
/// </summary>
public sealed partial class LibraryStore : IDisposable
{
    /// <summary>Files sent for a game that was never saved: how many bytes of them may wait, and how long.</summary>
    private const long MaxWaiting = 3L * GameFiles.MaxTotal;
    private static readonly TimeSpan WaitingFor = TimeSpan.FromHours(6);
    /// <summary>The newest copies are all kept, of older ones one a day.</summary>
    private const int NewestCopies = 3, MostCopies = 10;

    private const string CantBeWritten = "The Library's database can't be written (is the disk full?).", Broken = "The Library's database is damaged. Start the server again: it then takes the newest copy.";

    private readonly object _sync = new();
    private readonly string? _folder;
    private readonly ShippedLibrary _shipped;
    private readonly ILogger _log;
    private LibraryDatabase _database;
    private volatile LibrarySnapshot _now;

    /// <summary>Why the Library can't be changed (null: it can).</summary>
    public string? Closed { get; private set; }

    /// <summary>Something the owner should know: the file was damaged and a copy took its place.</summary>
    public string? Notice { get; private set; }

    public LibrarySnapshot Now => _now;

    /// <param name="folder">Where the database lives; null: there is no place for one.</param>
    public LibraryStore(string? folder, ShippedLibrary shipped, ILogger<LibraryStore> log)
    {
        (_folder, _shipped, _log) = (folder, shipped, log);
        _database = OpenBest();
        _now = Start();
        _log.LogInformation("Library: {Games} games, {Where}", _now.Games.Count, Closed ?? "can be changed");
    }

    /// <summary>
    /// The games as the server starts with them. A file that can't be written (a full disk) is still shown as it is; the app's
    /// own games are shown when there is nothing else.
    /// </summary>
    private LibrarySnapshot Start()
    {
        if (Closed == null || _database.IsInMemory)
        {
            try
            {
                _database.Together(TakeShipped);
                _database.ForgetFiles(DateTime.UtcNow - WaitingFor);
            }
            catch (SqliteException e)
            {
                Close(CantBeWritten, e);
            }
        }

        try
        {
            Notice = _database.Meta("notice");
            if (Look() is var there && (Closed == null || there.Games.Count > 0 || _database.IsInMemory)) return there;
        }
        catch (Exception e) when (e is SqliteException or InvalidOperationException or FormatException or InvalidCastException or JsonException)
        {
            Close("The Library's database can't be read.", e);
        }

        _database.Dispose();
        _database = LibraryDatabase.InMemory();
        _database.Together(TakeShipped);
        return Look();
    }

    // ---- Opening ----

    private string File => Path.Combine(_folder!, "library.db");
    private string Copies => Path.Combine(_folder!, "copies");

    private LibraryDatabase OpenBest()
    {
        if (_folder == null) return WithoutFile("This server has no place to keep a Library (no volume).", null);
        try
        {
            Directory.CreateDirectory(Copies);
            if (new FileInfo(File) is not { Exists: true, Length: > 0 } && NewestCopy() is { } lost) return FromCopy(lost, "The Library's file was missing");
            try
            {
                var database = LibraryDatabase.At(File);
                try
                {
                    // Another version of the app: a copy first, so its changes can be undone
                    if (database.Meta("app") is { } app && app != AppVersion.Now) Copy(database);
                    database.SetMeta("app", AppVersion.Now);
                }
                catch (SqliteException e) when (!SqliteFile.IsDamage(e))
                {
                    Close(CantBeWritten, e);
                }
                catch
                {
                    database.Dispose();
                    throw;
                }

                return database;
            }
            catch (Exception e) when (e is InvalidDataException || e is SqliteException damage && SqliteFile.IsDamage(damage))
            {
                var aside = Path.Combine(_folder, $"library-damaged-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
                System.IO.File.Move(File, aside);
                foreach (var rest in new[] { "-journal", "-wal", "-shm" })
                    if (System.IO.File.Exists(File + rest)) System.IO.File.Move(File + rest, aside + rest);
                _log.LogError(e, "The Library's database is damaged; it was put aside as {File}", Path.GetFileName(aside));
                return FromCopy(NewestCopy(), "The Library's file was damaged");
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return WithoutFile(e is NotSupportedException ? e.Message : "The Library's database can't be opened.", e);
        }
    }

    /// <summary>The newest copy that is whole takes the file's place; without one a new database is made.</summary>
    private LibraryDatabase FromCopy(string? copy, string what)
    {
        for (; copy != null; copy = NewestCopy(copy))
        {
            try
            {
                System.IO.File.Copy(copy, File, true);
                var database = LibraryDatabase.At(File);
                database.SetMeta("app", AppVersion.Now);
                database.SetMeta("notice", $"{what}, so the copy of {Stamp(copy):yyyy-MM-dd HH:mm} (UTC) took its place. Changes made after it are gone.");
                return database;
            }
            catch (Exception e) when (e is InvalidDataException or SqliteException)
            {
                _log.LogError(e, "The copy {File} is damaged too", Path.GetFileName(copy));
                System.IO.File.Delete(File);
            }
        }

        var empty = LibraryDatabase.At(File);
        empty.SetMeta("app", AppVersion.Now);
        empty.SetMeta("notice", $"{what} and there was no copy of it, so the Library starts again with the games of the app.");
        return empty;
    }

    private LibraryDatabase WithoutFile(string why, Exception? e)
    {
        Close(why, e);
        return LibraryDatabase.InMemory();
    }

    private void Close(string why, Exception? e)
    {
        Closed = why;
        if (e != null) _log.LogError(e, "The Library can't be changed: {Why}", why);
        else _log.LogWarning("The Library can't be changed: {Why}", why);
    }

    // ---- The app's own files ----

    /// <summary>
    /// The games the app's files brought. What the owner made is never replaced by them: the newer one lies beside it until the
    /// owner chooses. Only a repair that names the very version it was made from takes over by itself.
    /// </summary>
    private void TakeShipped()
    {
        var games = _database.Games().ToDictionary(g => g.Id);
        foreach (var shipped in _shipped.Games(KeepPicture, why => _log.LogError("{Why}", why)).ToList())
        {
            if (_database.WasRemoved(shipped.Id)) continue;
            var (draft, files, _) = WithFiles(shipped.Draft);
            if (draft == null || LibraryGate.Look(draft, check: false).Ready is not { } ready)
            {
                _log.LogError("The Library game {Id} of the app's files can't be read", shipped.Id);
                continue;
            }

            foreach (var (hash, file) in files) _database.AddFile(hash, file.Type, file.Bytes, DateTime.UtcNow);
            var content = Content(ready);
            var was = _database.Shipped(shipped.Id);
            if (was == content) continue;
            var there = games.GetValueOrDefault(shipped.Id);
            if (there == null) _database.AddGame(shipped.Id, true, shipped.Added);
            var known = there?.Versions.FirstOrDefault(v => v.Content == content);
            var number = known?.Number ?? _database.AddVersion(shipped.Id, ready, VersionSourceEnum.App, shipped.Updated, content, DateTime.UtcNow);
            _database.SetShipped(shipped.Id, content);
            if (there == null || there.Current.Content == was || shipped.Replaces.Contains(there.Current.Content))
            {
                _database.SetCurrent(shipped.Id, number);
                _database.SetOffered(shipped.Id, null);
            }
            else if (there.Current.Number != number)
            {
                _database.SetOffered(shipped.Id, number);
            }
        }

        _database.OpenFiles();
    }

    // ---- Reading ----

    /// <summary>The game's text as it is kept (Brotli), or null.</summary>
    public byte[]? Json(string id, int number) => Read(d => d.Json(id, number));

    /// <summary>The game's text (null: there is no such version, or it can't be read any more).</summary>
    public string? Text(string id, int number) => Json(id, number) is { } packed ? LibraryDatabase.Unpack(packed) : null;

    public (KeptFile File, bool Everyone)? FileOf(string hash)
    {
        return GameFiles.IsHash(hash) ? Read(d => d.File(hash)) : null;
    }

    /// <summary>What can't be read is told as not there: a file that breaks while the server runs takes nothing else with it.</summary>
    private T? Read<T>(Func<LibraryDatabase, T?> work)
    {
        lock (_sync)
        {
            try
            {
                return work(_database);
            }
            catch (SqliteException e)
            {
                if (SqliteFile.IsDamage(e)) Close(Broken, e);
                else _log.LogError(e, "The Library could not be read");
                return default;
            }
        }
    }

    /// <summary>Of these files, the ones everybody can fetch from the Library: a room needn't be sent them.</summary>
    public List<string> Has(IEnumerable<string?> hashes)
    {
        var open = _now.OpenFiles;
        return hashes.OfType<string>().Where(open.Contains).Distinct().ToList();
    }

    // ---- Changing (only for the owner: see OwnerAccess) ----

    /// <summary>A picture, sound or tune for a game that is saved next.</summary>
    public LibraryAnswer Keep(string hash, byte[] bytes) => Change(() =>
    {
        // (first, so none of the files of the game that is coming is among them; no room may count on one that is gone)
        if (_database.ForgetFiles(DateTime.UtcNow - WaitingFor)) _now = _now with { OpenFiles = _database.FilesForEveryone() };
        if (_database.HasFile(hash)) return new LibraryAnswer(LibraryAnswerEnum.Done);
        if (GameFileType.Find(bytes) is not { } type) return LibraryAnswer.Refused("This file is no picture or sound the app can use.");
        if (Hash(bytes) != hash) return LibraryAnswer.Refused("This file arrived damaged. Try again.");
        if (_database.WaitingFiles() + bytes.Length > MaxWaiting) return LibraryAnswer.Refused("Too many files are waiting for a game. Save the game first.");
        _database.AddFile(hash, type, bytes, DateTime.UtcNow);
        return new LibraryAnswer(LibraryAnswerEnum.Done);
    }, look: false);

    /// <summary>A new game (id null), or a new version of one.</summary>
    /// <param name="basedOn">The version the page showed as the current one: when it isn't any more, nothing is changed.</param>
    public LibraryAnswer Save(string? id, int? basedOn, LibraryDraft given, bool everyone)
    {
        // (worked out before the lock: the checks of a big game take a moment, and everybody else goes on reading)
        if (Closed is { } closed) return new LibraryAnswer(LibraryAnswerEnum.Closed, closed);
        if (id != null && !_now.Games.ContainsKey(id)) return new LibraryAnswer(LibraryAnswerEnum.NotFound);
        if (LibraryGate.TooNew(given.MadeWith) is { } newer) return LibraryAnswer.Refused(newer);
        var (draft, own, wrongFile) = WithFiles(given);
        if (draft == null) return LibraryAnswer.Refused(wrongFile!);
        var (ready, why) = LibraryGate.Look(draft);
        if (ready == null) return LibraryAnswer.Refused(why!);
        if (MissingPicture(ready.Draft.Game) is { } missing) return LibraryAnswer.Refused($"The picture {missing} isn't in this version of the app.");

        return Change(() =>
        {
            var games = _database.Games();
            var there = games.Find(g => g.Id == id);
            if (id != null && there == null) return new LibraryAnswer(LibraryAnswerEnum.NotFound);
            if (there != null && basedOn != there.Current.Number) return new LibraryAnswer(LibraryAnswerEnum.ChangedMeanwhile, Game: there);
            var title = ready.Draft.Title;
            if (games.Find(g => g.Id != id && string.Equals(g.Current.Title, title, StringComparison.OrdinalIgnoreCase)) is { } same)
                return LibraryAnswer.Refused($"There is a game called {same.Current.Title} already. Give this one another title, or update that one.");
            foreach (var (hash, file) in own) _database.AddFile(hash, file.Type, file.Bytes, DateTime.UtcNow);
            var absent = ready.Files.Concat(ready.Draft.Pictures).Distinct().Where(h => !_database.HasFile(h)).ToList();
            if (absent.Count > 0) return new LibraryAnswer(LibraryAnswerEnum.FilesMissing, Missing: absent);
            if (WrongFiles(ready) is { } wrong) return LibraryAnswer.Refused(wrong);

            var at = DateTime.UtcNow;
            var content = Content(ready);
            if (there?.Current.Content == content && there.Everyone == everyone)
                return LibraryAnswer.Refused("Nothing is different from the one in the Library.");
            var called = id ?? FreeId(title, games.Select(g => g.Id).ToHashSet());
            if (there == null)
            {
                _database.NotRemoved(called);
                _database.AddGame(called, everyone, $"{at:yyyy-MM-dd}");
            }

            if (there?.Current.Content != content)
            {
                var number = _database.AddVersion(called, ready, VersionSourceEnum.Owner, AppVersion.Now, content, at);
                _database.SetCurrent(called, number);
                _database.SetOffered(called, null);
                _database.Note(at, there == null ? "added" : "updated", called, title, number);
            }

            _database.SetEveryone(called, everyone);
            return new LibraryAnswer(LibraryAnswerEnum.Done, Text: called);
        });
    }

    /// <summary>Everyone sees the game, or only the owner.</summary>
    public LibraryAnswer Show(string id, bool everyone) => Of(id, game =>
    {
        if (game.Everyone == everyone) return Done(id);
        _database.SetEveryone(id, everyone);
        _database.Note(DateTime.UtcNow, everyone ? "shown" : "hidden", id, game.Current.Title, game.Current.Number);
        return Done(id);
    });

    /// <summary>One of the game's versions becomes the one that is played: an earlier one, or the one the app brought.</summary>
    public LibraryAnswer Use(string id, int number, int? basedOn)
    {
        if (Closed is { } closed) return new LibraryAnswer(LibraryAnswerEnum.Closed, closed);
        if (Text(id, number) is not { } text) return new LibraryAnswer(LibraryAnswerEnum.NotFound);
        if (LibraryGate.WhyNot(text) is { } why) return LibraryAnswer.Refused($"That version doesn't work with this app any more. {why}");
        return Of(id, game =>
        {
            if (game.Versions.All(v => v.Number != number)) return new LibraryAnswer(LibraryAnswerEnum.NotFound);
            if (basedOn != game.Current.Number) return new LibraryAnswer(LibraryAnswerEnum.ChangedMeanwhile, Game: game);
            _database.SetCurrent(id, number);
            if (game.Offered == number) _database.SetOffered(id, null);
            _database.Note(DateTime.UtcNow, "put back", id, game.Current.Title, number);
            return Done(id);
        });
    }

    /// <summary>The owner keeps their own version; the one the app brought stays among the others.</summary>
    public LibraryAnswer KeepMine(string id) => Of(id, _ =>
    {
        _database.SetOffered(id, null);
        return Done(id);
    });

    /// <summary>A game only the owner sees goes for good, with every version. A copy of the database is made first.</summary>
    public LibraryAnswer Remove(string id) => Of(id, game =>
    {
        if (game.Everyone) return LibraryAnswer.Refused("Everyone sees this game. Hide it first (Only me).");
        _database.Remove(id, DateTime.UtcNow);
        _database.Note(DateTime.UtcNow, "deleted", id, game.Current.Title, null);
        return new LibraryAnswer(LibraryAnswerEnum.Done);
    }, copyFirst: true);

    public LibraryAnswer NoticeRead() => Change(() =>
    {
        _database.SetMeta("notice", null);
        Notice = null;
        return new LibraryAnswer(LibraryAnswerEnum.Done);
    }, look: false);

    private static LibraryAnswer Done(string id) => new(LibraryAnswerEnum.Done, Text: id);

    private LibraryAnswer Of(string id, Func<LibraryGame, LibraryAnswer> work, bool copyFirst = false) =>
        Change(() => _database.Games().Find(g => g.Id == id) is { } game ? work(game) : new LibraryAnswer(LibraryAnswerEnum.NotFound), copyFirst: copyFirst);

    /// <summary>One change after the other; each happens whole or not at all. (An answer's text is the id of the game it was about.)</summary>
    private LibraryAnswer Change(Func<LibraryAnswer> work, bool look = true, bool copyFirst = false)
    {
        lock (_sync)
        {
            if (Closed is { } closed) return new LibraryAnswer(LibraryAnswerEnum.Closed, closed);
            try
            {
                if (copyFirst) Copy(_database);
                LibraryAnswer answer = null!;
                _database.Together(() =>
                {
                    answer = work();
                    if (look && answer.Kind == LibraryAnswerEnum.Done) _database.OpenFiles();
                });
                if (!look || answer.Kind != LibraryAnswerEnum.Done) return answer;
                _now = Look();
                Copy(_database);
                return answer with { Text = null, Game = answer.Text == null ? null : _now.Games.GetValueOrDefault(answer.Text) };
            }
            catch (SqliteException e) when (e.SqliteErrorCode == 13)
            {
                _log.LogError(e, "The Library's disk is full");
                return new LibraryAnswer(LibraryAnswerEnum.Closed, "The server's disk is full, so nothing was changed.");
            }
            catch (SqliteException e)
            {
                if (SqliteFile.IsDamage(e)) Close(Broken, e);
                else _log.LogError(e, "A change of the Library failed");
                return new LibraryAnswer(LibraryAnswerEnum.Closed, Closed ?? "The Library could not be written, so nothing was changed.");
            }
        }
    }

    // ---- Sign-ins are kept here too, so they last over a new version of the app ----

    /// <summary>False: the database couldn't do it (a full disk). Whoever asks has to live with that.</summary>
    internal bool Try(Action<LibraryDatabase> work)
    {
        lock (_sync)
        {
            try
            {
                work(_database);
                return true;
            }
            catch (SqliteException e)
            {
                _log.LogError(e, "The Library's database could not keep a sign-in");
                return false;
            }
        }
    }

    // ---- Copies ----

    private void Copy(LibraryDatabase database)
    {
        if (_folder == null) return;
        try
        {
            var path = Path.Combine(Copies, $"library-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.db");
            database.CopyTo(path + ".part");
            if (!LibraryDatabase.IsWhole(path + ".part"))
            {
                // (a damaged copy must not push the good ones out)
                System.IO.File.Delete(path + ".part");
                Close(Broken, null);
                return;
            }

            System.IO.File.Move(path + ".part", path, true);
            foreach (var half in Directory.GetFiles(Copies, "*.part")) System.IO.File.Delete(half);
            var older = AllCopies().Skip(NewestCopies).GroupBy(c => Stamp(c).Date).Select(day => day.First()).Take(MostCopies - NewestCopies).ToHashSet();
            foreach (var copy in AllCopies().Skip(NewestCopies).Where(c => !older.Contains(c))) System.IO.File.Delete(copy);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            // (the change itself is safe in the database)
            _log.LogError(e, "No copy of the Library could be made");
        }
    }

    /// <summary>When the newest copy was made (null: there is none).</summary>
    public DateTime? LastCopy => _folder != null && NewestCopy() is { } copy ? Stamp(copy) : null;

    private List<string> AllCopies() => Directory.Exists(Copies)
        ? Directory.GetFiles(Copies, "library-*.db").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList()
        : new();

    private string? NewestCopy(string? before = null) =>
        AllCopies().FirstOrDefault(c => before == null || string.CompareOrdinal(Path.GetFileName(c), Path.GetFileName(before)) < 0);

    private static DateTime Stamp(string copy) =>
        DateTime.TryParseExact(Path.GetFileNameWithoutExtension(copy)["library-".Length..], "yyyyMMdd-HHmmss-fff", null,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var at) ? at : DateTime.MinValue;

    // ---- Helpers ----

    private LibrarySnapshot Look()
    {
        var games = _database.Games().ToDictionary(g => g.Id);
        var mark = new StringBuilder();
        foreach (var game in games.Values.OrderBy(g => g.Id, StringComparer.Ordinal))
            mark.Append(game.Id).Append(game.Everyone).Append(game.Current.Number).Append(game.Current.Content).Append('\n');
        return new LibrarySnapshot(games, _database.FilesForEveryone(), Hash(Encoding.UTF8.GetBytes(mark.ToString()))[..16]);
    }

    /// <summary>What a version is, as one hash: the game and its words. The same content is the same version.</summary>
    internal static string Content(LibraryReady ready)
    {
        var draft = ready.Draft;
        return Hash(Encoding.UTF8.GetBytes(string.Join('\n', ready.Json, draft.Title, draft.Description, string.Join(',', draft.Tags), string.Join(',', draft.Pictures))));
    }

    private string? KeepPicture(byte[] bytes)
    {
        if (GameFileType.Find(bytes) is not { } type || !GameFileType.Of(GameFiles.Picture).Contains(type)) return null;
        var hash = Hash(bytes);
        _database.AddFile(hash, type, bytes, DateTime.UtcNow);
        return hash;
    }

    /// <summary>
    /// The game with every file of its own named by its hash. A file of the app (assets/game-files/...) is taken into the
    /// database, so the game no longer depends on which version of the app runs.
    /// </summary>
    private (LibraryDraft? Draft, Dictionary<string, KeptFile> Files, string? Wrong) WithFiles(LibraryDraft draft)
    {
        var game = (JsonObject)draft.Game.DeepClone();
        var found = new Dictionary<string, KeptFile>();
        foreach (var (key, file) in FilesIn(game))
        {
            if (file["src"] is not JsonValue address || !address.TryGetValue<string>(out var src))
            {
                // What the game says of a file is what the file is: a room takes in only one of the size that was told
                if (file["hash"] is JsonValue own && own.TryGetValue<string>(out var kept) && Facts(kept) is { } facts) (file["size"], file["type"]) = (facts.Size, facts.Type);
                continue;
            }

            if (_shipped.File(src) is not { } bytes || GameFileType.Find(bytes) is not { } type)
                return (null, found, $"The file \"{file["name"] ?? key}\" isn't in this version of the app.");
            var hash = Hash(bytes);
            found[hash] = new KeptFile(bytes, type);
            file.Remove("src");
            (file["hash"], file["size"], file["type"]) = (hash, bytes.Length, type);
        }

        return (draft with { Game = game }, found, null);
    }

    private (string Type, int Size)? Facts(string hash)
    {
        lock (_sync) return _database.FileFacts(hash);
    }

    /// <summary>The files the game names, those of its ways to play too.</summary>
    private static List<(string Id, JsonObject File)> FilesIn(JsonObject game) =>
        new[] { game["files"] }.Concat((game["variants"] as JsonArray ?? new JsonArray()).Select(v => (v as JsonObject)?["changes"] is JsonObject changes ? changes["files"] : null))
            .OfType<JsonObject>().SelectMany(list => list.ToList()).Where(f => f.Value is JsonObject).Select(f => (f.Key, (JsonObject)f.Value!)).ToList();

    /// <summary>Why the files as they are here don't fit what the game says of them (null: they do).</summary>
    private string? WrongFiles(LibraryReady ready)
    {
        foreach (var hash in ready.Draft.Pictures)
        {
            var (type, size) = _database.FileFacts(hash)!.Value;
            if (!GameFileType.Of(GameFiles.Picture).Contains(type)) return "One of the game's pictures is no picture.";
            if (size > LibraryGate.MaxPictureBytes) return $"One of the game's pictures is too big ({LibraryGate.MaxPictureBytes / 1000} KB at most).";
        }

        var files = FilesIn(ready.Draft.Game);
        if (files.Count > GameFiles.MaxFiles * 2) return $"A game has {GameFiles.MaxFiles} files at most.";
        var total = 0L;
        var counted = new HashSet<string>();
        foreach (var (id, file) in files)
        {
            if (file["hash"] is not JsonValue value || !value.TryGetValue<string>(out var hash) || _database.FileFacts(hash) is not { } facts) continue;
            var (name, kind) = ($"{file["name"] ?? id}", $"{file["kind"]}");
            if (GameFiles.LimitOf(kind) is not { } limit || !GameFileType.Of(kind).Contains(facts.Type)) return $"The file \"{name}\" is no {kind}.";
            if (facts.Size > limit.Bytes) return $"The file \"{name}\" is too big ({GameFiles.Megabytes(limit.Bytes)} at most).";
            if (counted.Add(hash)) total += facts.Size;
        }

        return total > GameFiles.MaxTotal ? $"The game's files together may have {GameFiles.Megabytes(GameFiles.MaxTotal)}." : null;
    }

    /// <summary>A card picture of the app the game names and this version doesn't have.</summary>
    private string? MissingPicture(JsonObject game) =>
        CardPicture().Matches(game.ToJsonString()).Select(m => m.Value).Distinct().FirstOrDefault(address => !_shipped.Has(address));

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>"Crown &amp; Sabotage": crown-sabotage, and crown-sabotage-2 when that is taken.</summary>
    private static string FreeId(string title, IReadOnlySet<string> taken)
    {
        var slug = NotSlug().Replace(title.ToLowerInvariant(), "-").Trim('-');
        slug = slug.Length > 0 ? slug[..Math.Min(slug.Length, 60)].TrimEnd('-') : "game";
        var id = slug;
        for (var n = 2; taken.Contains(id); n++) id = $"{slug}-{n}";
        return id;
    }

    public void Dispose()
    {
        lock (_sync) _database.Dispose();
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    [GeneratedRegex(@"assets/cards/[a-z0-9_\-]+(/[a-z0-9_\-]+)*\.(svg|png|jpg|webp)")]
    private static partial Regex CardPicture();
}

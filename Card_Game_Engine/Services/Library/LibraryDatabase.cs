using System.Globalization;
using System.Text.Json;
using Card_Game_Engine.Engine.Files;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services.Library;

/// <summary>v0.62: the Library's SQLite file. It knows tables and rows, nothing of what is allowed (<see cref="LibraryStore"/>).</summary>
public sealed class LibraryDatabase : SqliteFile
{
    /// <summary>The number of this format. A higher one only ever adds: see <see cref="ReadableFrom"/>.</summary>
    public const int Format = 1;

    /// <summary>The oldest format number whose app can still read a file written by this one (kept in the file).</summary>
    private const int ReadableFrom = 1;

    private LibraryDatabase(SqliteConnection connection) : base(connection) { }

    protected override string What => "The Library's database";

    public static LibraryDatabase InMemory() => Open(InMemoryAddress, c => new LibraryDatabase(c));

    /// <summary>Opens a file (or makes a new one). Throws when it is damaged or from an app this one can't follow.</summary>
    public static LibraryDatabase At(string path) => Open(AddressOf(path), c => new LibraryDatabase(c));

    protected override void Prepare()
    {
        var format = FormatNow;
        if (format > Format && int.Parse(Meta("readable-from") ?? $"{format}", CultureInfo.InvariantCulture) > Format)
            throw new NotSupportedException("The Library's database was written by a newer version of the app.");
        if (format >= Format) return;
        Together(() =>
        {
            Run("""
                CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
                CREATE TABLE file (hash TEXT PRIMARY KEY, type TEXT NOT NULL, size INTEGER NOT NULL, everyone INTEGER NOT NULL, at TEXT NOT NULL, bytes BLOB NOT NULL);
                CREATE TABLE game (id TEXT PRIMARY KEY, everyone INTEGER NOT NULL, current INTEGER NOT NULL, shipped TEXT, offered INTEGER, added TEXT NOT NULL);
                CREATE TABLE version (
                    game TEXT NOT NULL REFERENCES game (id) ON DELETE CASCADE, number INTEGER NOT NULL, at TEXT NOT NULL, source INTEGER NOT NULL,
                    app TEXT NOT NULL, note TEXT, title TEXT NOT NULL, description TEXT NOT NULL, tags TEXT NOT NULL, players INTEGER NOT NULL,
                    players_max INTEGER, teams INTEGER NOT NULL, pictures TEXT NOT NULL, content TEXT NOT NULL, json BLOB NOT NULL,
                    PRIMARY KEY (game, number));
                CREATE TABLE version_file (
                    game TEXT NOT NULL, number INTEGER NOT NULL, hash TEXT NOT NULL REFERENCES file (hash), PRIMARY KEY (game, number, hash),
                    FOREIGN KEY (game, number) REFERENCES version (game, number) ON DELETE CASCADE) WITHOUT ROWID;
                CREATE INDEX version_file_hash ON version_file (hash);
                CREATE TABLE removed (id TEXT PRIMARY KEY, at TEXT NOT NULL) WITHOUT ROWID;
                CREATE TABLE sign_in (token TEXT PRIMARY KEY, ends TEXT NOT NULL) WITHOUT ROWID;
                CREATE TABLE change (number INTEGER PRIMARY KEY, at TEXT NOT NULL, what TEXT NOT NULL, game TEXT, title TEXT, version INTEGER);
                """);
            SetMeta("readable-from", $"{ReadableFrom}");
            Run($"PRAGMA user_version = {Format}");
        });
    }

    // ---- Games and their versions ----

    public List<LibraryGame> Games()
    {
        var versions = Rows("""
            SELECT game, number, at, source, app, note, title, description, tags, players, players_max, teams, pictures, content
            FROM version ORDER BY game, number DESC
            """, r => (Game: r.GetString(0), Version: new LibraryVersion(r.GetInt32(1), Time(r.GetString(2)), (VersionSourceEnum)r.GetInt32(3),
                r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6), r.GetString(7), Words(r.GetString(8)), r.GetInt32(9),
                r.IsDBNull(10) ? null : r.GetInt32(10), r.GetInt32(11), Words(r.GetString(12)), r.GetString(13))))
            .ToLookup(v => v.Game, v => v.Version);
        return Rows("SELECT id, everyone, current, offered, added FROM game", r =>
        {
            var all = versions[r.GetString(0)].ToList();
            return new LibraryGame(r.GetString(0), r.GetBoolean(1), r.GetString(4), r.IsDBNull(3) ? null : r.GetInt32(3),
                all.Single(v => v.Number == r.GetInt32(2)), all);
        });
    }

    /// <summary>What the app's files brought last for this game (null: never anything).</summary>
    public string? Shipped(string game) => One("SELECT shipped FROM game WHERE id = $1", game) as string;

    public void SetShipped(string game, string content) => Run("UPDATE game SET shipped = $2 WHERE id = $1", game, content);

    public void AddGame(string id, bool everyone, string added) =>
        Run("INSERT INTO game (id, everyone, current, added) VALUES ($1, $2, 0, $3)", id, everyone, added);

    /// <summary>Adds a version and says its number. It isn't the current one yet.</summary>
    public int AddVersion(string game, LibraryReady ready, VersionSourceEnum source, string app, string content, DateTime at)
    {
        var number = Convert.ToInt32(One("SELECT COALESCE(MAX(number), 0) + 1 FROM version WHERE game = $1", game), CultureInfo.InvariantCulture);
        var draft = ready.Draft;
        Run("""
            INSERT INTO version (game, number, at, source, app, note, title, description, tags, players, players_max, teams, pictures, content, json)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15)
            """, game, number, Time(at), (int)source, app, draft.Note, draft.Title, draft.Description, JsonSerializer.Serialize(draft.Tags),
            ready.Players, ready.PlayersMax, ready.Teams, JsonSerializer.Serialize(draft.Pictures), content, Pack(ready.Json));
        foreach (var hash in ready.Files.Concat(draft.Pictures).Distinct())
            Run("INSERT INTO version_file (game, number, hash) VALUES ($1, $2, $3)", game, number, hash);
        return number;
    }

    public void SetCurrent(string game, int number) => Run("UPDATE game SET current = $2 WHERE id = $1", game, number);
    public void SetOffered(string game, int? number) => Run("UPDATE game SET offered = $2 WHERE id = $1", game, number);
    public void SetEveryone(string game, bool everyone) => Run("UPDATE game SET everyone = $2 WHERE id = $1", game, everyone);

    /// <summary>A game for everyone lets everyone fetch the files of the version they play; that stays (a room may still use them).</summary>
    public void OpenFiles() => Run("""
        UPDATE file SET everyone = 1 WHERE everyone = 0 AND hash IN (
            SELECT f.hash FROM version_file f JOIN game g ON g.id = f.game AND g.current = f.number WHERE g.everyone = 1)
        """);

    /// <summary>
    /// The game goes with all its versions, and the files nothing names any more. The ones everybody could fetch stay for a while
    /// (<see cref="ForgetFiles"/>): a room that plays the game has them only from here.
    /// </summary>
    public void Remove(string game, DateTime at)
    {
        Run("DELETE FROM game WHERE id = $1", game);
        Run("INSERT OR REPLACE INTO removed (id, at) VALUES ($1, $2)", game, Time(at));
        Run("DELETE FROM file WHERE everyone = 0 AND at <= $1 AND hash NOT IN (SELECT hash FROM version_file)", Time(at));
        Run("UPDATE file SET at = $1 WHERE everyone = 1 AND at < $1 AND hash NOT IN (SELECT hash FROM version_file)", Time(at));
    }

    public bool WasRemoved(string game) => One("SELECT 1 FROM removed WHERE id = $1", game) != null;
    public List<RemovedGame> Removed() => Rows("SELECT id, at FROM removed ORDER BY id", r => new RemovedGame(r.GetString(0), Time(r.GetString(1))));
    public void NotRemoved(string game) => Run("DELETE FROM removed WHERE id = $1", game);

    /// <summary>The game as text, packed as it is kept (Brotli): a browser takes it like that.</summary>
    public byte[]? Json(string game, int number) => One("SELECT json FROM version WHERE game = $1 AND number = $2", game, number) as byte[];

    // ---- Files ----

    public bool HasFile(string hash) => One("SELECT 1 FROM file WHERE hash = $1", hash) != null;

    public (string Type, int Size)? FileFacts(string hash) =>
        Rows("SELECT type, size FROM file WHERE hash = $1", r => ((string, int)?)(r.GetString(0), r.GetInt32(1)), hash).FirstOrDefault();

    public (KeptFile File, bool Everyone)? File(string hash) =>
        Rows("SELECT bytes, type, everyone FROM file WHERE hash = $1",
            r => ((KeptFile, bool)?)(new KeptFile((byte[])r.GetValue(0), r.GetString(1)), r.GetBoolean(2)), hash).FirstOrDefault();

    /// <summary>The pictures and sounds each version of a game names.</summary>
    public Dictionary<(string Game, int Number), List<string>> NamedFiles() =>
        Rows("SELECT game, number, hash FROM version_file ORDER BY hash", r => (Of: (r.GetString(0), r.GetInt32(1)), Hash: r.GetString(2)))
            .GroupBy(r => r.Of).ToDictionary(g => g.Key, g => g.Select(r => r.Hash).ToList());

    public HashSet<string> FilesForEveryone() => Rows("SELECT hash FROM file WHERE everyone = 1", r => r.GetString(0)).ToHashSet();

    public void AddFile(string hash, string type, byte[] bytes, DateTime at) =>
        Run("INSERT OR IGNORE INTO file (hash, type, size, everyone, at, bytes) VALUES ($1, $2, $3, 0, $4, $5)", hash, type, bytes.Length, Time(at), bytes);

    /// <summary>All files together, in bytes, of those no version names yet. (What a deleted game left waits for nothing.)</summary>
    public long WaitingFiles() => Convert.ToInt64(One("SELECT COALESCE(SUM(size), 0) FROM file WHERE everyone = 0 AND hash NOT IN (SELECT hash FROM version_file)"), CultureInfo.InvariantCulture);

    /// <summary>Files that were sent, or left by a deleted game, before this moment and that no version names.</summary>
    /// <returns>Whether there were any.</returns>
    public bool ForgetFiles(DateTime before)
    {
        Run("DELETE FROM file WHERE at <= $1 AND hash NOT IN (SELECT hash FROM version_file)", Time(before));
        return Convert.ToInt32(One("SELECT changes()"), CultureInfo.InvariantCulture) > 0;
    }

    // ---- Everything else ----

    public string? Meta(string key) => One("SELECT value FROM meta WHERE key = $1", key) as string;

    public void SetMeta(string key, string? value)
    {
        if (value == null) Run("DELETE FROM meta WHERE key = $1", key);
        else Run("INSERT INTO meta (key, value) VALUES ($1, $2) ON CONFLICT (key) DO UPDATE SET value = $2", key, value);
    }

    public void Note(DateTime at, string what, string? game, string? title, int? version) =>
        Run("INSERT INTO change (at, what, game, title, version) VALUES ($1, $2, $3, $4, $5)", Time(at), what, game, title, version);

    /// <summary>The games somebody did something with here (the app's files bringing them isn't that).</summary>
    public HashSet<string> Touched() => Rows("SELECT DISTINCT game FROM change WHERE game IS NOT NULL", r => r.GetString(0)).ToHashSet();

    /// <summary>How many games were changed after this moment (null: ever), and when the first of these changes was.</summary>
    public (int Games, DateTime? First) ChangedSince(DateTime? after) =>
        Rows("SELECT COUNT(DISTINCT game), MIN(at) FROM change WHERE at > $1", r => (r.GetInt32(0), r.IsDBNull(1) ? (DateTime?)null : Time(r.GetString(1))), after is { } at ? Time(at) : "").Single();

    public void AddSignIn(string token, DateTime ends) => Run("INSERT INTO sign_in (token, ends) VALUES ($1, $2)", token, Time(ends));
    public List<(string Token, DateTime Ends)> SignIns() => Rows("SELECT token, ends FROM sign_in", r => (r.GetString(0), Time(r.GetString(1))));
    public void EndSignIn(string token) => Run("DELETE FROM sign_in WHERE token = $1", token);
    public void EndAllSignIns() => Run("DELETE FROM sign_in");
    public void ForgetSignIns(DateTime now) => Run("DELETE FROM sign_in WHERE ends <= $1", Time(now));

    /// <summary>Whether this file is a database without a fault.</summary>
    public static bool IsWhole(string path)
    {
        try
        {
            using var connection = new SqliteConnection(AddressOf(path, readOnly: true));
            connection.Open();
            return new LibraryDatabase(connection).IsWhole();
        }
        catch (SqliteException)
        {
            return false;
        }
    }
}

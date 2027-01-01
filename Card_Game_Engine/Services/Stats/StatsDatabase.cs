using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services.Stats;

/// <summary>How a game that was started came to its end.</summary>
public enum PlayEndEnum
{
    /// <summary>It is still being played.</summary>
    Running = 0,

    /// <summary>The game said it is over (End Game).</summary>
    Finished = 1,

    /// <summary>Everybody left, or the host started it again or took another game before it was over.</summary>
    Left = 2,

    /// <summary>The server was stopped meanwhile.</summary>
    Cut = 3,
}

/// <summary>How far somebody came in one visit.</summary>
public enum StepEnum
{
    Page = 0,
    Room = 1,
    Start = 2,
    End = 3,
}

/// <summary>How much was going on in the app at one moment (or at most, over a longer time).</summary>
public sealed record Moment(long At, int People, int Rooms, int Playing, int Building, int Chats);

/// <param name="Before">When this browser was here the time before, to the hour (null: never).</param>
public sealed record VisitRow(long Id, long At, long? Before, bool Phone);

/// <param name="Made">The row of the game somebody made (null: a ready-made one).</param>
public sealed record PlayRow(long Id, long At, string Title, string Source, string? Library, string? Way, int People, int Bots, long? Made = null);

/// <summary>The text of a game somebody made and what is known of it.</summary>
/// <param name="Json">The text, packed (null: too big to keep).</param>
/// <param name="Pictures">How many pictures of its own it has; they are not kept.</param>
/// <param name="Errors">What the checker says (null: it couldn't look).</param>
public sealed record GameRow(string Hash, byte[]? Json, int Length, int Players, int Cards, int Rules, int Ways, int Pictures, int Sounds, int? Errors, int? Warnings, IReadOnlyList<string> Findings);

public sealed record MadeRow(long Id, long At, string Title, string Source, string? Library, long? Chat = null);

/// <summary>A game somebody made, for the list.</summary>
/// <param name="Rooms">In how many rooms it was put together.</param>
public sealed record MadeGame(string Hash, long First, long At, string Title, string Source, string? Library, long? Chat, bool Kept, int Players, int Cards, int Rules, int Ways, int Pictures, int Sounds,
    int? Errors, int? Warnings, IReadOnlyList<string> Findings, int Rooms, int Played, int Finished);

/// <summary>How an answer of the AI came to its end.</summary>
public enum AnswerEndEnum
{
    Whole = 0,

    /// <summary>It reached the longest reply the model may write.</summary>
    TooLong = 1,

    /// <summary>The person pressed Stop or left.</summary>
    Stopped = 2,
    Failed = 3,
}

/// <summary>One request to the AI and its answer. Nothing says who wrote it.</summary>
/// <param name="Phase">What was asked for ("gathering", "generating", ...).</param>
/// <param name="Said">What the person wrote (null: the app asked by itself).</param>
/// <param name="Sent">The message the AI was sent for it, packed: the person's words with the game and what the app adds.</param>
/// <param name="Reply">All the AI answered, packed.</param>
/// <param name="Game">The answer holds a game.</param>
/// <param name="Payer">Whose key paid: "own" (the person's) or "ours" (null: a provider without one). Never the key.</param>
/// <param name="Usage">What the provider told of the model and its tokens.</param>
/// <param name="Mark">A random number only the page that asked is told: with it, it can say whether the answer helped.</param>
public sealed record AnswerRow(long Id, long Chat, long At, double Seconds, string Phase, string Provider, string? Payer, Models.Ai.AiUsage Usage, AnswerEndEnum End, bool Game, string? Error, string? Said,
    byte[]? Sent, byte[]? Reply, long? Mark = null, ThumbRow? Thumb = null);

/// <summary>Whether an answer helped.</summary>
/// <param name="Reasons">Why it didn't (AnswerThumbs.Reasons). <paramref name="Note"/>: in the person's own words.</param>
public sealed record ThumbRow(long At, bool Up, IReadOnlyList<string> Reasons, string? Note);

/// <summary>How many answers of one AI helped, and how many didn't: those somebody gave a thumb.</summary>
public sealed record HelpfulCount(string Provider, string? Model, int Up, int Down);

/// <summary>A saved chat, for the list.</summary>
/// <param name="Until">When its last answer ended.</param>
/// <param name="Said">How many messages the person wrote. <paramref name="Answers"/> counts all requests, also those of the app itself.</param>
/// <param name="Game">A game came out of it. <paramref name="Hash"/> and <paramref name="Title"/>: the one that was put at a table last.</param>
/// <param name="Failed">Its last answer failed.</param>
/// <param name="First">How the person began.</param>
/// <param name="Up">So many of its answers were said to be helpful, <paramref name="Down"/>: not helpful.</param>
public sealed record SavedChat(long Id, long At, long Until, int Said, int Answers, int Failures, string Provider, string? Model, string? Payer, long? In, long? Out, long? CacheWritten, long? CacheRead,
    bool Game, bool Failed, string? Hash, string? Title, int Played, string? First, int Up, int Down);

/// <param name="App">The version of the app it was written in.</param>
public sealed record NoteRow(long Id, long At, string Text, string Page, string? Game, bool Phone, string App, bool Done);

public sealed record ProblemRow(long Id, string Mark, string Kind, string Text, string? Detail, string? Game, string? Library, long First, long Last, int Times, bool Done);

/// <summary>What was played of one game: how often, how it ended, how long a finished one took, and with whom.</summary>
public sealed record PlayedGame(string Title, bool Library, int Started, int Finished, int Left, double? Seconds, int Friends, int Bots);

/// <summary>What people did in a time.</summary>
/// <param name="Steps">How many visits came at least so far: the page, a room, a game started, a game ended.</param>
public sealed record PeopleCount(int Visits, int People, int New, int Phones, int Built, int[] Steps);

/// <summary>
/// v0.62: what happens in the app, for its owner's page: numbers, never a name. (v0.63: only who learns with Sam is kept by name, in a
/// table of its own that nothing else points to, and after the page has said so.) A file of its own beside the Library's, because it is
/// written all the time and must never hurt the Library. Every time in it is in seconds since 1970 (UTC).
/// </summary>
public sealed class StatsDatabase : SqliteFile
{
    /// <summary>
    /// What each version of the format adds, in order. A step only ever adds a table or a column that may be empty, so an earlier
    /// version of the app can go on with the file of a later one (going back to it after a bad push).
    /// </summary>
    private static readonly string[] Steps =
    {
        """
        CREATE TABLE setting (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
        CREATE TABLE sample (
            span INTEGER NOT NULL, at INTEGER NOT NULL, people INTEGER NOT NULL, rooms INTEGER NOT NULL, playing INTEGER NOT NULL,
            building INTEGER NOT NULL, chats INTEGER NOT NULL, PRIMARY KEY (span, at)) WITHOUT ROWID;
        CREATE TABLE visit (
            id INTEGER PRIMARY KEY, at INTEGER NOT NULL, before INTEGER, phone INTEGER NOT NULL, step INTEGER NOT NULL DEFAULT 0,
            hosted INTEGER NOT NULL DEFAULT 0, built INTEGER NOT NULL DEFAULT 0, seconds INTEGER NOT NULL DEFAULT 0);
        CREATE INDEX visit_at ON visit (at);
        CREATE TABLE room (id INTEGER PRIMARY KEY, at INTEGER NOT NULL, seconds INTEGER, people INTEGER NOT NULL DEFAULT 1, games INTEGER NOT NULL DEFAULT 0);
        CREATE INDEX room_at ON room (at);
        CREATE TABLE play (
            id INTEGER PRIMARY KEY, at INTEGER NOT NULL, room INTEGER NOT NULL, title TEXT NOT NULL, source TEXT NOT NULL, library TEXT, way TEXT,
            people INTEGER NOT NULL, bots INTEGER NOT NULL, state INTEGER NOT NULL DEFAULT 0, seconds INTEGER);
        CREATE INDEX play_at ON play (at);
        """,
        // The games people made: each text once ("game"), and each time one was put together in a room ("made"). And what went wrong.
        """
        CREATE TABLE game (
            hash TEXT PRIMARY KEY, first INTEGER NOT NULL, json BLOB, length INTEGER NOT NULL, players INTEGER NOT NULL, cards INTEGER NOT NULL, rules INTEGER NOT NULL,
            ways INTEGER NOT NULL, pictures INTEGER NOT NULL, sounds INTEGER NOT NULL, errors INTEGER, warnings INTEGER, findings TEXT NOT NULL);
        CREATE TABLE made (id INTEGER PRIMARY KEY, at INTEGER NOT NULL, hash TEXT NOT NULL, title TEXT NOT NULL, source TEXT NOT NULL, library TEXT, chat INTEGER);
        CREATE INDEX made_hash ON made (hash);
        CREATE INDEX made_at ON made (at);
        ALTER TABLE play ADD COLUMN made INTEGER;
        CREATE INDEX play_made ON play (made);
        CREATE TABLE problem (
            id INTEGER PRIMARY KEY, mark TEXT NOT NULL UNIQUE, kind TEXT NOT NULL, text TEXT NOT NULL, detail TEXT, game TEXT, library TEXT,
            first INTEGER NOT NULL, last INTEGER NOT NULL, times INTEGER NOT NULL, done INTEGER NOT NULL DEFAULT 0);
        """,
        // The chats with the AI, one row for each answer (what is big comes last, so a list doesn't read it). "chat" is a random number.
        """
        CREATE TABLE answer (
            id INTEGER PRIMARY KEY, chat INTEGER NOT NULL, at INTEGER NOT NULL, seconds REAL NOT NULL, phase TEXT NOT NULL, provider TEXT NOT NULL, model TEXT, payer TEXT,
            tokens_in INTEGER, tokens_out INTEGER, cache_written INTEGER, cache_read INTEGER, state INTEGER NOT NULL, game INTEGER NOT NULL, error TEXT, said TEXT, sent BLOB, reply BLOB);
        CREATE INDEX answer_chat ON answer (chat, at);
        CREATE INDEX made_chat ON made (chat);
        """,
        // What people write to the owner ("Send a note").
        """
        CREATE TABLE note (
            id INTEGER PRIMARY KEY, at INTEGER NOT NULL, text TEXT NOT NULL, page TEXT NOT NULL, game TEXT, phone INTEGER NOT NULL, app TEXT NOT NULL,
            done INTEGER NOT NULL DEFAULT 0);
        """,
        // Room for whose it is, once testers sign in. There are no accounts yet: always empty.
        """
        ALTER TABLE note ADD COLUMN account INTEGER;
        ALTER TABLE answer ADD COLUMN account INTEGER;
        """,
        // Whether an answer helped, one row for each that has a thumb. It goes with its answer, also when an earlier version of the app deletes that.
        """
        ALTER TABLE answer ADD COLUMN mark INTEGER;
        CREATE INDEX answer_mark ON answer (mark);
        CREATE TABLE thumb (
            answer INTEGER PRIMARY KEY REFERENCES answer (id) ON DELETE CASCADE, at INTEGER NOT NULL, up INTEGER NOT NULL, reasons TEXT NOT NULL, note TEXT);
        """,
        // Who learns with Sam, one row for each browser (its random number), and how far they came. earlier: other names used there, one on each line.
        """
        CREATE TABLE learner (
            id TEXT PRIMARY KEY, name TEXT, first INTEGER NOT NULL, last INTEGER NOT NULL, chapter TEXT NOT NULL, step INTEGER NOT NULL, steps INTEGER NOT NULL,
            finished TEXT NOT NULL, earlier TEXT NOT NULL DEFAULT '') WITHOUT ROWID;
        """,
    };

    private StatsDatabase(SqliteConnection connection) : base(connection) { }

    protected override string What => "The file of the numbers";

    public static StatsDatabase InMemory() => Open(InMemoryAddress, c => new StatsDatabase(c));

    /// <summary>What is deleted is written over, so it is really gone, and its room is used again.</summary>
    public static StatsDatabase At(string path) => Open(AddressOf(path), c => new StatsDatabase(c), "PRAGMA auto_vacuum = INCREMENTAL; PRAGMA secure_delete = ON; ");

    protected override void Prepare()
    {
        for (var format = FormatNow; format < Steps.Length; format++)
        {
            var next = format;
            Together(() =>
            {
                Run(Steps[next]);
                Run($"PRAGMA user_version = {next + 1}");
            });
        }
    }

    // ---- Switches ----

    public string? Setting(string key) => One("SELECT value FROM setting WHERE key = $1", key) as string;

    public void Set(string key, string value) => Run("INSERT INTO setting (key, value) VALUES ($1, $2) ON CONFLICT (key) DO UPDATE SET value = $2", key, value);

    // ---- What happens ----

    private const int Minute = 1, Hour = 60;

    public void Add(Moment now) => Run("INSERT OR REPLACE INTO sample (span, at, people, rooms, playing, building, chats) VALUES ($1, $2, $3, $4, $5, $6, $7)",
        Minute, now.At, now.People, now.Rooms, now.Playing, now.Building, now.Chats);

    public void Add(VisitRow visit) => Run("INSERT INTO visit (id, at, before, phone) VALUES ($1, $2, $3, $4)", visit.Id, visit.At, visit.Before, visit.Phone);

    /// <summary>How far the visit came, and how long it lasted until now.</summary>
    public void Visit(long id, StepEnum step, bool hosted, bool built, int seconds) =>
        Run("UPDATE visit SET step = MAX(step, $2), hosted = MAX(hosted, $3), built = MAX(built, $4), seconds = $5 WHERE id = $1", id, (int)step, hosted, built, seconds);

    public void AddRoom(long id, long at) => Run("INSERT INTO room (id, at) VALUES ($1, $2)", id, at);

    public void RoomClosed(long id, int seconds, int people, int games) =>
        Run("UPDATE room SET seconds = $2, people = $3, games = $4 WHERE id = $1", id, seconds, people, games);

    public void Add(PlayRow play, long room) =>
        Run("INSERT INTO play (id, at, room, title, source, library, way, people, bots, made) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)",
            play.Id, play.At, room, play.Title, play.Source, play.Library, play.Way, play.People, play.Bots, play.Made);

    public void PlayIs(long id, PlayEndEnum state, int seconds, int people, int bots) =>
        Run("UPDATE play SET state = $2, seconds = $3, people = $4, bots = $5 WHERE id = $1", id, (int)state, seconds, people, bots);

    /// <summary>Games the last run of the server left behind.</summary>
    public void CutPlays() => Run("UPDATE play SET state = $1 WHERE state = $2", (int)PlayEndEnum.Cut, (int)PlayEndEnum.Running);

    // ---- To look at ----

    /// <summary>The most at once in each stretch of <paramref name="step"/> seconds. A stretch without a server isn't there.</summary>
    public List<Moment> Curve(long from, long to, int step) => Rows(
        """
        SELECT at / $3 * $3, MAX(people), MAX(rooms), MAX(playing), MAX(building), MAX(chats) FROM sample
        WHERE at >= $1 AND at < $2 GROUP BY 1 ORDER BY 1
        """, r => new Moment(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5)), from, to, step);

    /// <summary>A visit counts as another person when that browser's last visit lies before the time looked at.</summary>
    public PeopleCount People(long from, long to) => Rows(
        """
        SELECT COUNT(*), SUM(before IS NULL OR before < $1), SUM(before IS NULL), SUM(phone), SUM(built), SUM(step >= 1), SUM(step >= 2), SUM(step >= 3)
        FROM visit WHERE at >= $1 AND at < $2
        """, r =>
        {
            int At(int i) => r.IsDBNull(i) ? 0 : r.GetInt32(i);
            return new PeopleCount(At(0), At(1), At(2), At(3), At(4), new[] { At(0), At(5), At(6), At(7) });
        }, from, to).Single();

    public int RoomsMade(long from, long to) => (int)Number("SELECT COUNT(*) FROM room WHERE at >= $1 AND at < $2", from, to);

    public List<PlayedGame> Played(long from, long to, int most) => Rows(
        """
        SELECT MAX(title), library IS NOT NULL, COUNT(*), SUM(state = 1), SUM(state >= 2), AVG(CASE WHEN state = 1 THEN seconds END), SUM(people > 1), SUM(people <= 1 AND bots > 0)
        FROM play WHERE at >= $1 AND at < $2 GROUP BY COALESCE(library, LOWER(title)), library IS NOT NULL ORDER BY COUNT(*) DESC, MAX(at) DESC LIMIT $3
        """, r => new PlayedGame(r.GetString(0), r.GetBoolean(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.IsDBNull(5) ? null : r.GetDouble(5), r.GetInt32(6), r.GetInt32(7)), from, to, most);

    /// <summary>When the first thing was counted (null: nothing yet).</summary>
    public long? Since() => One("SELECT MIN(at) FROM (SELECT MIN(at) AS at FROM sample UNION ALL SELECT MIN(at) FROM visit)") as long?;

    // ---- Games people made ----

    /// <summary>The same game in the same room again (it was changed) takes the place of what was there before.</summary>
    public void Add(GameRow game, MadeRow made)
    {
        Run("""
            INSERT INTO game (hash, first, json, length, players, cards, rules, ways, pictures, sounds, errors, warnings, findings)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13) ON CONFLICT (hash) DO NOTHING
            """, game.Hash, made.At, game.Json, game.Length, game.Players, game.Cards, game.Rules, game.Ways, game.Pictures, game.Sounds, game.Errors, game.Warnings, JsonSerializer.Serialize(game.Findings));
        var before = One("SELECT hash FROM made WHERE id = $1", made.Id) as string;
        Run("""
            INSERT INTO made (id, at, hash, title, source, library, chat) VALUES ($1, $2, $3, $4, $5, $6, (SELECT MAX(chat) FROM answer WHERE chat = $7))
            ON CONFLICT (id) DO UPDATE SET at = $2, hash = $3, title = $4, source = $5, library = $6, chat = COALESCE(excluded.chat, chat)
            """, made.Id, made.At, game.Hash, made.Title, made.Source, made.Library, made.Chat);
        if (before != null && before != game.Hash) Run("DELETE FROM game WHERE hash = $1 AND NOT EXISTS (SELECT 1 FROM made WHERE made.hash = game.hash)", before);
    }

    public int CountMade(string? source) => (int)Number("SELECT COUNT(DISTINCT hash) FROM made WHERE $1 IS NULL OR source = $1", source);

    /// <summary>The games people made, the newest first.</summary>
    /// <param name="source">Only those made this way.</param>
    public List<MadeGame> MadeGames(int most, string? source) => Rows(
        """
        SELECT g.hash, g.first, m.at, m.title, m.source, m.library, m.chat, g.json IS NOT NULL, g.players, g.cards, g.rules, g.ways, g.pictures, g.sounds, g.errors, g.warnings, g.findings, m.rooms,
            (SELECT COUNT(*) FROM play WHERE made IN (SELECT id FROM made WHERE hash = g.hash)), (SELECT COUNT(*) FROM play WHERE state = 1 AND made IN (SELECT id FROM made WHERE hash = g.hash))
        FROM (SELECT hash, MAX(at) AS at, MAX(id) AS last, title, source, library, chat, COUNT(*) AS rooms FROM made WHERE $1 IS NULL OR source = $1 GROUP BY hash) m JOIN game g ON g.hash = m.hash
        ORDER BY m.at DESC, m.last DESC LIMIT $2
        """, r => new MadeGame(r.GetString(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3), r.GetString(4), Text(r, 5), r.IsDBNull(6) ? null : r.GetInt64(6), r.GetBoolean(7), r.GetInt32(8), r.GetInt32(9),
            r.GetInt32(10), r.GetInt32(11), r.GetInt32(12), r.GetInt32(13), r.IsDBNull(14) ? null : r.GetInt32(14), r.IsDBNull(15) ? null : r.GetInt32(15), Words(r.GetString(16)), r.GetInt32(17), r.GetInt32(18), r.GetInt32(19)),
        source, most);

    public byte[]? GameText(string hash) => One("SELECT json FROM game WHERE hash = $1", hash) as byte[];

    /// <summary>The copy goes; that somebody played it stays counted.</summary>
    public bool DeleteGame(string hash)
    {
        if (One("SELECT 1 FROM game WHERE hash = $1", hash) == null) return false;
        Run("UPDATE play SET made = NULL WHERE made IN (SELECT id FROM made WHERE hash = $1)", hash);
        Run("DELETE FROM made WHERE hash = $1", hash);
        Run("DELETE FROM game WHERE hash = $1", hash);
        return true;
    }

    // ---- Chats with the AI ----

    /// <summary>So much is kept of one chat.</summary>
    public const int MostAnswers = 400, MostChatBytes = 4_000_000;

    public void Add(AnswerRow answer)
    {
        var (answers, bytes) = Rows("SELECT COUNT(*), SUM(COALESCE(LENGTH(sent), 0) + COALESCE(LENGTH(reply), 0)) FROM answer WHERE chat = $1",
            r => (r.GetInt32(0), r.IsDBNull(1) ? 0 : r.GetInt64(1)), answer.Chat).Single();
        if (answers >= MostAnswers || bytes >= MostChatBytes) return;
        var usage = answer.Usage;
        Run("""
            INSERT INTO answer (chat, at, seconds, phase, provider, model, payer, tokens_in, tokens_out, cache_written, cache_read, state, game, error, said, sent, reply, mark)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18)
            """, answer.Chat, answer.At, answer.Seconds, answer.Phase, answer.Provider, usage.Model, answer.Payer, usage.In, usage.Out, usage.CacheWritten, usage.CacheRead, (int)answer.End, answer.Game,
            answer.Error, answer.Said, answer.Sent, answer.Reply, answer.Mark);
    }

    /// <summary>Whether an answer helped (null: nobody says so any more). False: this chat has no such answer.</summary>
    public bool Set(long chat, long mark, ThumbRow? thumb)
    {
        if (One("SELECT id FROM answer WHERE mark = $1 AND chat = $2", mark, chat) is not long answer) return false;
        if (thumb == null) Run("DELETE FROM thumb WHERE answer = $1", answer);
        else
            Run("INSERT INTO thumb (answer, at, up, reasons, note) VALUES ($1, $2, $3, $4, $5) ON CONFLICT (answer) DO UPDATE SET at = $2, up = $3, reasons = $4, note = $5",
                answer, thumb.At, thumb.Up, JsonSerializer.Serialize(thumb.Reasons), thumb.Note);
        return true;
    }

    /// <summary>How many answers of each AI helped, those with the most thumbs first. (For as long as their chats are kept.)</summary>
    public List<HelpfulCount> Helpful() => Rows(
        """
        SELECT answer.provider, answer.model, SUM(up), SUM(NOT up) FROM thumb JOIN answer ON answer.id = thumb.answer GROUP BY 1, 2 ORDER BY COUNT(*) DESC, 1, 2
        """, r => new HelpfulCount(r.GetString(0), Text(r, 1), r.GetInt32(2), r.GetInt32(3)));

    /// <summary>How a chat ended: with a game, with an answer that failed, or neither. Or: with an answer in it that didn't help, however it ended.</summary>
    public const string WithGame = "game", WithError = "failed", WithNothing = "nothing", Unhelpful = "unhelpful";

    /// <summary>The chats and what came out of them. $1: only those of which this is so.</summary>
    private const string Chats = """
        WITH one AS (
            SELECT chat, MIN(answer.at) AS at, MAX(answer.at + seconds) AS until, SUM(said IS NOT NULL) AS said, COUNT(*) AS answers, SUM(state = 3) AS failures, MAX(id) AS last, MAX(game) AS game,
                SUM(tokens_in) AS tokens_in, SUM(tokens_out) AS tokens_out, SUM(cache_written) AS cache_written, SUM(cache_read) AS cache_read,
                COUNT(CASE WHEN up THEN 1 END) AS up, COUNT(CASE WHEN NOT up THEN 1 END) AS down
            FROM answer LEFT JOIN thumb ON thumb.answer = answer.id GROUP BY chat),
        ended AS (
            SELECT one.*, answer.provider, answer.model, answer.payer, (SELECT id FROM made WHERE made.chat = one.chat ORDER BY made.at DESC, made.id DESC LIMIT 1) AS made,
                answer.state = 3 AS failed FROM one JOIN answer ON answer.id = one.last),
        found AS (
            SELECT * FROM ended WHERE $1 IS NULL OR $1 = 'unhelpful' AND down > 0 OR $1 = CASE WHEN game OR made IS NOT NULL THEN 'game' WHEN failed THEN 'failed' ELSE 'nothing' END)
        """;

    public int CountChats(string? ended) => (int)Number($"{Chats} SELECT COUNT(*) FROM found", ended);

    /// <summary>The saved chats, the newest first.</summary>
    public List<SavedChat> SavedChats(int most, string? ended) => Rows(
        $"""
        {Chats}
        SELECT found.chat, found.at, found.until, found.said, found.answers, found.failures, found.provider, found.model, found.payer, found.tokens_in, found.tokens_out, found.cache_written,
            found.cache_read, found.game OR found.made IS NOT NULL, found.failed, made.hash, made.title,
            (SELECT COUNT(*) FROM play WHERE play.made IN (SELECT id FROM made WHERE made.chat = found.chat)),
            (SELECT SUBSTR(said, 1, 300) FROM answer WHERE answer.chat = found.chat AND said IS NOT NULL ORDER BY id LIMIT 1), found.up, found.down
        FROM found LEFT JOIN made ON made.id = found.made ORDER BY found.until DESC, found.last DESC LIMIT $2
        """, r => new SavedChat(r.GetInt64(0), r.GetInt64(1), (long)r.GetDouble(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetString(6), Text(r, 7), Text(r, 8), Whole(r, 9), Whole(r, 10), Whole(r, 11),
            Whole(r, 12), r.GetBoolean(13), r.GetBoolean(14), Text(r, 15), Text(r, 16), r.GetInt32(17), Text(r, 18), r.GetInt32(19), r.GetInt32(20)), ended, most);

    /// <summary>One chat, from its first answer to its last (what the AI was sent is looked up one by one: <see cref="SentFor"/>).</summary>
    public List<AnswerRow> Chat(long chat) => Rows(
        """
        SELECT id, answer.at, seconds, phase, provider, payer, model, tokens_in, tokens_out, cache_written, cache_read, state, game, error, said, reply, thumb.at, up, reasons, note
        FROM answer LEFT JOIN thumb ON thumb.answer = answer.id WHERE chat = $1 ORDER BY id
        """, r => new AnswerRow(r.GetInt64(0), chat, r.GetInt64(1), r.GetDouble(2), r.GetString(3), r.GetString(4), Text(r, 5), new(Text(r, 6), Whole(r, 7), Whole(r, 8), Whole(r, 9), Whole(r, 10)),
            (AnswerEndEnum)r.GetInt32(11), r.GetBoolean(12), Text(r, 13), Text(r, 14), null, r.IsDBNull(15) ? null : r.GetFieldValue<byte[]>(15),
            Thumb: r.IsDBNull(16) ? null : new ThumbRow(r.GetInt64(16), r.GetBoolean(17), Words(r.GetString(18)), Text(r, 19))), chat);

    public byte[]? SentFor(long chat, long answer) => One("SELECT sent FROM answer WHERE id = $1 AND chat = $2", answer, chat) as byte[];

    /// <summary>Its words are gone, and the thumbs and notes under them; a game that came out of it stays.</summary>
    public void DeleteChat(long chat)
    {
        Run("UPDATE made SET chat = NULL WHERE chat = $1", chat);
        Run("DELETE FROM answer WHERE chat = $1", chat);
    }

    /// <summary>Chats whose last answer is from before this moment are deleted.</summary>
    public void ForgetChats(long before)
    {
        foreach (var chat in Rows("SELECT chat FROM answer GROUP BY chat HAVING MAX(at) < $1", r => r.GetInt64(0), before)) DeleteChat(chat);
    }

    private static long? Whole(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetInt64(column);

    // ---- What went wrong ----

    /// <summary>The same thing again is counted, and is open again when it was done.</summary>
    public void Add(ProblemRow problem) => Run(
        """
        INSERT INTO problem (mark, kind, text, detail, game, library, first, last, times) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
        ON CONFLICT (mark) DO UPDATE SET text = $3, detail = $4, last = $8, times = times + $9, done = 0
        """, problem.Mark, problem.Kind, problem.Text, problem.Detail, problem.Game, problem.Library, problem.First, problem.Last, problem.Times);

    /// <summary>Different problems that are kept; those that are done go first, then the oldest.</summary>
    public const int MostProblems = 500;

    public void KeepNewestProblems() => Run("DELETE FROM problem WHERE id NOT IN (SELECT id FROM problem ORDER BY done, last DESC LIMIT $1)", MostProblems);

    public List<ProblemRow> Problems() => Rows("SELECT id, mark, kind, text, detail, game, library, first, last, times, done FROM problem ORDER BY done, last DESC",
        r => new ProblemRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), Text(r, 4), Text(r, 5), Text(r, 6), r.GetInt64(7), r.GetInt64(8), r.GetInt32(9), r.GetBoolean(10)));

    public void ProblemIsDone(long id, bool done) => Run("UPDATE problem SET done = $2 WHERE id = $1", id, done);

    public int OpenProblems() => (int)Number("SELECT COUNT(*) FROM problem WHERE done = 0");

    // ---- What people write to the owner ----

    public void Add(NoteRow note) => Run("INSERT INTO note (at, text, page, game, phone, app) VALUES ($1, $2, $3, $4, $5, $6)", note.At, note.Text, note.Page, note.Game, note.Phone, note.App);

    /// <summary>Notes that are kept; those that are done go first, then the oldest.</summary>
    public const int MostNotes = 1000;

    public void KeepNewestNotes() => Run("DELETE FROM note WHERE id NOT IN (SELECT id FROM note ORDER BY done, id DESC LIMIT $1)", MostNotes);

    public List<NoteRow> Notes() => Rows("SELECT id, at, text, page, game, phone, app, done FROM note ORDER BY id DESC",
        r => new NoteRow(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), Text(r, 4), r.GetBoolean(5), r.GetString(6), r.GetBoolean(7)));

    public void NoteIsDone(long id, bool done) => Run("UPDATE note SET done = $2 WHERE id = $1", id, done);

    public void DeleteNote(long id) => Run("DELETE FROM note WHERE id = $1", id);

    public int OpenNotes() => (int)Number("SELECT COUNT(*) FROM note WHERE done = 0");

    // ---- Learn with Sam ----

    /// <summary>People that are kept; those who weren't there for the longest time go first.</summary>
    public const int MostLearners = 2000;

    /// <summary>How far somebody is now. Chapters that were finished stay finished, a name stays until there is another one, and then it is an earlier one.</summary>
    public void Save(Learner who, long at)
    {
        var before = Rows("SELECT finished, name, earlier FROM learner WHERE id = $1", r => (Finished: r.GetString(0), Name: Text(r, 1), Earlier: r.GetString(2)), who.Id).FirstOrDefault();
        Run("""
            INSERT INTO learner (id, name, first, last, chapter, step, steps, finished, earlier) VALUES ($1, $2, $3, $3, $4, $5, $6, $7, $8)
            ON CONFLICT (id) DO UPDATE SET name = COALESCE($2, name), last = $3, chapter = $4, step = $5, steps = $6, finished = $7, earlier = $8
            """, who.Id, who.Name, at, who.Chapter, who.Step, who.Steps, Learner.Both(before.Finished ?? "", who.Finished), Learner.Earlier(before.Earlier ?? "", before.Name, who.Name));
        if (before.Finished == null) Run("DELETE FROM learner WHERE id NOT IN (SELECT id FROM learner ORDER BY last DESC LIMIT $1)", MostLearners);
    }

    /// <summary>Everybody who learned with Sam, who was there last first.</summary>
    public List<LearnerRow> Learners() => Rows("SELECT id, name, first, last, chapter, step, steps, finished, earlier FROM learner ORDER BY last DESC, first DESC, id",
        r => new LearnerRow(r.GetString(0), Text(r, 1), r.GetInt64(2), r.GetInt64(3), r.GetString(4), r.GetInt32(5), r.GetInt32(6), Learner.Keys(r.GetString(7)), Learner.Names(r.GetString(8))));

    public void DeleteLearner(string id) => Run("DELETE FROM learner WHERE id = $1", id);

    // ---- Tidying up ----

    /// <summary>What is big goes (games and chats), the oldest first, until the file isn't bigger than this.</summary>
    public void MakeRoom(long most)
    {
        while (Bytes() > most)
        {
            var game = Rows("SELECT hash, MAX(at) FROM made GROUP BY hash ORDER BY 2 LIMIT 1", r => (Hash: r.GetString(0), At: r.GetInt64(1))).Cast<(string Hash, long At)?>().FirstOrDefault();
            var chat = Rows("SELECT chat, MAX(at) FROM answer GROUP BY chat ORDER BY 2 LIMIT 1", r => (Id: r.GetInt64(0), At: r.GetInt64(1))).Cast<(long Id, long At)?>().FirstOrDefault();
            if (game == null && chat == null) return;
            if (chat == null || game?.At <= chat.Value.At) DeleteGame(game!.Value.Hash); else DeleteChat(chat.Value.Id);
        }
    }

    /// <summary>One row a minute becomes one an hour, with the most of that hour.</summary>
    public void Thin(long before)
    {
        before -= before % 3600;
        Run("""
            INSERT INTO sample (span, at, people, rooms, playing, building, chats)
            SELECT $2, at / 3600 * 3600, MAX(people), MAX(rooms), MAX(playing), MAX(building), MAX(chats) FROM sample WHERE span = $3 AND at < $1 GROUP BY 2
            ON CONFLICT (span, at) DO UPDATE SET people = MAX(people, excluded.people), rooms = MAX(rooms, excluded.rooms), playing = MAX(playing, excluded.playing),
                building = MAX(building, excluded.building), chats = MAX(chats, excluded.chats)
            """, before, Hour, Minute);
        Run("DELETE FROM sample WHERE span = $2 AND at < $1", before, Minute);
    }

    /// <summary>What happened before this moment is forgotten.</summary>
    public void Forget(long before)
    {
        foreach (var table in new[] { "visit", "room", "play", "made", "note" }) Run($"DELETE FROM {table} WHERE at < $1", before);
        Run("DELETE FROM game WHERE NOT EXISTS (SELECT 1 FROM made WHERE made.hash = game.hash)");
        foreach (var table in new[] { "problem", "learner" }) Run($"DELETE FROM {table} WHERE last < $1", before);
    }

    /// <summary>How big the file is, without the room it could give back.</summary>
    public long Bytes() => Number("PRAGMA page_size") * (Number("PRAGMA page_count") - Number("PRAGMA freelist_count"));

    /// <summary>Gives room it doesn't use back to the disk.</summary>
    public void GiveBack() => Rows("PRAGMA incremental_vacuum", _ => 0);
}

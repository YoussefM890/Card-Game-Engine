using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.62: a SQLite file of the app: one connection, used by one caller at a time (its store sees to that). It knows how to run
/// a statement, nothing of what is in it. The plain journal, not WAL: WAL can't be used on a network disk, which a host's
/// volume may be. Each change is on the disk before it counts: a host may stop the app without waiting.
/// </summary>
public abstract class SqliteFile : IDisposable
{
    private readonly SqliteConnection _connection;
    private SqliteTransaction? _transaction;

    protected SqliteFile(SqliteConnection connection) => _connection = connection;

    public bool IsInMemory => _connection.DataSource == Memory;

    private const string Memory = ":memory:";

    /// <summary>So many seconds are waited for a file that another program holds (30 without this).</summary>
    private const int Patience = 5;

    /// <summary>One that is gone with the server: where there is no place to keep files.</summary>
    protected const string InMemoryAddress = "Data Source=" + Memory;

    protected static string AddressOf(string path, bool readOnly = false) =>
        new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, DefaultTimeout = Patience, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate }.ToString();

    /// <summary>Opens a file (or makes a new one). Throws when it is damaged or from an app this one can't follow.</summary>
    /// <param name="first">Settings a new file needs before anything is in it.</param>
    protected static T Open<T>(string address, Func<SqliteConnection, T> make, string first = "") where T : SqliteFile
    {
        var connection = new SqliteConnection(address);
        try
        {
            connection.Open();
            var file = make(connection);
            file.Run(first + "PRAGMA trusted_schema = OFF; PRAGMA foreign_keys = ON; PRAGMA journal_mode = DELETE; PRAGMA synchronous = FULL;");
            if (!file.IsWhole()) throw new InvalidDataException($"{file.What} is damaged.");
            file.Prepare();
            return file;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>What it is called in a message ("The Library's database").</summary>
    protected abstract string What { get; }

    /// <summary>Makes its tables, or brings those of an earlier version of the app up to date.</summary>
    protected abstract void Prepare();

    protected bool IsWhole() => One("PRAGMA quick_check(1)") is "ok";

    /// <summary>The number of the format the file is in (0: a new file).</summary>
    protected int FormatNow => Convert.ToInt32(One("PRAGMA user_version"), CultureInfo.InvariantCulture);

    /// <summary>Whether SQLite says the file itself is broken (not: full, locked, read-only).</summary>
    public static bool IsDamage(SqliteException e) => e.SqliteErrorCode is 11 or 26;

    /// <summary>All of it happens or nothing.</summary>
    public void Together(Action work)
    {
        using var transaction = _connection.BeginTransaction();
        _transaction = transaction;
        try
        {
            work();
            transaction.Commit();
        }
        finally
        {
            _transaction = null;
        }
    }

    /// <summary>A whole copy of the database in another file, also while this one is in use.</summary>
    public void CopyTo(string path)
    {
        using var copy = new SqliteConnection(AddressOf(path));
        copy.Open();
        _connection.BackupDatabase(copy);
    }

    public void Dispose() => _connection.Dispose();

    // ---- Helpers ----

    protected void Run(string sql, params object?[] values)
    {
        using var command = Command(sql, values);
        command.ExecuteNonQuery();
    }

    protected object? One(string sql, params object?[] values)
    {
        using var command = Command(sql, values);
        return command.ExecuteScalar() is { } found and not DBNull ? found : null;
    }

    protected long Number(string sql, params object?[] values) => Convert.ToInt64(One(sql, values) ?? 0, CultureInfo.InvariantCulture);

    protected List<T> Rows<T>(string sql, Func<SqliteDataReader, T> read, params object?[] values)
    {
        using var command = Command(sql, values);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }

    private SqliteCommand Command(string sql, object?[] values)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = _transaction;
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue($"${i + 1}", values[i] ?? DBNull.Value);
        return command;
    }

    protected static string? Text(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    protected static string Time(DateTime at) => at.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    protected static DateTime Time(string at) =>
        DateTime.Parse(at, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    protected static IReadOnlyList<string> Words(string json) => JsonSerializer.Deserialize<List<string>>(json) ?? new();

    public static byte[] Pack(string text)
    {
        using var packed = new MemoryStream();
        using (var brotli = new BrotliStream(packed, CompressionLevel.Optimal)) brotli.Write(Encoding.UTF8.GetBytes(text));
        return packed.ToArray();
    }

    /// <summary>The text again, or null when its bytes are damaged.</summary>
    public static string? Unpack(byte[] packed)
    {
        try
        {
            using var brotli = new BrotliStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var text = new StreamReader(brotli, Encoding.UTF8);
            return text.ReadToEnd();
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException)
        {
            return null;
        }
    }
}

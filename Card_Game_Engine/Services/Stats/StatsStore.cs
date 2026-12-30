using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services.Stats;

/// <summary>
/// v0.62: keeps what is counted. Whoever counts only lays it down and goes on at once (<see cref="Later"/>): one thread of its own writes
/// it to the file every few seconds. A file that is full, damaged, locked or missing costs numbers, never a move, a game or the
/// Library: <see cref="Problem"/> tells the owner.
/// </summary>
public sealed class StatsStore : IDisposable
{
    /// <summary>What may wait to be written: when the disk doesn't take it, the newest is lost.</summary>
    public const int MostWaiting = 5000;
    public const int MostWaitingBytes = 24_000_000;

    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(3), TryAgain = TimeSpan.FromSeconds(30), TidiesUp = TimeSpan.FromHours(1);

    /// <summary>One row a minute for so long, then one an hour.</summary>
    public static readonly TimeSpan MinutesFor = TimeSpan.FromDays(30);
    /// <summary>Visits, rooms and games, one by one. (So this month can be held against the same one a year ago.)</summary>
    public static readonly TimeSpan EachFor = TimeSpan.FromDays(400);
    /// <summary>What people wrote to the AI. (The page "What we keep" says it.)</summary>
    public static readonly TimeSpan ChatsFor = TimeSpan.FromDays(90);

    /// <summary>The file never grows over this: the oldest games and chats go first.</summary>
    public const long MostBytes = 200_000_000;

    /// <summary>So much of the disk is left to the Library: with less free, games and chats aren't kept.</summary>
    public const long LeftFree = 60_000_000;

    private const string DiskIsTight = "The disk is almost full, so games and chats of people aren't kept now. Numbers still are.";

    private const string CantBeWritten = "The numbers can't be written (is the disk full?), so what happens now isn't kept.";

    private readonly record struct Work(Action<StatsDatabase> Write, int Bytes);

    private readonly object _sync = new(); // the database, and all below it but the queue
    private readonly string? _folder;
    private readonly ILogger _log;
    private readonly TimeProvider _clock;
    private readonly Thread _writer;
    private readonly ManualResetEventSlim _stop = new();
    private StatsDatabase? _database;
    private DateTimeOffset _notBefore, _tidied;

    private readonly Queue<Work> _waiting = new(); // (under a lock of its own: nobody who counts waits for the disk)
    private long _waitingBytes;
    private long _lost;

    /// <summary>What the owner should know about the file (null: all is well).</summary>
    public string? Problem { get; private set; }

    /// <summary>So many things were not kept since the server started.</summary>
    public long Lost => Interlocked.Read(ref _lost);

    private Action<StatsDatabase>? _asks;

    /// <param name="folder">Where the file lives; null: there is no place for one, and the numbers are gone with the server.</param>
    public StatsStore(string? folder, ILogger<StatsStore> log, TimeProvider? clock = null)
    {
        (_folder, _log, _clock) = (folder, log, clock ?? TimeProvider.System);
        FreeSpace = DiskFree;
        _writer = new Thread(Write) { IsBackground = true, Name = "stats", Priority = ThreadPriority.BelowNormal };
    }

    /// <summary>Opens the file, beside the start of the server.</summary>
    public void Start() => _writer.Start();

    private DateTimeOffset Now => _clock.GetUtcNow();

    /// <summary>What a file is asked as soon as it is open (the switches): now when it is already, and again when a new one takes the place of a damaged one.</summary>
    public void WhenOpen(Action<StatsDatabase> ask)
    {
        lock (_sync)
        {
            _asks += ask;
            if (_database == null) return;
            try
            {
                ask(_database);
            }
            catch (SqliteException e)
            {
                Failed(e);
            }
        }
    }

    // ---- Laying down ----

    /// <summary>To be written in a moment. Never waits and never fails.</summary>
    /// <param name="bytes">About how much it holds in memory until then.</param>
    public bool Later(Action<StatsDatabase> write, int bytes = 200)
    {
        lock (_waiting)
        {
            if (_waiting.Count < MostWaiting && _waitingBytes + bytes <= MostWaitingBytes && !_stop.IsSet)
            {
                _waiting.Enqueue(new Work(write, bytes));
                _waitingBytes += bytes;
                return true;
            }
        }

        Interlocked.Increment(ref _lost);
        return false;
    }

    /// <summary>Something big (a game, a chat): not kept while the disk is almost full, and older ones make room for it.</summary>
    public bool LaterBig(Action<StatsDatabase> write, int bytes)
    {
        if (!HasRoom()) return false;
        return Later(d =>
        {
            write(d);
            d.MakeRoom(MostBytes);
        }, bytes);
    }

    /// <summary>How much of the disk is free (null: nobody can tell). A test says something else.</summary>
    public Func<long?> FreeSpace { get; set; }

    private bool HasRoom()
    {
        var tight = FreeSpace() is { } free && free < LeftFree;
        if (tight) Problem ??= DiskIsTight;
        else if (Problem == DiskIsTight) Problem = null;
        return !tight;
    }

    private long? DiskFree()
    {
        try
        {
            return _folder == null ? null : new DriveInfo(Path.GetFullPath(_folder)).AvailableFreeSpace;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // ---- Looking and changing (the owner's page) ----

    /// <summary>Looks something up, with all that was laid down before. Default when the file can't be read.</summary>
    public T? Read<T>(Func<StatsDatabase, T> look)
    {
        lock (_sync)
        {
            if (_stop.IsSet) return default;
            try
            {
                WriteWaiting(again: false);
                return look(Database());
            }
            catch (Exception e) when (e is SqliteException or InvalidDataException or InvalidCastException or IOException)
            {
                Failed(e);
                return default;
            }
        }
    }

    /// <summary>Changes something now. False: it couldn't be written.</summary>
    public bool Change(Action<StatsDatabase> change)
    {
        lock (_sync)
        {
            if (_stop.IsSet) return false;
            try
            {
                WriteWaiting(again: true);
                var database = Database();
                database.Together(() => change(database));
                return true;
            }
            catch (Exception e) when (e is SqliteException or InvalidDataException or IOException)
            {
                Failed(e);
                return false;
            }
        }
    }

    // ---- The writer ----

    private void Write()
    {
        do
        {
            lock (_sync)
            {
                if (_stop.IsSet) return;
                try
                {
                    WriteWaiting(again: false);
                    TidyUp();
                }
                catch (Exception e)
                {
                    Failed(e);
                }
            }
        } while (!_stop.Wait(Pace));
    }

    /// <param name="again">Tries even though it just failed.</param>
    private void WriteWaiting(bool again)
    {
        if (!again && Now < _notBefore) return;
        var database = Database();
        while (true)
        {
            List<Work> bundle;
            lock (_waiting) bundle = _waiting.Take(500).ToList();
            if (bundle.Count == 0) return;
            try
            {
                database.Together(() => bundle.ForEach(w => w.Write(database)));
            }
            catch (SqliteException e) when (IsTheDisk(e) || SqliteFile.IsDamage(e))
            {
                throw; // (they wait on: as many as there is room for)
            }
            catch (Exception)
            {
                // One of them is wrong: the others are kept (each leaves the queue by itself, so none is written twice when the disk fails now)
                foreach (var work in bundle)
                {
                    try
                    {
                        database.Together(() => work.Write(database));
                    }
                    catch (Exception e) when (e is not SqliteException sqlite || !IsTheDisk(sqlite) && !SqliteFile.IsDamage(sqlite))
                    {
                        Interlocked.Increment(ref _lost);
                        _log.LogError(e, "Something could not be counted");
                    }

                    NoLongerWaits(1);
                }

                bundle.Clear();
            }

            NoLongerWaits(bundle.Count);
            if (Problem == CantBeWritten) Problem = null;
        }
    }

    /// <summary>The first ones are written, or given up.</summary>
    private void NoLongerWaits(int many)
    {
        lock (_waiting)
            for (; many > 0; many--) _waitingBytes -= _waiting.Dequeue().Bytes;
    }

    /// <summary>Full, locked, read-only, gone: nothing is wrong with what was to be written.</summary>
    private static bool IsTheDisk(SqliteException e) => e.SqliteErrorCode is 5 or 6 or 8 or 10 or 13 or 14 or 23;

    private void TidyUp()
    {
        if (Now - _tidied < TidiesUp) return;
        _tidied = Now;
        var database = Database();
        database.Together(() =>
        {
            database.Thin((Now - MinutesFor).ToUnixTimeSeconds());
            database.Forget((Now - EachFor).ToUnixTimeSeconds());
            database.ForgetChats((Now - ChatsFor).ToUnixTimeSeconds());
            database.MakeRoom(MostBytes);
        });
        database.GiveBack();
    }

    private void Failed(Exception e)
    {
        if (e is SqliteException sqlite && SqliteFile.IsDamage(sqlite))
        {
            _log.LogError(e, "The file of the numbers is damaged");
            PutAside();
            return;
        }

        if (Problem != CantBeWritten) _log.LogError(e, "The numbers can't be written");
        Problem = CantBeWritten;
        _notBefore = Now + TryAgain;
    }

    // ---- Opening ----

    private string File => Path.Combine(_folder!, "stats.db");

    private StatsDatabase Database()
    {
        if (_database != null) return _database;
        _database = OpenBest();
        _asks?.Invoke(_database); // (before anything is written: a full disk still tells how the switches stood)
        _database.CutPlays();
        return _database;
    }

    private StatsDatabase OpenBest()
    {
        if (_folder == null) return WithoutFile("This server has no place to keep numbers (no volume): they are gone when it is started again.", null);
        try
        {
            Directory.CreateDirectory(_folder);
            try
            {
                return StatsDatabase.At(File);
            }
            catch (Exception e) when (e is InvalidDataException || e is SqliteException damage && SqliteFile.IsDamage(damage))
            {
                _log.LogError(e, "The file of the numbers is damaged");
                PutAside();
                return StatsDatabase.At(File);
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return WithoutFile("The file of the numbers can't be opened, so they are gone when the server is started again.", e);
        }
    }

    /// <summary>A damaged file is laid beside (only the last one: it can be big), and a new one is begun.</summary>
    private void PutAside()
    {
        _database?.Dispose();
        _database = null;
        if (_folder == null) return;
        try
        {
            var aside = Path.Combine(_folder, "stats-damaged.db");
            System.IO.File.Move(File, aside, true);
            foreach (var rest in new[] { "-journal", "-wal", "-shm" }) System.IO.File.Delete(File + rest);
            Problem = "The file of the numbers was damaged, so counting began anew. The old one lies beside it (stats-damaged.db).";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogError(e, "The damaged file could not be moved");
            _database = WithoutFile("The file of the numbers is damaged, so they are gone when the server is started again.", e);
        }
    }

    private StatsDatabase WithoutFile(string why, Exception? e)
    {
        Problem = why;
        if (e != null) _log.LogError(e, "{Why}", why); else _log.LogWarning("{Why}", why);
        return StatsDatabase.InMemory();
    }

    public void Dispose()
    {
        if (_stop.IsSet) return;
        bool waits;
        lock (_waiting) waits = _waiting.Count > 0;
        if (waits) Read(_ => 0); // (the last seconds)
        _stop.Set();
        lock (_sync)
        {
            _database?.Dispose();
            _database = null;
        }
    }
}

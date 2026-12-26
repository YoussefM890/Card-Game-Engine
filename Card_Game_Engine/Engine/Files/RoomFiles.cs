using System.Security.Cryptography;

namespace Card_Game_Engine.Engine.Files;

/// <summary>What came of sending a room one of its game's files.</summary>
public enum FileArrivalEnum
{
    Kept = 0,

    /// <summary>The room has it already: nothing to do.</summary>
    Known = 1,

    /// <summary>The game at the table names no such file.</summary>
    NotAsked = 2,

    /// <summary>It isn't the file the game names, or not a kind of file the app shows or plays.</summary>
    Wrong = 3,
}

/// <summary>One file as the room gives it back.</summary>
public sealed record KeptFile(byte[] Bytes, string Type);

/// <summary>
/// v0.57: the bytes of a game's own files while its room is open. Part of the room, so they go when it closes: no
/// disk, no database, no clean-up. The host's browser sends them, everyone at the table fetches them
/// (<c>api/room-files</c>). Used by web requests while the room plays, so it has a lock of its own.
/// </summary>
public sealed class RoomFiles
{
    private readonly Dictionary<string, KeptFile> _kept = new();
    private readonly object _sync = new();
    private readonly SemaphoreSlim _door = new(1, 1);
    private long _arriving;

    /// <summary>
    /// The most one room holds: a game's files twice over, so the host can go back and forth between two ways to play that
    /// have different ones without sending them again.
    /// </summary>
    public const int MaxBytes = 2 * GameFiles.MaxTotal;

    /// <summary>All of the room's files together, the one on its way too, for the server's limit over all rooms.</summary>
    public long Bytes
    {
        get
        {
            lock (_sync) return _arriving + Here;
        }
    }

    private long Here => _kept.Values.Sum(f => (long)f.Bytes.Length);

    /// <summary>A file of this size is on its way until the result is disposed. One at a time: another one waits here.</summary>
    public async Task<IDisposable> Arriving(int size, CancellationToken stop)
    {
        await _door.WaitAsync(stop);
        lock (_sync) _arriving = size;
        return new OnItsWay(this);
    }

    private sealed class OnItsWay : IDisposable
    {
        private RoomFiles? _room;
        public OnItsWay(RoomFiles room) => _room = room;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _room, null) is not { } room) return;
            lock (room._sync) room._arriving = 0;
            room._door.Release();
        }
    }

    public KeptFile? Get(string hash)
    {
        lock (_sync) return _kept.GetValueOrDefault(hash);
    }

    public bool Has(string hash) => Get(hash) != null;

    /// <summary>The ones here, of those the game names (by hash).</summary>
    public List<string> Ready(IReadOnlyDictionary<string, GameFile>? files)
    {
        lock (_sync) return (files?.Values.Select(f => f.Hash).OfType<string>().Distinct().Where(_kept.ContainsKey) ?? Enumerable.Empty<string>()).ToList();
    }

    /// <summary>Another game came to the room: the files it doesn't name are let go.</summary>
    public void KeepOnly(IReadOnlySet<string> hashes)
    {
        lock (_sync)
            foreach (var hash in _kept.Keys.Where(h => !hashes.Contains(h)).ToList())
                _kept.Remove(hash);
    }

    /// <summary>
    /// Takes a file the game names: only when its bytes are what the hash says, no more of them than the game says, and
    /// it really is a picture or a sound (whatever the sender called it). Where that is more than a room holds, the files of
    /// other ways to play are let go: the host's browser sends them again when that way is picked.
    /// </summary>
    public FileArrivalEnum Keep(IReadOnlyDictionary<string, GameFile>? files, string hash, byte[] bytes)
    {
        var named = files?.Values.Where(f => f.Hash == hash).ToList();
        if (named is not { Count: > 0 }) return FileArrivalEnum.NotAsked;
        if (Has(hash)) return FileArrivalEnum.Known;
        if (named.All(f => bytes.Length > f.Size || GameFiles.LimitOf(f.Kind) is not { } limit || bytes.Length > limit.Bytes)) return FileArrivalEnum.Wrong;
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != hash) return FileArrivalEnum.Wrong;
        if (GameFileType.Find(bytes) is not { } type || !named.Any(f => GameFileType.Of(f.Kind).Contains(type))) return FileArrivalEnum.Wrong;
        lock (_sync)
        {
            if (Here + bytes.Length > MaxBytes) KeepOnly(files!.Values.Select(f => f.Hash).OfType<string>().ToHashSet());
            return _kept.TryAdd(hash, new KeptFile(bytes, type)) ? FileArrivalEnum.Kept : FileArrivalEnum.Known;
        }
    }
}

namespace Card_Game_Engine.Services.Library;

/// <summary>
/// v0.62: the file the owner wants to put back, between looking at it and saying yes, so it is sent only once. It lies in the
/// server's own temporary folder, not beside the database; only the newest one is kept.
/// </summary>
public sealed class WaitingZip : IDisposable
{
    public const long MaxSize = 2_000_000_000;

    private readonly object _sync = new();
    private (string Key, LibraryZip Zip)? _waiting;

    /// <summary>A file on this disk that is gone as soon as nobody uses it.</summary>
    public static FileStream Temporary() => new(Path.Combine(Path.GetTempPath(), $"cge-everything-{Guid.NewGuid():N}.zip"), new FileStreamOptions
    {
        Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.None, BufferSize = 81920, Options = FileOptions.DeleteOnClose,
    });

    /// <summary>Takes a file in and looks at all of it. It gets a key, or the reason why it can't be used.</summary>
    public async Task<(string? Key, LibraryZip? Zip, string? Why)> Take(Stream sent, CancellationToken stop)
    {
        var file = Temporary();
        try
        {
            await sent.CopyToAsync(file, stop);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }

        file.Position = 0;
        var (zip, why) = await Task.Run(() => LibraryZip.Read(file), stop);
        if (zip == null) return (null, null, why);
        var key = Guid.NewGuid().ToString("N");
        lock (_sync)
        {
            _waiting?.Zip.Dispose();
            _waiting = (key, zip);
        }

        return (key, zip, null);
    }

    public LibraryZip? Of(string? key)
    {
        lock (_sync) return _waiting is { } waiting && waiting.Key == key ? waiting.Zip : null;
    }

    public void Done(string? key)
    {
        lock (_sync)
        {
            if (_waiting?.Key != key) return;
            _waiting?.Zip.Dispose();
            _waiting = null;
        }
    }

    public void Dispose()
    {
        lock (_sync) _waiting?.Zip.Dispose();
    }
}

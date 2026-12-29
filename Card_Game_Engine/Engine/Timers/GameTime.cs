namespace Card_Game_Engine.Engine.Timers;

/// <summary>
/// v0.60: a room's own time, in milliseconds, that only passes while its game goes on: not while cards still move on the
/// board, nor while the game waits (see Services/RoomClocks, which lets it go and stand). Every timer of the room is
/// measured on it, so one switch holds them all. Until somebody lets it go it stands still: in Simulate and in pretend
/// games no time passes but what <see cref="Skip"/> takes.
/// </summary>
public sealed class GameTime
{
    private readonly Func<DateTime> _wall;
    private double _at;

    /// <summary>When the time began or begins to pass (null: it stands still).</summary>
    private DateTime? _from;

    /// <param name="wall">The real time under it; tests move one by hand.</param>
    public GameTime(Func<DateTime>? wall = null) => _wall = wall ?? (() => DateTime.UtcNow);

    public DateTime Wall => _wall();

    public double Now => At(_wall());

    private double At(DateTime wall) => _at + (_from is { } from ? Math.Max(0, (wall - from).TotalMilliseconds) : 0);

    public bool Stands => _from == null;

    /// <summary>Real milliseconds until the time passes (cards still move); null: it stands still until further notice.</summary>
    public double? StartsIn => _from is { } from ? Math.Max(0, (from - _wall()).TotalMilliseconds) : null;

    /// <summary>The time passes, from that moment on (one in the past: from now on).</summary>
    public void Go(DateTime from)
    {
        var now = _wall(); // (asked once: what passed between two looks at the clock would be lost with every change)
        _at = At(now);
        _from = from > now ? from : now;
    }

    public void Stand()
    {
        _at = Now;
        _from = null;
    }

    /// <summary>So much time is over at once (Simulate: nobody could do anything until then).</summary>
    public void Skip(double milliseconds)
    {
        _at = Now + Math.Max(0, milliseconds);
        if (_from != null) _from = _wall() > _from ? _wall() : _from;
    }
}

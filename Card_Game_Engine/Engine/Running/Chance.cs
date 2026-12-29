using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// Where random(1, 6), .random and every shuffle get their chance in one room (v0.61): the room's own source
/// (<see cref="Room.Random"/>), so a seed gives the same game again. Where a move can be taken back (Undo, the debugger's Step
/// back), what came stays: a die thrown again after Undo shows the same number, and cards shuffled again lie in the same order,
/// or a player could do it until the throw or the cards are good. A room bots pretend in keeps nothing and is told nothing: its
/// chance is its own.
/// </summary>
public sealed class Chance(Room room)
{
    /// <summary>
    /// Most kept (1.6 MB at most). Half of it always stays: as much as the moves that can be taken back (<see cref="Room.UndoLimit"/>)
    /// ask for when each of them shuffles the biggest deck, 2,000 cards.
    /// </summary>
    private const int Most = 200_000;

    private readonly List<double> _came = new();

    /// <summary>The number of the first one kept, counted from the game's first.</summary>
    private long _first;

    /// <summary>How often chance was asked in this game: where a saved state goes back to (<see cref="PutBack"/>).</summary>
    public long Asked { get; private set; }

    /// <summary>A number from 0 up to (never) 1.</summary>
    public double Next() => Came(room.Random.NextDouble());

    /// <summary>The same items in an order by chance: cards that are shuffled, a list that is.</summary>
    public List<T> Shuffled<T>(IEnumerable<T> items) => items.OrderBy(_ => Came(room.Random.Next() / (double)int.MaxValue)).ToList();

    /// <summary>What comes now: what came here before the game went back, else what the room's source just gave.</summary>
    /// <param name="fresh">Always asked for, also when it isn't needed: who watches the room's chance sees that chance had a part.</param>
    private double Came(double fresh)
    {
        if (room.IsPretend) return fresh;
        if (!room.AllowUndo && room.Debugger == null)
        {
            // Nothing can be taken back: nothing is kept
            _came.Clear();
            _first = ++Asked;
            return fresh;
        }

        if (Asked < _first + _came.Count) return _came[(int)(Asked++ - _first)];
        if (_came.Count >= Most)
        {
            _came.RemoveRange(0, Most / 2);
            _first += Most / 2;
        }

        _came.Add(fresh);
        Asked++;
        return fresh;
    }

    /// <summary>The game went back to a saved state: from here what came then comes again.</summary>
    public void PutBack(long asked) => Asked = Math.Clamp(asked, _first, _first + _came.Count);

    /// <summary>Another game begins: nothing of the last one comes again.</summary>
    public void Forget()
    {
        _came.Clear();
        _first = Asked = 0;
    }
}

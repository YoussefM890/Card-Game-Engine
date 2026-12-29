using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.61: what went well in the pretend games so far, so the random moves of the next ones are less foolish
/// (<see cref="OpenThinker"/>). The same thing done by the same seat counts as one move wherever it comes up: how it usually
/// went, how it went right after the move before it, and the answer to that move that won the last time it was given.
/// </summary>
public sealed class Experience
{
    /// <summary>So often a move must have come right after another before that says more than how it goes in general.</summary>
    private const int Often = 5;

    private readonly Dictionary<long, (int Games, double Sum)> _went = new();
    private readonly Dictionary<(int Seat, long Before), (long Key, BotIntention Does)> _won = new();
    private readonly List<(int Seat, long Before, long Key, BotIntention Does)> _game = new();

    /// <summary>The number a move is known by: the same for the same thing done by the same seat.</summary>
    public static long KeyOf(int seat, BotIntention does)
    {
        long key = seat;
        void Add(long part) => key = unchecked((key ^ part) * 0x5851F42D4C957F2D + 0x14057B7EF767814F ^ (long)((ulong)key >> 31));
        Add((int)does.Kind);
        Add(does.ButtonId);
        Add(does.From);
        Add(does.To);
        Add(does.CardId ?? -1);
        Add(does.Visibility);
        if (does.Answer != null) foreach (var letter in does.Answer) Add(letter);
        if (does.Picks == null) return key;
        foreach (var group in does.Picks.Groups)
        {
            Add(group.Cell ?? -1);
            long cards = 0; // (in whatever order they were picked)
            foreach (var card in group.Cards) cards += card.CardId * 0x2545F4914F6CDD1D;
            Add(cards);
        }

        return key;
    }

    /// <summary>A new pretend game begins.</summary>
    public void Begin() => _game.Clear();

    /// <summary>A move of this pretend game, after the one before it.</summary>
    public void Note(int seat, long before, long key, BotIntention does) => _game.Add((seat, before, key, does));

    /// <summary>The pretend game is over.</summary>
    /// <param name="worth">What it was worth to a seat, 0 to 1.</param>
    public void End(Func<int, double> worth)
    {
        foreach (var (seat, before, key, does) in _game)
        {
            var went = worth(seat);
            Add(key, went);
            Add(Together(before, key), went);
            var place = (seat, before);
            if (went > 0.5) _won[place] = (key, does);
            else if (_won.TryGetValue(place, out var known) && known.Key == key) _won.Remove(place);
        }
    }

    /// <summary>How this move went so far, 0 to 1 (null: it never came up).</summary>
    public double? Went(long before, long key)
    {
        if (_went.TryGetValue(Together(before, key), out var pair) && pair.Games >= Often) return pair.Sum / pair.Games;
        return _went.TryGetValue(key, out var one) ? one.Sum / one.Games : null;
    }

    /// <summary>
    /// What a seat does in a pretend game: the answer that won last time, if it may do that now, else the best of a few things
    /// drawn at random (one that never came up is worth a try).
    /// </summary>
    /// <param name="drawn">Something it may do, drawn at random.</param>
    public BotIntention Choose(Room room, int seat, long before, BotIntention drawn, int of)
    {
        if (_won.TryGetValue((seat, before), out var won) && SeatOptions.May(room, seat, won.Does)) return won.Does;
        var (best, key, most) = (drawn, 0L, double.MinValue);
        for (var i = 1; i < of; i++)
        {
            if (SeatOptions.Quick(room, seat) is not { } other) break;
            if (i == 1) key = KeyOf(seat, drawn);
            var otherKey = KeyOf(seat, other);
            if (otherKey == key) continue;
            if (most == double.MinValue) most = Went(before, key) ?? 1;
            var went = Went(before, otherKey) ?? 1;
            if (went > most) (best, key, most) = (other, otherKey, went);
        }

        return best;
    }

    private void Add(long key, double went)
    {
        ref var known = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_went, key, out _);
        known = (known.Games + 1, known.Sum + went);
    }

    private static long Together(long before, long key) => unchecked(before * 0x1B03738712FAD5C9 + key);
}

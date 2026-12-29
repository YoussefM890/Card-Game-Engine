using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// v0.61: where a timer moved cards in the last moments, so that a tap on a card that has gone on since still counts for it.
/// A tap is on its way for a moment (and the table to the player before it), and in a game that goes on by itself the card
/// may be a step further when it comes.
/// Only a timer's moves are followed, never a play: a card that was just played or taken must not start something else where
/// it lies now (the second tap of a double tap would take the pile the first one put the card on). So nothing changes in a
/// game without timers. What else has to hold is in <see cref="Follow"/> and <see cref="PickEngine.TakesFrom"/>.
/// </summary>
public sealed class TimerMoves
{
    /// <summary>Moves are known for so long: enough for a far player on a slow phone, and too short to mean another table.</summary>
    public const int KeptMs = 3000;

    private sealed record Step(int Card, int From, int To, DateTime At);

    private readonly List<Step> _steps = new();

    /// <summary>A timer's rules have run: their moves are the room's pending ones from <paramref name="first"/> on.</summary>
    public void Keep(Room room, int first)
    {
        if (room.IsPretend) return;
        var now = room.Timers.Time.Wall;
        _steps.RemoveAll(step => IsOld(step, now));
        foreach (var move in room.PendingMotions.Skip(first))
            if (move is { Kind: CardMotionKindEnum.Move, To: { } to }) _steps.AddRange(move.CardIds.Select(card => new Step(card, move.From, to, now)));
    }

    /// <summary>
    /// The cell where a card lies now that a player knows in cell <paramref name="from"/>; null: it isn't to be found. It is only
    /// where timers alone brought it there, step by step, to a cell the same players see (so never out of a hand and onto the
    /// table), and where this player sees it lie: else a tap would tell where a card went that was turned over.
    /// </summary>
    public int? Follow(Room room, int player, int card, int from)
    {
        var (now, at) = (room.Timers.Time.Wall, from);
        foreach (var step in _steps)
            if (step.Card == card && step.From == at && !IsOld(step, now)) at = step.To;
        if (at == from || room.Grid[at].Cards.Find(c => c.Id == card) is not { } found) return null;
        return SameEyes(room.Grid[from], room.Grid[at]) && room.CanSee(found, room.Grid[at], player) ? at : null;
    }

    private static bool IsOld(Step step, DateTime now) => (now - step.At).TotalMilliseconds > KeptMs;

    private static bool SameEyes(GridItem a, GridItem b) => a.Visibility == b.Visibility &&
        a.VisibleTo.ToHashSet().SetEquals(b.VisibleTo) && a.VisibleToTeams.ToHashSet().SetEquals(b.VisibleToTeams);
}

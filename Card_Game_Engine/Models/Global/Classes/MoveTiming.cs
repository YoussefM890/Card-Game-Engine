using Card_Game_Engine.Engine.Looks;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// v0.56: how long a step's moves take on the board, in milliseconds at normal speed, so bots and the next update wait
/// until people have seen them. The browser draws them with the same numbers (ClientApp/src/app/shared/card-moves/timing.ts)
/// and groups them the same way (play-game/namespace/card-motion-player.ts): MoveTimingTests reads that file and compares.
/// </summary>
public static class MoveTiming
{
    public const int SlideOffMs = 150;
    public const int GatherMs = 260, GatheredMs = 110;
    public const int DealGapMs = 130, DealBudgetMs = 1740, DealRoomMs = 240;
    public const int PickLiftMs = 110, PickEachMs = 260, PickBudgetMs = 980;
    public const int BigInMs = 680, BigGapMs = 70, BigGapBudgetMs = 420;
    public const int BigStayMs = 950, BigStayBurnsMs = 520;
    public const int BigOutMs = 470, BigOutGapMs = 45, BigOutBudgetMs = 260;
    public const int CatchGapMs = 90, CatchBudgetMs = 420;
    public const int SwapMs = 560;
    public const int FadeMs = 340, BurnMs = 1350, ShatterMs = 620;
    public const int SlamMs = 260, AppearMs = 260;
    public const int PeekMs = 1100;

    /// <summary>v0.61: a card that glides because of no timer takes so long, and one with a slow timer no longer than this (nothing waits for either).</summary>
    public const int GlideMs = 300, GlideMostMs = 2000;

    /// <summary>Up to this many cards meet before they leave as one stack; more go straight to the pile.</summary>
    public const int MeetUpTo = 8;

    /// <summary>From so many cards on, the cards of one spread-out cell meet too.</summary>
    public const int MeetFrom = 3;

    /// <summary>
    /// v0.61: how much of its usual time something takes, by its animation (<see cref="CardMotion.Animation"/>): fast takes half,
    /// and nothing waits for a glow or for none.
    /// </summary>
    public static double Share(int animation) => animation switch
    {
        MoveLooks.Quick => 0.5,
        _ when MoveLooks.IsInstant(animation) => 0,
        _ => 1,
    };

    /// <summary>
    /// One step's moves: how long until the last card lies where it belongs. <paramref name="dealt"/>: the hands dealt from
    /// nothing in it. v0.61: those shown another way (fast, all at once) are timed for themselves; all begin together.
    /// </summary>
    public static double StepMs(List<CardMotion> moves, IReadOnlySet<int>? dealt = null) =>
        moves.GroupBy(m => m.Animation == MoveLooks.Usual ? 0 : m.Animation).Where(g => Share(g.Key) > 0)
            .Select(g => MovesMs(g.ToList(), dealt, g.Key == MoveLooks.AtOnce) * Share(g.Key)).DefaultIfEmpty(0).Max();

    private static double MovesMs(List<CardMotion> moves, IReadOnlySet<int>? dealt, bool atOnce)
    {
        // Every card sets off in the same moment, and flies as ever
        if (atOnce) return moves.Max(m => m.Swap ? SwapMs : ArriveMs(m, true));
        double longest = 0;
        void Took(double ms) => longest = Math.Max(longest, ms);

        // Two cards passing each other, and all that is shown big (together, in one picture)
        if (moves.Any(m => m.Swap)) Took(SwapMs);
        var rest = moves.Where(m => !m.Swap).ToList();
        var big = rest.Where(m => m.Travels == MoveLooks.ShownBig).ToList();
        if (big.Count > 0) Took(ShownBigMs(big));

        // Every action of the step sets off at once; within one, a move sets off after the one before it. When the last of
        // a move's cards does so:
        var setsOff = new Dictionary<CardMotion, double>(ReferenceEqualityComparer.Instance);
        foreach (var part in rest.GroupBy(m => m.Part))
        {
            var list = part.ToList();
            var deals = dealt != null && list.Any(m => m.To is { } to && dealt.Contains(to));
            for (var i = 0; i < list.Count; i++)
                setsOff[list[i]] = deals ? DealtAsMs(list, i) : i * MotionTiming.StaggerGap(list.Count) + CardsMs(Cards(list[i]));
        }

        foreach (var to in rest.Where(m => m.Travels != MoveLooks.ShownBig).GroupBy(m => m.To))
        {
            var picked = to.Where(m => m.Travels == MoveLooks.PicksUp).ToList();
            var count = picked.Sum(Cards);
            if (count > 1)
                Took(PickLiftMs + Math.Min(PickEachMs * PickStops(picked), PickBudgetMs) + picked.Max(m => ArriveMs(m, false)));
            var own = to.Where(m => m.Travels != MoveLooks.PicksUp || count == 1).ToList();
            var together = own.Where(m => m.Travels == 0 && m.LandsAt == null && !Vanishes(m)).ToList();
            var cards = together.Sum(Cards);
            if (Meets(together))
            {
                // (many go straight to the pile, each from its own place)
                Took((cards <= MeetUpTo ? GatherMs + GatheredMs : CardsMs(cards)) + together.Max(m => ArriveMs(m, cards > MeetUpTo)));
                own = own.Except(together).ToList();
            }

            foreach (var move in own) Took(setsOff[move] + ArriveMs(move, true));
        }

        return longest;
    }

    /// <summary>One card picks up the others: how often it stops. It takes those of a pile in one go, also the ones under it.</summary>
    private static int PickStops(List<CardMotion> moves) => moves.GroupBy(m => m.From)
        .Sum(from => from.First().Spread ? from.Sum(Cards) : 1) - (Picking(moves) is var first && (first.Spread || moves.Where(m => m.From == first.From).Sum(Cards) == 1) ? 1 : 0);

    /// <summary>The move with the card that goes round.</summary>
    private static CardMotion Picking(List<CardMotion> moves) => moves.FirstOrDefault(m => m.Picker != null) ?? moves[0];

    /// <summary>
    /// Shown big: the cards come up one after the other and stay together, then they go on, or go up there (those that
    /// burn catch fire one here, one there).
    /// </summary>
    private static double ShownBigMs(List<CardMotion> moves)
    {
        var count = moves.Sum(Cards);
        var up = BigInMs + (count - 1) * Math.Min(BigGapMs, (double)BigGapBudgetMs / count);
        return up + moves.Max(m => m.Leaves == MoveLooks.Burns
            ? BigStayBurnsMs + Math.Min(CatchBudgetMs, CatchGapMs * (count - 1)) + ArriveMs(m, false)
            : BigStayMs + (count - 1) * Math.Min(BigOutGapMs, (double)BigOutBudgetMs / count) + ArriveMs(m, false) + (Vanishes(m) ? 0 : BigOutMs - MotionTiming.SlideMs));
    }

    /// <summary>Moves to one pile that leave as one: from several cells, or several cards of a spread-out one.</summary>
    private static bool Meets(List<CardMotion> moves) =>
        moves.Select(m => m.From).Distinct().Count() > 1 || moves.Any(m => m.Spread && Cards(m) >= MeetFrom);

    private static bool Vanishes(CardMotion move) => new MoveLook(move.Leaves, 0, move.Lands).Vanishes;

    private static int Cards(CardMotion move) => Math.Max(1, move.Flying);

    /// <summary>Dealing: a card for each move of the action, then the next round. When the last card of the i-th move sets off.</summary>
    private static double DealtAsMs(List<CardMotion> moves, int i)
    {
        var rounds = Cards(moves[i]) - 1;
        var before = moves.Sum(m => Math.Min(Cards(m), rounds)) + moves.Take(i).Count(m => Cards(m) > rounds);
        return before * Math.Min(DealGapMs, (double)DealBudgetMs / moves.Sum(Cards));
    }

    /// <summary>The cards of one move set off one after the other.</summary>
    private static double CardsMs(int cards) => (cards - 1) * Math.Min(MotionTiming.CardGapMs, (double)MotionTiming.CardBudgetMs / cards);

    /// <summary>One card from where its travelling ended to its place.</summary>
    private static double ArriveMs(CardMotion move, bool fromItsPlace)
    {
        if (Vanishes(move))
            return move.Leaves switch
            {
                MoveLooks.Burns => BurnMs,
                MoveLooks.Shatters => ShatterMs,
                _ => FadeMs,
            } + (move.Lands == MoveLooks.SlamsDown ? SlamMs : AppearMs);
        return (fromItsPlace && move.OffPile ? SlideOffMs : 0) + MotionTiming.SlideMs + (move.Lands == MoveLooks.SlamsDown ? SlamMs : 0);
    }
}

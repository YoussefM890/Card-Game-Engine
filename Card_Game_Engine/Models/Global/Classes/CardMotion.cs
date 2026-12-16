namespace Card_Game_Engine.Models.Global.Classes;

public enum CardMotionKindEnum
{
    Move = 0,
    Shuffle = 1,

    /// <summary>A Pause action: the board holds still for Seconds before the next step plays.</summary>
    Pause = 2,

    /// <summary>
    /// Turn Cards (v0.38): the card at place Index of cell From turns over where it lies. Sent only to viewers
    /// whose view of it changes; FaceUp says how they see it afterwards and Card is its face (they see it now, or
    /// they saw it until now).
    /// </summary>
    Flip = 3,
}

/// <summary>
/// Something that happened to the cards, as one viewer may see it. Step is the action that did it (every action a
/// rule chain runs is one step; the board plays steps one after another). Move: Count cards went from cell From to
/// cell To (Places: where in From each one lay, 0 = top, in landing order, so a card back flies from its own place); Card is the card that landed on top when this viewer could see it there at that moment, else null (the
/// board animates a card back, so nothing hidden is told). Shuffle: the cards at From were shuffled. Pause: wait
/// Seconds. Cards: when To is a spread-out cell (fan, row, scatter, ...), every card of the move in the order it
/// landed, each face up or face down for this viewer by the same rule (the board shows those cards anyway), so
/// each one can fly to its own place in the layout.
/// </summary>
public record CardMotion(CardMotionKindEnum Kind, int Step, int From, int? To, int Count, CardTransfer? Card,
    double Seconds = 0, List<CardTransfer>? Cards = null, int? Index = null, bool? FaceUp = null,
    List<int>? Places = null);

/// <summary>A move, shuffle or pause as the engine did it (server side only).</summary>
public class RecordedMotion
{
    public CardMotionKindEnum Kind { get; init; }
    public int Step { get; init; }
    public int From { get; init; } = -1;
    public int? To { get; init; }
    public int Count { get; init; }
    public double Seconds { get; init; }

    /// <summary>Flip: the card's place in its cell (0 = top), and who saw it face up before it was turned.</summary>
    public int Index { get; init; }

    /// <summary>Move: the place (0 = top) each moved card had in cell From, in the order they landed (-1 = unknown).</summary>
    public List<int> Places { get; init; } = new();

    public HashSet<int> SeenBefore { get; init; } = new();
    public bool SeenBeforeBySpectators { get; init; }

    /// <summary>The card that ended on top of To with this move (null when it isn't one of the moved cards).</summary>
    public CardTransfer? TopCard { get; init; }

    /// <summary>Players who could see TopCard face up on To right after the move.</summary>
    public HashSet<int> SeenBy { get; init; } = new();

    /// <summary>Whether people with no seat (spectators) could see TopCard then.</summary>
    public bool SeenBySpectators { get; init; }

    /// <summary>
    /// Every card of the move, in the order it landed, with who could see it there right then. Only for a
    /// destination that shows several cards (players receive those cards anyway); null for a pile.
    /// </summary>
    public List<LandedCard>? Landed { get; init; }
}

/// <summary>One card of a move onto a spread-out cell, and who saw it face up when it landed.</summary>
public record LandedCard(CardTransfer Card, HashSet<int> SeenBy, bool SeenBySpectators);

/// <summary>
/// How long the board takes to play a list of motions, in milliseconds. The browser's timeline
/// (ClientApp/src/app/play-game/namespace/card-motion-player.ts) uses the same numbers: keep them together. The
/// server uses it to let bots wait until people have seen what happened.
/// </summary>
public static class MotionTiming
{
    public const int SlideMs = 380;
    public const int StaggerMs = 70;

    /// <summary>The longest a step's cards take to set off one after another (a 36-card deal), before the slide.</summary>
    public const int StaggerBudgetMs = 1500;

    /// <summary>Time between two cards of one step: 70 ms, shorter when there are many so every card still gets its turn.</summary>
    public static double StaggerGap(int cards) => Math.Min(StaggerMs, (double)StaggerBudgetMs / Math.Max(cards, 1));
    public const int ShuffleMs = 520;
    public const int FlipMs = 420;

    /// <summary>"slow" / "normal" / "fast" (the game's animation speed) as a time multiplier.</summary>
    public static double SpeedFactor(string? speed) => speed switch
    {
        "slow" => 1.6,
        "fast" => 0.55,
        _ => 1.0,
    };

    public static double EstimateMs(IEnumerable<RecordedMotion> motions, string? speed)
    {
        double total = 0;
        foreach (var step in motions.GroupBy(m => m.Step))
        {
            var pause = step.Where(m => m.Kind == CardMotionKindEnum.Pause).Sum(m => m.Seconds * 1000);
            var moves = step.Count(m => m.Kind == CardMotionKindEnum.Move);
            var shuffles = step.Any(m => m.Kind == CardMotionKindEnum.Shuffle);
            var moving = moves > 0 ? SlideMs + (moves - 1) * StaggerGap(moves) : 0;
            var flips = step.Any(m => m.Kind == CardMotionKindEnum.Flip);
            total += Math.Max(Math.Max(moving, shuffles ? ShuffleMs : 0), flips ? FlipMs : 0) * SpeedFactor(speed) + pause;
        }

        return total;
    }
}

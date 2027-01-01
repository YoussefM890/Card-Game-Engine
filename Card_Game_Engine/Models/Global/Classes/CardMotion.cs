namespace Card_Game_Engine.Models.Global.Classes;

public enum CardMotionKindEnum
{
    Move = 0,
    Shuffle = 1,

    /// <summary>A Pause action: the board holds still for Seconds before the next step plays.</summary>
    Pause = 2,

    /// <summary>
    /// Change Visibility (v0.38): the card at place Index of cell From turns over where it lies. Sent only to viewers
    /// whose view of it changes; FaceUp says how they see it afterwards and Card is its face (they see it now, or
    /// they saw it until now).
    /// </summary>
    Flip = 3,

    /// <summary>
    /// v0.56: somebody else looked at the card at place Index of cell From (Change Visibility, Others notice). Sent only to those
    /// who see its face neither before nor after, so they see that it was looked at, never what it is. Without Index: at some
    /// of the cell's cards (which ones would tell what they are, or they lie under a pile's top card).
    /// </summary>
    Peek = 4,

    /// <summary>v0.59: the step has an effect (an attack, a heal, an arrow): <see cref="CardMotion.Effect"/>. It moves no card.</summary>
    Effect = 5,
}

/// <summary>
/// Something that happened to the cards, as one viewer may see it. Step is the action that did it (every action a
/// rule chain runs is one step; the board plays steps one after another). Move: Count cards went from cell From to
/// cell To (Places: where in From each one lay, 0 = top, in landing order, so a card back flies from its own place); Card is the card that landed on top when this viewer could see it there at that moment, else null (the
/// board animates a card back, so nothing hidden is told). Shuffle: the cards at From were shuffled. Pause: wait
/// Seconds. Cards: when To is a spread-out cell (fan, row, scatter, ...), every card of the move in the order it
/// landed, each face up or face down for this viewer by the same rule (the board shows those cards anyway), so
/// each one can fly to its own place in the layout; LandsAt: the place (0 = top) each of them has there after the step (-1: it is not there any more).
/// Flying: how many cards the board draws flying (<see cref="MotionTiming.Flying"/>).
/// v0.56: Leaves, Travels, Lands: how the maker wants it to look (<see cref="Card_Game_Engine.Engine.Looks.MoveLooks"/>, 0 = Automatic). Part: which
/// action of the step made it, when several play at the same time. Spread: From shows its cards one by one. OffPile: From
/// is a pile with cards left under those that went. Faces: the face of each card on its way, for a way that shows it
/// (picked up, shown big) and a viewer who may see it. Swap: it changes places with a card that comes the other way.
/// Picker: which of the move's cards (in landing order) goes round and picks up the others of the step.
/// Sound: what the step names to be heard instead of the usual sound of its look.
/// v0.61: Animation: how it is shown (<see cref="Card_Game_Engine.Engine.Looks.MoveLooks"/>: 2 fast, 3 glow, 4 none, 5 all at once; 0 and 1 as usual),
/// the step's own or the game's. Hushed: it is heard with the deal it belongs to, so it makes no sound itself.
/// </summary>
public record CardMotion(CardMotionKindEnum Kind, int Step, int From, int? To, int Count, CardTransfer? Card,
    double Seconds = 0, List<CardTransfer>? Cards = null, int? Index = null, bool? FaceUp = null,
    List<int>? Places = null, List<int>? LandsAt = null, int Flying = 0,
    int Leaves = 0, int Travels = 0, int Lands = 0, int Part = 0, bool Spread = false, bool OffPile = false,
    List<CardTransfer>? Faces = null, bool Swap = false, int? Picker = null, Card_Game_Engine.Engine.Effects.EffectView? Effect = null,
    string? Sound = null, int Animation = 0, bool Hushed = false, int GlideMs = 0);

/// <summary>
/// v0.55: the table after one step (<see cref="CardMotion.Step"/>) as one viewer sees it: the cells that look different to
/// them, complete. Sorted: cards they see changed places among themselves, so the board lets them slide before it goes on.
/// Values: how long the board gives the values changing on its cards before it goes on, in milliseconds at normal speed
/// (0: none change); <see cref="MotionTiming.ValueTimes"/> works it out.
/// v0.56: Opens: hands this step dealt to while they were empty: the cards come one by one and make room for each other.
/// v0.59: Scores: the values outside the cards (scores, plates, the scoreboard) this step changed, as this viewer reads them
/// from now on: they change with the step, not after all of them. A step with nothing else takes no time.
/// v0.61: Sorting: how cards that change places are shown (as <see cref="CardMotion.Animation"/>); SortSound: heard then.
/// ValuesChange: values on its cards change, and do so once the cards have landed, also when nothing waits for it (Values 0).
/// </summary>
public record TableStepView(int Step, List<CellCards> Cells, bool Sorted, int Values = 0, List<int>? Opens = null,
    List<VariableValueDto>? Scores = null, int Sorting = 0, string? SortSound = null, bool ValuesChange = false);

/// <summary>A cell's cards as one viewer sees them (see <see cref="GridTransferItem"/>: the same three fields).</summary>
public record CellCards(int Id, CardTransfer? TopCard, List<CardTransfer>? Cards, int Count)
{
    /// <summary>v0.61: of a pile, the cards that show through the ones on them, from the top down (GridTransferItem.Under).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<CardTransfer>? Under { get; init; }

    private IEnumerable<CardTransfer> Shown => Cards ?? (TopCard == null ? Enumerable.Empty<CardTransfer>() : new List<CardTransfer> { TopCard }.Concat(Under ?? new()));

    /// <summary>The cards whose face this viewer sees.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<CardTransfer> Seen => Shown.Where(c => c.Id != 0);

    /// <summary>Whether a viewer can tell nothing apart from <paramref name="other"/>.</summary>
    public bool LooksLike(CellCards other) => Count == other.Count && Shown.SequenceEqual(other.Shown, CardLook.Instance);

    /// <summary>
    /// The same cards, at least two of them seen, in another order. v0.61: one that showed nothing at all (no picture, no name,
    /// no value, nothing behind it) is not seen changing its place, so it takes no time.
    /// </summary>
    public bool SortedFrom(CellCards other, Card_Game_Engine.Engine.Appearance.GamePictures? pictures)
    {
        if (Cards == null || other.Cards == null || Cards.Count != other.Cards.Count) return false;
        var before = other.Cards.Where(c => c.Id != 0 && !c.ShowsNothing(pictures)).Select(c => c.Id).ToList();
        var there = before.ToHashSet();
        var now = Cards.Where(c => there.Contains(c.Id)).Select(c => c.Id).ToList();
        return now.Count > 1 && now.Count == before.Count && !now.SequenceEqual(before);
    }

    private sealed class CardLook : IEqualityComparer<CardTransfer>
    {
        public static readonly CardLook Instance = new();

        public bool Equals(CardTransfer? a, CardTransfer? b) =>
            a != null && b != null && a.Id == b.Id && a.IsFaceUp == b.IsFaceUp && a.Value == b.Value && a.Suit == b.Suit &&
            a.Name == b.Name && a.Face == b.Face && a.Behind == b.Behind && a.ShowName == b.ShowName && a.Info == b.Info && a.At == b.At &&
            Card_Game_Engine.Engine.Running.TableSteps.SameShows(a.Shows, b.Shows);

        public int GetHashCode(CardTransfer card) => card.Id;
    }
}

/// <summary>A move, shuffle or pause as the engine did it (server side only).</summary>
public sealed record RecordedMotion
{
    public CardMotionKindEnum Kind { get; init; }
    public int Step { get; init; }
    public int From { get; init; } = -1;
    public int? To { get; init; }
    public int Count { get; init; }
    public double Seconds { get; init; }

    /// <summary>v0.59: what plays, when the step has an effect.</summary>
    public Card_Game_Engine.Engine.Effects.PlayedEffect? Effect { get; init; }

    /// <summary>Flip and Peek: the card's place in its cell (0 = top), and who saw it face up before it was turned.</summary>
    public int? Index { get; init; }

    /// <summary>Move: the place (0 = top) each moved card had in cell From, in the order they landed (-1 = unknown).</summary>
    public List<int> Places { get; init; } = new();

    /// <summary>
    /// Move: the ids of the moved cards, in landing order (server side only). With the table before and after the whole
    /// step they say where each one really lay and lands, however many moves the action made.
    /// </summary>
    public List<int> CardIds { get; init; } = new();

    /// <summary>Move: how many cards the board draws flying (<see cref="MotionTiming.Flying"/>).</summary>
    public int Flying { get; init; }

    /// <summary>v0.56: how the maker wants the move to look, and which action of the step made it.</summary>
    public Card_Game_Engine.Engine.Looks.MoveLook Look { get; init; } = Card_Game_Engine.Engine.Looks.MoveLook.Automatic;
    public int Part { get; init; }

    /// <summary>v0.61: a timer made it move, and comes again after so many milliseconds: a card that glides takes as long (0: no timer did).</summary>
    public int GlideMs { get; init; }
    public bool Spread { get; init; }
    public bool OffPile { get; init; }
    public bool Swap { get; init; }

    /// <summary>Move with a way that shows the cards: each one, in landing order, with who may see its face on the way.</summary>
    public List<LandedCard>? Shown { get; init; }

    /// <summary>The one of them (in landing order) that goes round and picks up the others of the step; null: it isn't in this move.</summary>
    public int? Picker { get; init; }

    public HashSet<int> SeenBefore { get; init; } = new();
    public bool SeenBeforeBySpectators { get; init; }

    /// <summary>v0.56: a card turned under the top one of a pile that everybody may see, before or after: no board shows it, so nobody is told which it is.</summary>
    public bool Under { get; init; }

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
    public const int ShuffleMs = 860;
    public const int FlipMs = 420;

    /// <summary>Cards changing places in a cell (Sort Cards): the slide of cell-cards.component (REORDER_MS).</summary>
    public const int SortMs = 420;

    /// <summary>A bigger move between two piles flies as a small stack, not one by one.</summary>
    public const int StackOf = 3;

    /// <summary>The time between two cards of one move, and the longest all of them take to set off.</summary>
    public const int CardGapMs = 40;
    public const int CardBudgetMs = 400;

    /// <summary>
    /// How many cards of a move are drawn flying: every one where each is seen lying on its own (it leaves or joins a
    /// spread-out cell), so no card just vanishes; a small stack between two piles.
    /// </summary>
    public static int Flying(int count, Card_Game_Engine.Engine.Cells.CellLayoutEnum from,
        Card_Game_Engine.Engine.Cells.CellLayoutEnum to) =>
        Math.Min(count, Card_Game_Engine.Engine.Cells.CellLayouts.ShowsSeveral(from) ||
                        Card_Game_Engine.Engine.Cells.CellLayouts.ShowsSeveral(to)
            ? Card_Game_Engine.Engine.Cells.CellLayouts.MaxShown
            : StackOf);

    /// <summary>
    /// v0.55: a step whose values change waits until they are seen. Many such steps in a row (every card on the table
    /// loses one, each by its own action) share this time instead, each setting off before the one before it is over.
    /// </summary>
    public const int ValuesBudgetMs = 2400;

    /// <summary>Gives each step the time its changing values get (it comes in with the longest of them).</summary>
    public static List<TableStepView> ValueTimes(List<TableStepView> steps)
    {
        var run = new List<int>();
        void Share()
        {
            // The last of them is always seen whole
            foreach (var i in run.SkipLast(1)) steps[i] = steps[i] with { Values = Math.Min(steps[i].Values, ValuesBudgetMs / run.Count) };
            run.Clear();
        }

        for (var i = 0; i < steps.Count; i++)
            if (steps[i].Values > 0) run.Add(i);
            else if (steps[i] is not { Cells.Count: 0, Scores.Count: > 0 }) Share(); // (a score that changes in between takes no time)
        Share();
        return steps;
    }

    /// <summary>"slow" / "normal" / "fast" (the game's animation speed) as a time multiplier.</summary>
    public static double SpeedFactor(string? speed) => speed switch
    {
        "slow" => 1.6,
        "fast" => 0.55,
        _ => 1.0,
    };

    /// <summary>How long one viewer's board plays an update: what it was sent, step by step.</summary>
    public static double EstimateMs(List<CardMotion> motions, List<TableStepView> steps, string? speed)
    {
        double total = 0;
        // v0.59: the cells whose cards are in front of the table, and whether those stepped aside already
        var (fronts, aside) = (new HashSet<int>(), false);
        foreach (var number in motions.Select(m => m.Step).Concat(steps.Select(s => s.Step)).Distinct().Order())
        {
            var step = motions.Where(m => m.Step == number).ToList();
            if (motions.Any(m => m.Effect != null)) total += Aside(step);
            var shuffles = step.Any(m => m.Kind == CardMotionKindEnum.Shuffle);
            // v0.61: how long the longest of these takes, each shown its own way
            double Longest(CardMotionKindEnum kind, int ms) => step.Where(m => m.Kind == kind).Select(m => ms * MoveTiming.Share(m.Animation)).DefaultIfEmpty(0).Max();
            var longest = MoveTiming.StepMs(step.Where(m => m.Kind == CardMotionKindEnum.Move).ToList(),
                steps.Where(s => s.Step == number).SelectMany(s => s.Opens ?? []).ToHashSet());
            longest = new[] { longest, Longest(CardMotionKindEnum.Shuffle, ShuffleMs), Longest(CardMotionKindEnum.Flip, FlipMs), Longest(CardMotionKindEnum.Peek, MoveTiming.PeekMs) }.Max();
            // A shuffle shows the new order in its own time
            if (!shuffles) longest = Math.Max(longest, steps.Where(s => s.Step == number && s.Sorted).Select(s => SortMs * MoveTiming.Share(s.Sorting)).DefaultIfEmpty(0).Max());
            // Values change once the cards have landed
            longest += steps.Where(s => s.Step == number).Sum(s => s.Values);
            // v0.59: what the step changes and moves begins as its effect touches; several touch in the same moment (the latest)
            var effects = step.Where(m => m.Effect != null).Select(m => Card_Game_Engine.Engine.Effects.EffectCatalog.TimesOf(m.Effect!)).ToList();
            if (effects.Count > 0)
            {
                var contact = effects.Max(e => e.Contact);
                longest = Math.Max(contact + longest, effects.Max(e => contact - e.Contact + e.Over));
            }

            total += longest * SpeedFactor(speed) +
                     step.Where(m => m.Kind == CardMotionKindEnum.Pause).Sum(m => m.Seconds * 1000);
        }

        return total + (fronts.Count > 0 ? Card_Game_Engine.Engine.Effects.EffectCatalog.HomeMs * SpeedFactor(speed) : 0);

        // Cards in front make room before something else happens on the table; a step that moves them takes them from there
        double Aside(List<CardMotion> step)
        {
            var moves = step.Where(m => m.Kind == CardMotionKindEnum.Move).ToList();
            fronts.ExceptWith(moves.Select(m => m.From));
            var waits = fronts.Count > 0 && !aside && (moves.Count > 0 || step.Any(m => m.Effect is { Kind: not Card_Game_Engine.Engine.Effects.EffectCatalog.InFront }));
            aside |= waits;
            foreach (var cell in step.Where(m => m.Effect is { Kind: Card_Game_Engine.Engine.Effects.EffectCatalog.InFront }).SelectMany(m => m.Effect!.Targets))
                if (cell.Cell is { } id && fronts.Add(id)) aside = false;
            return waits ? Card_Game_Engine.Engine.Effects.EffectCatalog.AsideMs * SpeedFactor(speed) : 0;
        }
    }
}

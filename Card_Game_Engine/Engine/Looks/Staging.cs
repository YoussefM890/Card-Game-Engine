using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Line = Card_Game_Engine.Engine.Appearance.AnimationCatalog;

namespace Card_Game_Engine.Engine.Looks;

/// <summary>
/// v0.61: what is played of what the cards did: each motion with the look the game gives it (<see cref="AnimationCatalog"/>)
/// unless its step has one of its own. Worked out here only, so the time the server waits and what the browsers play can't
/// differ. Steps nobody watches one after the other are made one, so the table is drawn once for all of them: those that
/// take no time, and a deal that is shown fast, at once or not at all.
/// A game that says nothing about its animations is played from the very same lists as before.
/// </summary>
public static class Staging
{
    /// <summary>So many cards that go from one place to several, step after step, are dealt; fewer are cards that move.</summary>
    public const int DealFrom = 4;

    /// <summary>What a browser is sent (motions and steps have the same numbers in both).</summary>
    public sealed record Played(IReadOnlyList<RecordedMotion> Motions, IReadOnlyList<TableStep> Steps);

    public static Played Of(Room room)
    {
        var (motions, steps, look) = (room.PendingMotions, room.Table.Pending, room.Appearance);
        var sounds = look?.Sounds;
        var changes = AnimationCatalog.Lines.Any(line => AnimationCatalog.Of(look, line.Id) != null) || sounds?.ContainsKey(Line.Deal) == true;
        if (!changes && motions.All(m => m.Look.Animation == 0) && steps.All(s => s.Sorting == null)) return new(motions, steps);

        // The motions of one step, in order, and which of them deal
        var groups = motions.GroupBy(m => m.Step).Select(g => new Group(g.Key, g.ToList())).ToList();
        FindDeals(groups);

        var (deal, played, numbers) = (AnimationCatalog.Of(look, Line.Deal), new List<RecordedMotion>(motions.Count), new Dictionary<int, int>());
        for (var i = 0; i < groups.Count; i++)
        {
            // The groups shown as one: from here on, all of a deal, or all that take no time
            var (first, last) = (groups[i], i);
            if (first.Deal != null && deal != null)
                while (last + 1 < groups.Count && groups[last + 1].Deal == first.Deal) last++;
            else if (first.Deal == null && AllStill(first))
                while (last + 1 < groups.Count && groups[last + 1].Deal == null && AllStill(groups[last + 1])) last++;
            var number = groups[last].Step;
            for (; i <= last; i++)
            {
                if (groups[i].Step != number) numbers[groups[i].Step] = number;
                foreach (var motion in groups[i].Motions) played.Add(motion with { Step = number, Look = LookOf(motion, groups[i]) });
            }

            i = last;
        }

        return new(played, Joined(steps, numbers, groups, look));

        bool AllStill(Group group) => group.Motions.All(m => m.Kind is not (CardMotionKindEnum.Pause or CardMotionKindEnum.Effect or CardMotionKindEnum.Peek) &&
                                                             MoveLooks.IsInstant(LookOf(m, group).Animation));

        MoveLook LookOf(RecordedMotion motion, Group group)
        {
            var own = motion.Look;
            var line = motion.Kind switch
            {
                CardMotionKindEnum.Move => motion.Swap ? Line.Swap : group.Deal != null ? Line.Deal : Line.Move,
                CardMotionKindEnum.Shuffle => Line.Shuffle,
                CardMotionKindEnum.Flip or CardMotionKindEnum.Peek => Line.Turn,
                _ => null,
            };
            if (line == null || own.IsOwn) return own;
            // A deal with a sound of its own is heard once: as the first of its cards sets off
            if (line == Line.Deal && own.Sound == null && sounds?.ContainsKey(Line.Deal) == true)
                own = ReferenceEquals(motion, group.Deal!.First) ? own with { Sound = Line.Deal } : own with { Hushed = true };
            return AnimationCatalog.Of(look, line) switch
            {
                AnimationCatalog.None => own with { Animation = MoveLooks.Still },
                AnimationCatalog.Fast => own with { Animation = MoveLooks.Quick },
                AnimationCatalog.Glow => own with { Animation = MoveLooks.Glows },
                AnimationCatalog.Glide => own with { Animation = MoveLooks.Glides },
                AnimationCatalog.AtOnce => own with { Animation = MoveLooks.AtOnce },
                AnimationCatalog.SlamsDown => own with { Lands = MoveLooks.SlamsDown },
                // (a card that is just there is silent, unless the game has a sound for a card that lands)
                AnimationCatalog.Fades => own with { Leaves = MoveLooks.Fades, Lands = MoveLooks.Appears, Sound = own.Sound ?? sounds?.GetValueOrDefault("card.place") },
                _ => own,
            };
        }
    }

    /// <summary>One step's motions; <see cref="Deal"/>: what it is a part of.</summary>
    private sealed class Group(int step, List<RecordedMotion> motions)
    {
        public int Step => step;
        public List<RecordedMotion> Motions => motions;
        public Dealt? Deal { get; set; }

        /// <summary>The one cell its cards all leave, when the step does nothing but move cards the game's way.</summary>
        public int? From { get; } = motions.All(m => m.Kind == CardMotionKindEnum.Move && !m.Swap && !m.Look.IsOwn && m.From == motions[0].From) ? motions[0].From : null;
    }

    private sealed record Dealt(RecordedMotion First);

    /// <summary>A deal: cards that go from one place to several, in one step or in steps right after each other.</summary>
    private static void FindDeals(List<Group> groups)
    {
        for (var i = 0; i < groups.Count;)
        {
            var end = i + 1;
            if (groups[i].From is { } from)
            {
                while (end < groups.Count && groups[end].From == from) end++;
                var run = groups.GetRange(i, end - i);
                var moves = run.SelectMany(g => g.Motions).ToList();
                if (run.Any(g => To(g.Motions) > 1) || To(moves) > 1 && moves.Sum(m => m.Count) >= DealFrom)
                {
                    var deal = new Dealt(moves[0]);
                    run.ForEach(g => g.Deal = deal);
                }
            }

            i = end;
        }

        static int To(List<RecordedMotion> moves) => moves.Select(m => m.To).Distinct().Count();
    }

    /// <summary>
    /// The table steps with those shown as one made one (<paramref name="numbers"/>: a step → the last one it is shown with), each
    /// with how its cards are put in order. What changed in between without a motion goes with them.
    /// </summary>
    private static List<TableStep> Joined(IReadOnlyList<TableStep> steps, Dictionary<int, int> numbers, List<Group> groups, GameAppearance? look)
    {
        var sort = new MoveLook(Animation: AnimationCatalog.Of(look, Line.Sort) switch { AnimationCatalog.None => MoveLooks.Still, AnimationCatalog.Fast => MoveLooks.Quick, _ => 0 });
        var shuffle = new MoveLook(Animation: AnimationCatalog.Of(look, Line.Shuffle) switch { AnimationCatalog.None => MoveLooks.Still, AnimationCatalog.Fast => MoveLooks.Quick, _ => 0 });
        var shuffles = groups.SelectMany(g => g.Motions).Where(m => m.Kind == CardMotionKindEnum.Shuffle).GroupBy(m => m.Step)
            .ToDictionary(g => g.Key, g => g.First().Look is { IsOwn: true } own ? own : shuffle);
        var ends = numbers.GroupBy(n => n.Value).Select(g => (From: g.Min(n => n.Key), To: g.Key)).ToList();
        var made = new List<TableStep>(steps.Count);
        foreach (var step in steps)
        {
            var number = ends.Find(e => step.Step >= e.From && step.Step < e.To) is { To: > 0 } end ? end.To : step.Step;
            // (a cell that was shuffled shows its new order as the shuffle is shown)
            var sorted = shuffles.GetValueOrDefault(step.Step) ?? (step.Sorting is { IsOwn: true } own ? own : sort with { Sound = step.Sorting?.Sound });
            if (made.Count > 0 && made[^1].Step == number) made[^1] = made[^1].With(step) with { Sorting = sorted };
            else made.Add(step with { Step = number, Sorting = sorted });
        }

        return made;
    }
}

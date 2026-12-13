using Card_Game_Engine.Engine.Triggers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// Finds rules that ran (or didn't) in a way their maker probably didn't mean, while the game plays. Each trap is
/// logged and told to the host once. Both come from real AI-made games (Sonnet's Crown & Sabotage, 2026-12-02).
/// </summary>
public static class TrapDetector
{
    /// <summary>
    /// A rule's inner rules are decided when the rule fires, before any of its actions run. After its last action,
    /// an inner rule that was skipped but would run now because of new <i>variable</i> values was probably meant to
    /// see them (e.g. "add 1 to Cards played" then an inner "Cards played = 4" that never runs). One that would run
    /// only because cards moved is left alone: that's how either/or branches look ("burn the strongest card" for
    /// each cell: once one burns, the other's comparison changes). So is one whose sibling ran on a condition that
    /// no longer holds: the two swapped, which is an either/or written on a variable (Blackjack's dealer: "under
    /// 17: draw" ran, the total passed 17, and "17 or more: stand" is meant for the next time the rule fires).
    /// </summary>
    public static void AfterRule(Room room, RuleBatch batch)
    {
        var live = GameSnapshot.LiveOf(room);
        var now = new TriggerContext(room, live, live) { IsEventCheck = true };
        var cardsOnly = new GameSnapshot(room.Grid, room.Players, batch.VariablesThen);
        var cardsOnlyNow = new TriggerContext(room, cardsOnly, cardsOnly) { IsEventCheck = true };
        var swapped = false;
        room.Quietly(() => swapped = batch.Decisions.Any(d =>
            d.Ran && d.Inner.Triggers.Any(IsStateTrigger) && !RuleService.AreTriggersSatisfied(d.Inner, now)));
        if (swapped) return;
        foreach (var (inner, ran) in batch.Decisions)
        {
            if (ran || !inner.Triggers.Any(IsStateTrigger)) continue;
            // Worked out after the moment the rule was decided: a formula failing here isn't a game problem.
            var wouldRunNow = false;
            var cardsAlone = false;
            room.Quietly(() =>
            {
                wouldRunNow = RuleService.AreTriggersSatisfied(inner, now);
                cardsAlone = wouldRunNow && RuleService.AreTriggersSatisfied(inner, cardsOnlyNow);
            });
            if (!wouldRunNow || cardsAlone) continue;

            var innerName = Sentences.RuleName(room, inner);
            var condition = inner.Triggers.Where(IsStateTrigger).Select(t => Sentences.Describe(t, room)).FirstOrDefault();
            room.ReportTrap(
                $"{innerName} was checked when {Sentences.RuleName(room, batch.Rule)} fired, before its actions ran, so " +
                $"it was skipped; with the new values it would run{(condition == null ? "" : $" ({condition})")}. " +
                "Inner rules see the game as it was when their rule fired. To react to values the rule just changed, " +
                "make it a rule of its own with a Condition trigger.");
        }
    }

    /// <summary>
    /// After Game Start: a rule waiting for its condition to become true that was already true before the start and
    /// still is never runs (e.g. Phase starts as Setup and Game Start sets it to Setup again).
    /// </summary>
    public static void AfterGameStart(Room room, RunState run)
    {
        if (run.StartBefore == null) return;
        var live = GameSnapshot.LiveOf(room);
        foreach (var rule in room.Rules)
        {
            if (run.Fired.Contains(rule)) continue;
            foreach (var trigger in rule.Triggers.Where(t => t.Id == (int)TriggerEnum.Condition))
            {
                if (!ConditionTrigger.IsOnChange(trigger) || ConditionTrigger.ConditionOf(trigger) is not { } condition)
                    continue;
                var stuck = false;
                room.Quietly(() => stuck = ConditionTrigger.Holds(condition, room, run.StartBefore)
                                           && ConditionTrigger.Holds(condition, room, live));
                if (!stuck) continue;
                room.ReportTrap(
                    $"{Sentences.RuleName(room, rule)} waits for \"{condition}\" to become true, but it was already true " +
                    "when the game started (starting values) and still is, so it never runs. Give the variables it " +
                    "reads a different starting value, or start this part from Game Start itself.");
            }
        }
    }

    private static bool IsStateTrigger(Trigger trigger) =>
        EngineRegistry.GetTrigger(trigger.Id)?.Definition is TriggerDefinition { Kind: TriggerKindEnum.Condition };
}

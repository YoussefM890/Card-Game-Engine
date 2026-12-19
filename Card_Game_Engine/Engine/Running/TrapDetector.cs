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

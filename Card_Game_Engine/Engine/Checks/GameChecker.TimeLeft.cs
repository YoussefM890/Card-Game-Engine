using System.Globalization;
using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Engine.Triggers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>v0.60: rules that start when a timer has so much time left. (The builder says the same beside the box: time-left.ts.)</summary>
public static partial class GameChecker
{
    /// <summary>The rules that start at a moment of a timer, or at its end.</summary>
    private static bool StartedBy(Trigger trigger, TimerDefinition timer) =>
        trigger.Id == (int)TriggerEnum.TimerEnds && TimerEndsTrigger.Fits(trigger, timer) || TimeLeftTrigger.Fits(trigger, timer);

    private static string? LeftOf(Trigger trigger) => RetrievalUtils.GetStringParameterValue(trigger.Parameters, TriggerParameterEnum.TimeLeft)?.Trim();

    private static void CheckTimeLeft(Context c, List<TimerDefinition> timers, List<(Action Step, Rule Rule, string Path)> steps, List<GameCheck> checks)
    {
        foreach (var (rule, path, _) in c.AllRulesWithPicks())
        foreach (var trigger in (rule.Triggers ?? new()).Where(t => t.Id == (int)TriggerEnum.TimeLeft))
        {
            if (LeftOf(trigger) is not { Length: > 0 } left) continue; // (said by CheckParameters)
            var timer = timers.FirstOrDefault(t => TimeLeftTrigger.Fits(trigger, t));
            if (TimeLeftTrigger.Plain(trigger) is not { } amount)
            {
                if (Expression.TypeOf(left, c.Schema, c.FormulaNames) is { Kind: not (FormulaKind.Number or FormulaKind.Unknown) } gives)
                    checks.Add(new(CheckSeverityEnum.Error, $"{path}: how much time is left is a number, and {left} gives {gives.Words}."));
                continue;
            }

            if (timer != null && NeverLeft(timer, amount, TimeLeftTrigger.InPercent(trigger), LongestTime(timer, steps)) is var (severity, why) && why != null)
                checks.Add(new(severity, $"{path}: {why}"));
        }
    }

    /// <summary>Why a timer never comes down to so much time left (null: it does, or nobody knows before it is played).</summary>
    /// <param name="longest">The most seconds it has, as far as the game says it (null: it can't be known).</param>
    private static (CheckSeverityEnum Severity, string? Why) NeverLeft(TimerDefinition timer, double amount, bool percent, double? longest)
    {
        var name = timer.Name.Trim();
        string N(double number) => number.ToString("0.##", CultureInfo.InvariantCulture);
        if (amount <= 0)
            return (CheckSeverityEnum.Error, $"with {N(amount)} {(percent ? "percent" : "seconds")} left its time is over, so this rule never runs. Let it run when {name} ends.");
        if (percent)
            return (CheckSeverityEnum.Error, amount < 100 ? null
                : $"{N(amount)} percent is {(amount > 100 ? "more than " : "")}all of its time, so {name} never comes down to it and this rule never runs. Write less than 100: 50 is half of its time.");
        return (CheckSeverityEnum.Warning, longest is not { } seconds || amount < seconds ? null
            : $"{name} runs {N(seconds)} seconds, so it never comes down to {N(amount)} and this rule never runs. Write less than {N(seconds)}.");
    }

    /// <summary>The most seconds a timer can have by the game's own words (the host may choose others); null: a formula says it, or it can get more.</summary>
    private static double? LongestTime(TimerDefinition timer, List<(Action Step, Rule Rule, string Path)> steps)
    {
        var longest = timer.PlainSeconds;
        foreach (var (step, _, _) in steps.Where(s => timer.Is(Given(s.Step, P.Timer))))
        {
            if (Given(step, P.Seconds) is not { } seconds) continue;
            if (step.Id == (int)ActionEnum.ChangeTimer && Given(step, P.TimerChange) != ChangeTimerAction.Add) continue;
            if (!double.TryParse(seconds.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return null;
            if (step.Id == (int)ActionEnum.StartTimer) longest = longest == null ? null : Math.Max(longest.Value, number);
            else if (number > 0) return null;
        }

        return longest;
    }
}

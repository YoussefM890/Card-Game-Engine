using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// v0.60: a timer has so much time left (10 seconds; half of its time). Fired by name (<see cref="Services.RuleService.TellTimerEnds"/>)
/// each time the timer comes from more time down to it, with the player it runs for as me.
/// </summary>
public class TimeLeftTrigger : ITriggerHandler
{
    public const string Seconds = "seconds", Percent = "percent";

    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.TimeLeft, Key = "timeLeft", Display = "Timer Has Time Left",
        Feature = BuilderFeatures.Timers,
        Sentence = "{timer} has {left} {unit} left",
        Description = "Fires when a timer comes down to so much time left: a warning in the last 10 seconds, something new at half time. " +
                      "\"me\" is the player the timer runs for. Given more time, it fires again when the timer comes down to it again. " +
                      "While a question is open, rules that only show or play something run at once, the others after the answer.",
        Kind = TriggerKindEnum.Event,
        Required = new() { new[] { (int)P.Timer }, new[] { (int)P.TimeLeft } },
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Timer, Key = "timer", Display = "Timer", Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Timers,
                Description = "One of the game's timers.",
            },
            new()
            {
                Id = (int)P.TimeLeft, Key = "left", Display = "How much is left", Type = ParameterTypeEnum.Formula,
                Description = "A number or a formula, less than the timer's whole time: 10 (seconds), or 50 (percent, half of its time).",
            },
            new()
            {
                Id = (int)P.TimeUnit, Key = "unit", Display = "Counted in", Type = ParameterTypeEnum.Select, Default = Seconds,
                Description = "Seconds, or percent of its time.",
                Options = new()
                {
                    new(Seconds, "seconds"),
                    new(Percent, "percent", "Percent of its time. 50 is half of it: when its ring is half full. The host's time and time added to it count."),
                },
            },
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context) => false;

    public static bool Fits(Trigger trigger, TimerDefinition timer) =>
        trigger.Id == (int)TriggerEnum.TimeLeft && timer.Is(RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.Timer));

    public static bool InPercent(Trigger trigger) =>
        string.Equals(RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.TimeUnit)?.Trim(), Percent, StringComparison.OrdinalIgnoreCase);

    /// <summary>The number written for it (null: a formula, or nothing).</summary>
    public static double? Plain(Trigger trigger) =>
        double.TryParse((RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.TimeLeft) ?? "").Trim().Replace(',', '.'),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>What it says now, in seconds or percent, as it is written (null: nothing is). Throws when its formula can't be worked out.</summary>
    public static double? Amount(Trigger trigger, Func<ExpressionContext> formulas) =>
        Plain(trigger) ?? (RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.TimeLeft)?.Trim() is { Length: > 0 } formula
            ? Expression.Evaluate(formula, formulas()).AsNumber() : null);
}

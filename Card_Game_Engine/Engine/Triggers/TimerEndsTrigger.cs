using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// v0.60: a timer's time is over. Fired by name (<see cref="Services.RuleService.TellTimerEnds"/>) with the player it ran for as me.
/// </summary>
public class TimerEndsTrigger : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.TimerEnds, Key = "timerEnds", Display = "Timer Ends",
        Feature = BuilderFeatures.Timers,
        Sentence = "{timer} ends",
        Description = "Fires when a timer's time is over: the turn passes, the round ends, a card falls. \"me\" is the player the timer " +
                      "ran for (nobody, if it was started for no player). A timer that is stopped or started again doesn't end. " +
                      "Rules are never looked at because time passes: this is the way to act on it.",
        Kind = TriggerKindEnum.Event,
        Required = new() { new[] { (int)P.Timer } },
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Timer, Key = "timer", Display = "Timer", Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Timers,
                Description = "One of the game's timers.",
            },
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context) => false;

    public static bool Fits(Trigger trigger, TimerDefinition timer) => timer.Is(RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.Timer));
}

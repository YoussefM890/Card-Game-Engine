using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// Matches when a formula condition is true, e.g. max(game.players.Score) >= 21, Alice.Score - Bob.Score > 10,
/// game.Phase = Play and cell(4).cards.count = 0. "On change" fires when the condition becomes true.
/// </summary>
public class ConditionTrigger : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.Condition, Key = "condition", Display = "Condition", Sentence = "{condition}",
        Required = new() { new[] { (int)P.Condition } },
        Description = "Matches when a formula is true, e.g. max(game.players.Score) >= 21 or game.Phase = Play and cell(4).cards.count = 0.",
        Module = Modules.Variables,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Condition, Key = "condition", Display = "Condition",
                Description = "e.g. max(game.players.Score) >= 21, Alice.Score - Bob.Score > 10, game.Phase = Play and cell(4).cards.count = 0",
            },
            TriggerParams.Behavior(
                "Triggers when the condition becomes true",
                "Triggers after every action while the condition is true"),
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context)
    {
        var condition = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.Condition);
        if (string.IsNullOrWhiteSpace(condition)) return false;

        if (!Holds(condition, context.Room, context.After, context.Me)) return false;
        return !IsOnChange(trigger) || context.IsEventCheck || !Holds(condition, context.Room, context.Before, context.Me);
    }

    /// <summary>The condition text of a Condition trigger (null if it has none).</summary>
    internal static string? ConditionOf(Trigger trigger) =>
        RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.Condition) is { Length: > 0 } c && !string.IsNullOrWhiteSpace(c)
            ? c
            : null;

    /// <summary>"Triggers when the condition becomes true" (the default) rather than after every action.</summary>
    internal static bool IsOnChange(Trigger trigger) =>
        RetrievalUtils.GetIntParameterValue(trigger.Parameters, P.TriggerBehavior,
            (int)TriggerBehaviourOptionEnum.OnChange) == (int)TriggerBehaviourOptionEnum.OnChange;

    internal static bool Holds(string condition, Room room, GameSnapshot state, int? me = null)
    {
        try
        {
            return Expression.Evaluate(condition, new ExpressionContext(room, state, me)).AsBool();
        }
        catch (ExpressionException e)
        {
            room.ReportFormulaProblem("A rule's condition", condition, e.Message);
            return false;
        }
    }
}

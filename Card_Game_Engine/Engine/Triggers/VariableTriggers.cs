using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// Matches when a variable's value meets a comparison. For player/team variables it checks the chosen
/// player/team, or matches when any of them does. Numbers compare by value, choices by their order,
/// other types only with = and &lt;&gt;.
/// </summary>
public class VariableTrigger : ITriggerHandler
{
    private static ParameterDefinition Compare(P id, string key, string display, params P[] excludes) => new()
    {
        Id = (int)id, Key = key, Display = display, Type = ParameterTypeEnum.VariableValue,
        DependsOn = (int)P.Variable, CannotBeUsedWith = excludes.Select(e => (int)e).ToList(),
    };

    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.Variable, Key = "variable", Display = "Variable",
        // v0.50: reads like "Turn is Player 1" (the value is shown by name in the builder, not as its id)
        Sentence = "{variable}[ of {player}][ of team {team}][ is {equalTo}][ is not {notEqualTo}][ is less than {lessThan}][ is more than {greaterThan}]",
        Description = "Matches when a variable meets a comparison (=, <>, <, >).",
        Module = Modules.Variables,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Variable, Key = "variable", Display = "Variable", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                // Card variables never change during play, so they can't trigger anything
                VariableScopes = new()
                {
                    VariableScopeEnum.Game, VariableScopeEnum.Player,
                    VariableScopeEnum.Team,
                },
            },
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "For player (default any)",
                Description = "Player variables: this player's value. Team variables: their team's value.",
                Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Players,
                CannotBeUsedWith = new() { (int)P.Team },
            },
            new()
            {
                Id = (int)P.Team, Key = "team", Display = "For team (default any)",
                Description = "Team variables: this team's value. Player variables: any of its members' values.",
                Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Teams,
                CannotBeUsedWith = new() { (int)P.Player }, Module = Modules.Teams,
            },
            Compare(P.EqualTo, "equalTo", "Equal To =", P.NotEqualTo, P.LessThan, P.GreaterThan),
            Compare(P.NotEqualTo, "notEqualTo", "Not Equal To <>", P.EqualTo),
            Compare(P.LessThan, "lessThan", "Less Than <", P.EqualTo),
            Compare(P.GreaterThan, "greaterThan", "Greater Than >", P.EqualTo),
            TriggerParams.Behavior(
                "Triggers when the value changes and then meets the condition",
                "Triggers after every action while the value meets the condition"),
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context)
    {
        var parameters = trigger.Parameters;
        var room = context.Room;
        var variableId = RetrievalUtils.GetIntParameterValue(parameters, P.Variable);
        var def = variableId is { } id ? room.GetVariable(id) : null;
        if (def == null)
        {
            Console.WriteLine($"Variable trigger: variable {variableId} does not exist; ignored.");
            return false;
        }

        // Comparison values may be formulas (e.g. me.Bid or max(game.players.Score)), worked out per owner.
        var comparisons = new List<(P Op, string Raw)>();
        foreach (var op in new[] { P.EqualTo, P.NotEqualTo, P.LessThan, P.GreaterThan })
        {
            var raw = RetrievalUtils.GetStringParameterValue(parameters, op);
            if (raw != null) comparisons.Add((op, raw));
        }

        if (comparisons.Count == 0)
        {
            Console.WriteLine($"Variable trigger on {def.Name}: no comparison given; ignored.");
            return false;
        }

        var onChange = RetrievalUtils.GetIntParameterValue(parameters, P.TriggerBehavior,
            (int)TriggerBehaviourOptionEnum.OnChange) == (int)TriggerBehaviourOptionEnum.OnChange;

        var player = RetrievalUtils.GetIntParameterValue(parameters, P.Player);
        var team = RetrievalUtils.GetIntParameterValue(parameters, P.Team);
        var owners = VariableOwners.Resolve(def, room,
            player is { } p ? new[] { p } : null,
            team is { } t ? new[] { t } : null);

        var formulas = new ExpressionContext(room, context.After);
        return owners.Any(owner =>
        {
            var after = context.After.Variables.Get(def.Id, owner);
            if (after == null) return false;
            if (onChange && !context.IsEventCheck && context.Before.Variables.Get(def.Id, owner) == after)
                return false;
            var ownerFormulas = formulas.ForOwner(def, owner);
            return comparisons.All(cmp =>
                Matches(def, after, cmp.Op, Expression.ValueFor(def, cmp.Raw, ownerFormulas)));
        });
    }

    private static bool Matches(VariableDefinition def, string value, P op, string target)
    {
        var order = VariableValues.Compare(def, value, target);
        return op switch
        {
            P.EqualTo => VariableValues.Same(def, value, target),
            P.NotEqualTo => !VariableValues.Same(def, value, target),
            P.LessThan => order < 0,
            P.GreaterThan => order > 0,
            _ => false,
        };
    }
}

using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// Matches when a variable's value meets a comparison, or (v0.51) whenever it changes. For player/team variables it
/// checks the chosen players/teams, or matches when any of them does. Numbers compare by value, choices by their
/// order, other types only with = and &lt;&gt;. On change and Whenever it changes start the rule once for each player
/// or side whose value changed, and the rule reads that player or side as "changed" (v0.51). A card variable
/// (v0.51 layer 1b) is watched on every card: the rule runs once for each card whose value a rule changed (or reset),
/// and reads that card as "changed".
/// </summary>
public class VariableTrigger : ITriggerHandler, IGivesWhatHappened
{
    private static ParameterDefinition Compare(P id, string key, string display, params P[] excludes) => new()
    {
        Id = (int)id, Key = key, Display = display, Type = ParameterTypeEnum.VariableValue,
        DependsOn = (int)P.Variable, CannotBeUsedWith = excludes.Select(e => (int)e).ToList(),
    };

    private static readonly P[] Comparisons = { P.EqualTo, P.NotEqualTo, P.LessThan, P.GreaterThan };

    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.Variable, Key = "variable", Display = "Variable",
        // v0.50: reads like "Turn is Player 1" (the value is shown by name in the builder, not as its id)
        Sentence = "{variable}[ of {player}][ of team {team}][ is {equalTo}][ is not {notEqualTo}][ is less than {lessThan}][ is more than {greaterThan}][ ({triggerBehavior})]",
        Description = "Matches when a variable meets a comparison (=, <>, <, >), or whenever it changes.",
        Module = Modules.Variables,
        ComesWith = new() { new[] { (int)P.Variable } },
        NeedsWith = new()
        {
            new((int)P.TriggerBehavior, Comparisons.Select(c => (int)c).ToArray())
                { Unless = new() { ((int)TriggerBehaviourOptionEnum.WheneverItChanges).ToString() } },
        },
        Gives = new() { new("changed", "the player, side or card whose variable changed", "changed.Score") },
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Variable, Key = "variable", Display = "Variable", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                // v0.51: card variables too, now that rules change them
                VariableScopes = new()
                {
                    VariableScopeEnum.Game, VariableScopeEnum.Player,
                    VariableScopeEnum.Team, VariableScopeEnum.Card,
                },
            },
            new()
            {
                // v0.51: picked, or worked out (game.Turn, row.Player), like every other player box
                Id = (int)P.Player, Key = "player", Display = "For players (default any)",
                Description = "Player variables: these players' values. Team variables: their teams' values. " +
                              "Picked, or a formula such as game.Turn or row.Player.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
                CannotBeUsedWith = new() { (int)P.Team },
                AppliesToScopes = new() { VariableScopeEnum.Player, VariableScopeEnum.Team }, // v0.53: not for a game or card variable
            },
            new()
            {
                Id = (int)P.Team, Key = "team", Display = "For teams (default any)",
                Description = "Team variables: these teams' values. Player variables: any of their members' values. " +
                              "Picked, or a formula such as me.Side.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams,
                CannotBeUsedWith = new() { (int)P.Player }, Module = Modules.Teams,
                AppliesToScopes = new() { VariableScopeEnum.Team, VariableScopeEnum.Player }, // v0.53
            },
            Compare(P.EqualTo, "equalTo", "Equal To =", P.NotEqualTo, P.LessThan, P.GreaterThan),
            Compare(P.NotEqualTo, "notEqualTo", "Not Equal To <>", P.EqualTo),
            Compare(P.LessThan, "lessThan", "Less Than <", P.EqualTo),
            Compare(P.GreaterThan, "greaterThan", "Greater Than >", P.EqualTo),
            WithWhenever(TriggerParams.Behavior(
                "Triggers when the value changes and then meets the condition",
                "Triggers after every action while the value meets the condition")),
        },
    };

    /// <summary>v0.51: the third behaviour, only this trigger has it (a Condition has no value of its own to watch).</summary>
    private static ParameterDefinition WithWhenever(ParameterDefinition behaviour) => behaviour with
    {
        Options = behaviour.Options.Append(new OptionDefinition(
            ((int)TriggerBehaviourOptionEnum.WheneverItChanges).ToString(), "Whenever It Changes",
            "Triggers after every action that leaves a new value (no comparison needed)")).ToList(),
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context) => Occasions(trigger, context).Count > 0;

    public IReadOnlyList<Happened> Occasions(Trigger trigger, TriggerContext context)
    {
        var none = Array.Empty<Happened>();
        var parameters = trigger.Parameters;
        var room = context.Room;
        var variableId = RetrievalUtils.GetIntParameterValue(parameters, P.Variable);
        var def = variableId is { } id ? room.GetVariable(id) : null;
        if (def == null)
        {
            Console.WriteLine($"Variable trigger: variable {variableId} does not exist; ignored.");
            return none;
        }

        var behaviour = (TriggerBehaviourOptionEnum)RetrievalUtils.GetIntParameterValue(parameters, P.TriggerBehavior,
            (int)TriggerBehaviourOptionEnum.OnChange)!.Value;

        // Comparison values may be formulas (e.g. me.Bid or max(game.players.Score)), worked out per owner.
        var comparisons = new List<(P Op, string Raw)>();
        foreach (var op in Comparisons)
        {
            var raw = RetrievalUtils.GetStringParameterValue(parameters, op);
            // (v0.63: an empty one is not filled in yet, as the checker says; it compared with 0, No or the first choice)
            if (!string.IsNullOrWhiteSpace(raw)) comparisons.Add((op, raw));
        }

        var whenever = behaviour == TriggerBehaviourOptionEnum.WheneverItChanges;
        if (comparisons.Count == 0 && !whenever)
        {
            Console.WriteLine($"Variable trigger on {def.Name}: no comparison given; ignored.");
            return none;
        }

        var formulas = new ExpressionContext(room, context.After, context.Me);
        if (def.Scope == VariableScopeEnum.Card) return CardOccasions(def, behaviour, comparisons, context, formulas);
        var owners = VariableOwners.Resolve(def, room,
            PlayerIds(RetrievalUtils.GetStringParameterValue(parameters, P.Player), room, formulas),
            TeamIds(RetrievalUtils.GetStringParameterValue(parameters, P.Team), formulas));

        bool Holds(int owner, string after)
        {
            var ownerFormulas = formulas.ForOwner(def, owner);
            return comparisons.All(cmp => Matches(def, after, cmp.Op, Expression.ValueFor(def, cmp.Raw, ownerFormulas)));
        }

        // Continuous: one match, as before (nothing "changed" to name)
        if (behaviour == TriggerBehaviourOptionEnum.Continuous)
            return owners.Any(owner => context.After.Variables.Get(def.Id, owner) is { } after && Holds(owner, after))
                ? new[] { new Happened() }
                : none;

        var occasions = new List<Happened>();
        foreach (var owner in owners)
        {
            var after = context.After.Variables.Get(def.Id, owner);
            if (after == null) continue;
            var changed = context.Before.Variables.Get(def.Id, owner) != after;
            // On change counts as changed at the moment of an event (inner rules of a button); Whenever it changes
            // needs a real new value, which an event moment never has.
            if (whenever ? !changed : !(changed || context.IsEventCheck) || !Holds(owner, after)) continue;
            occasions.Add(def.Scope switch
            {
                VariableScopeEnum.Player => new Happened { ChangedPlayer = owner },
                VariableScopeEnum.Team => new Happened { ChangedTeam = owner },
                _ => new Happened(),
            });
        }

        return occasions;
    }

    /// <summary>
    /// A card variable, on every card on the board: its value is the one a rule set (kept with the game's values, so
    /// the moment before and after each have theirs), else the card's own. Comparisons are worked out about each card
    /// (this = the card).
    /// </summary>
    private static IReadOnlyList<Happened> CardOccasions(VariableDefinition def, TriggerBehaviourOptionEnum behaviour,
        List<(P Op, string Raw)> comparisons, TriggerContext context, ExpressionContext formulas)
    {
        var room = context.Room;
        var whenever = behaviour == TriggerBehaviourOptionEnum.WheneverItChanges;
        var occasions = new List<Happened>();
        for (var cell = 0; cell < context.After.Grid.Count; cell++)
        {
            foreach (var card in context.After.Grid[cell].Cards)
            {
                string after, before;
                try
                {
                    var own = room.CardValues.Own(card, def);
                    after = context.After.Variables.Get(def.Id, card.Id) ?? own;
                    before = context.Before.Variables.Get(def.Id, card.Id) ?? own;
                }
                catch (ExpressionException)
                {
                    continue; // its formula fails: said when the game started
                }

                var about = formulas.WithCard(card);
                bool Holds() => comparisons.All(cmp => Matches(def, after, cmp.Op, Expression.ValueFor(def, cmp.Raw, about)));
                if (behaviour == TriggerBehaviourOptionEnum.Continuous)
                {
                    if (Holds()) return new[] { new Happened() };
                    continue;
                }

                var changed = !VariableValues.Same(def, before, after);
                if (whenever ? !changed : !(changed || context.IsEventCheck) || !Holds()) continue;
                occasions.Add(new Happened { ChangedCard = card.Id });
            }
        }

        return occasions;
    }

    /// <summary>Players named by id, by name or worked out (game.Turn, row.Player); null: none named (any).</summary>
    private static List<int>? PlayerIds(string? text, Room room, ExpressionContext formulas)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Card_Game_Engine.Engine.Picks.PickCells.Parts(text)
            .SelectMany(part => int.TryParse(part, out var id) ? new List<int> { id } : RefLists.PlayersOf(part, formulas))
            .ToList();
    }

    private static List<int>? TeamIds(string? text, ExpressionContext formulas)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Card_Game_Engine.Engine.Picks.PickCells.Parts(text)
            .SelectMany(part => int.TryParse(part, out var id) ? new List<int> { id } : RefLists.TeamsOf(part, formulas))
            .ToList();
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

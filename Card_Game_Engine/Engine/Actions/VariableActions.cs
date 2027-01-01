using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>Parameters and lookups shared by the variable actions.</summary>
internal static class VariableActionParams
{
    /// <summary>Rules change game, player and team variables; card variables only with Set and Add To (v0.51).</summary>
    public static readonly List<VariableScopeEnum> ChangeableScopes =
        new() { VariableScopeEnum.Game, VariableScopeEnum.Player, VariableScopeEnum.Team };

    /// <summary>The variable picker, listing only the variable types the action works on (null = any type).</summary>
    public static ParameterDefinition VariableOf(params VariableTypeEnum[] types) => new()
    {
        Id = (int)P.Variable, Key = "variable", Display = "Variable", Type = ParameterTypeEnum.Select,
        OptionSource = OptionSources.Variables,
        VariableTypes = types.Length == 0 ? null : types.ToList(),
        VariableScopes = ChangeableScopes,
    };

    /// <summary>
    /// The picker of Set Variable and Add To Variable: card variables too (v0.51), and a formula giving a variable
    /// (v0.53, <see cref="ParameterDefinition.TakesFormula"/>).
    /// </summary>
    public static ParameterDefinition VariableOrCardOf(params VariableTypeEnum[] types) => VariableOf(types) with
    {
        VariableScopes = ChangeableScopes.Append(VariableScopeEnum.Card).ToList(),
        TakesFormula = true,
        Description = FormulaNote,
    };

    /// <summary>v0.53: what the Variable box of Set / Add To / Advance Variable takes.</summary>
    public const string FormulaNote = "The variable to change: picked, or a formula that reads a Variable column of a table, " +
                                      "e.g. lane.Damage (in a block for each row of Lanes as lane) changes that row's variable.";

    /// <summary>
    /// v0.53: the variable a step changes: the one picked (its id), or the one a formula gives (lane.Damage), which must
    /// be of a type and scope the picker takes.
    /// </summary>
    public static VariableDefinition GetVariable(Action action, ActionContext context, string actionName, ParameterDefinition picker)
    {
        var text = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Variable);
        if (!Card_Game_Engine.Engine.Tables.VariableColumns.IsFormula(text)) return GetVariable(action, context.Room, actionName);
        var def = Card_Game_Engine.Engine.Tables.VariableColumns.Given(text!.Trim(), Formulas(context), actionName);
        if (picker.VariableTypes is { Count: > 0 } types && !types.Contains(def.Type))
            throw new ArgumentException($"{actionName}: \"{text.Trim()}\" gives {def.Name.Trim()}, a {def.Type} variable; it works on " +
                                        $"{string.Join(" or ", types)} variables.");
        if (picker.VariableScopes is { Count: > 0 } scopes && !scopes.Contains(def.Scope))
            throw new ArgumentException($"{actionName}: \"{text.Trim()}\" gives {def.Name.Trim()}, a {def.Scope.ToString().ToLowerInvariant()} variable, which it can't change.");
        return def;
    }

    public static ParameterDefinition Players => new()
    {
        Id = (int)P.Players, Key = "players", Display = "For players (default all)",
        Description = "Player variables: these players' values. Team variables: their teams' values. " +
                      "Ids, names, or me (the player who pressed / moved).",
        Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.PlayersOrMe,
        AppliesToScopes = new() { VariableScopeEnum.Player }, // v0.53: team variables take For teams
    };

    public static ParameterDefinition Teams => new()
    {
        Id = (int)P.Teams, Key = "teams", Display = "For teams (default all)",
        Description = "Team variables: these teams' values. Player variables: their members' values.",
        Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams, Module = Modules.Teams,
        AppliesToScopes = new() { VariableScopeEnum.Team }, // v0.53
    };

    /// <summary>
    /// The formula context of an action: the live state, "me" = the player who acted. A step's box may ask chance (v0.61), so a
    /// step works each box out once each time it runs: what it needs twice it keeps.
    /// </summary>
    public static ExpressionContext Formulas(ActionContext context) =>
        new ExpressionContext(context.Room, GameSnapshot.LiveOf(context.Room),
            context.UserId != null ? context.Room.GetPlayerIdForUser(context.UserId) : null).Drawing();

    /// <summary>The variable an action names, or throws with a readable message.</summary>
    public static VariableDefinition GetVariable(Action action, Room room, string actionName)
    {
        var id = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Variable);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNull($"{actionName}: no variable chosen.", id);
        return room.GetVariable(id!.Value)
               ?? throw new ArgumentException($"{actionName}: variable {id} does not exist in this game.");
    }

    /// <summary>
    /// Whose value the action changes: the game's, or the chosen players'/teams' (all of them when none
    /// are chosen). See <see cref="VariableOwners.Resolve"/>.
    /// </summary>
    public static List<int> Owners(VariableDefinition def, Action action, Room room, ActionContext context) =>
        VariableOwners.Resolve(def, room,
            PlayerIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Players), room, context),
            TeamIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Teams), context));

    /// <summary>Gives a variable its new values (each worked out before any is set) and plays the step's effect on them (v0.59).</summary>
    public static void Change(VariableDefinition def, List<(int owner, string value)> updates, Action action, ActionContext context, string label)
    {
        var values = context.Room.VariableValues;
        var changed = !Effects.EffectSettings.Plays(action, context.Room) ? new()
            : updates.Select(u => new Effects.Changed(null, -1, u.owner, values.Get(def.Id, u.owner) ?? "", u.value)).ToList();
        foreach (var (owner, value) in updates) values.Set(def.Id, owner, value);
        Effects.EffectSettings.Play(action, context, def, label, changed);
    }

    /// <summary>
    /// Player ids from a Players value: ids, player names, or "me" (the player who acted), comma-separated.
    /// Null when nothing is given (meaning everyone).
    /// </summary>
    /// <remarks>
    /// v0.45: a part may also be worked out: a Player or Player list variable ("game.Dealer"), a table's column
    /// ("me.Player", "tables.Seats.at(1).Player"), any formula that gives players.
    /// </remarks>
    /// <param name="teams">v0.63: where teams may stand among the players, they are added here.</param>
    public static List<int>? PlayerIds(string? text, Room room, ActionContext context, List<int>? teams = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        ExpressionContext? formulas = null;
        return Card_Game_Engine.Engine.Picks.PickCells.Parts(text)
            .SelectMany(part => int.TryParse(part, out var id)
                ? new List<int> { id }
                : Card_Game_Engine.Engine.Tables.RefLists.PlayersOf(part, formulas ??= Formulas(context), teams))
            .ToList();
    }

    /// <summary>
    /// Team ids from a Teams value: ids, team names, or worked out (v0.45: a table's team column), comma-separated.
    /// Null when nothing is given.
    /// </summary>
    public static List<int>? TeamIds(string? text, ActionContext context)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        ExpressionContext? formulas = null;
        try
        {
            return Card_Game_Engine.Engine.Picks.PickCells.Parts(text)
                .SelectMany(part => int.TryParse(part, out var id)
                    ? new List<int> { id }
                    : Card_Game_Engine.Engine.Tables.RefLists.TeamsOf(part, formulas ??= Formulas(context)))
                .ToList();
        }
        catch (ExpressionException e)
        {
            throw new ArgumentException($"Teams \"{text}\": {e.Message}");
        }
    }
}

public class SetVariableAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.SetVariable, Key = "setVariable", Display = "Set Variable", Sentence = "Set {variable} to {value}[ for {players}][ for {teams}][ on the cards at {atPositions}][ where {which}]",
        Required = new() { new[] { (int)P.Variable } },
        ComesWith = new() { new[] { (int)P.Value } },
        NeedsWith = new() { CardVariables.WhoseChanges },
        Description = "Sets a variable to a value (for player/team variables: of the chosen players/teams, or all).",
        Module = Modules.Variables,
        Parameters = new List<ParameterDefinition>
        {
            VariableActionParams.VariableOrCardOf(),
            VariableActionParams.Players,
            VariableActionParams.Teams,
            CardVariables.OnCards,
            CardVariables.Which,
            new()
            {
                Id = (int)P.Value, Key = "value", Display = "Value", Type = ParameterTypeEnum.VariableValue,
                DependsOn = (int)P.Variable,
                Description = "Number, yes/no, a choice name, a player or players - or a formula like game.Round + 1. " +
                              "A Cards variable takes cells (the cards lying there now) or other Cards variables; " +
                              "a Cell variable takes one cell. Empty clears them.",
            },
        }.Concat(Effects.EffectSettings.OnValue()).ToList(),
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, context, "Set Variable", Definition.Parameters[0]);
        if (def.Scope == VariableScopeEnum.Card)
        {
            CardVariables.Change(def, action, context, "Set Variable", add: false);
            return;
        }

        var raw = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value);
        var formulas = VariableActionParams.Formulas(context);

        if (def.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell)
        {
            // Their value is a cells setting, as Move Cards reads it. Cards: the cards lying in those cells now, or
            // the cards of other Cards variables (game.Played, game.Taken). Cell: one cell (7, game.Pile, from(game.Played)).
            // Empty clears it.
            var label = $"Set Variable: {def.Name}";
            string stored;
            if (def.Type == VariableTypeEnum.Cards)
            {
                stored = CardLists.Store(PickCells.Cards(raw, formulas, label));
            }
            else
            {
                var cells = PickCells.Cells(raw, formulas, label);
                if (cells.Count > 1) throw new ArgumentException($"{label} holds one cell, and \"{raw}\" gives {cells.Count}.");
                ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId($"{label}: \"{raw}\" is not a cell on the board.",
                    room.Grid, cells.ToArray());
                stored = cells.Count == 0 ? "" : cells[0].ToString();
            }

            room.VariableValues.Set(def.Id, VariableStore.GameOwner, stored);
            return;
        }

        // Work out every new value first, so a formula never sees half-updated values.
        var updates = VariableActionParams.Owners(def, action, room, context)
            .Select(owner => (owner, value: Expression.ValueFor(def, raw, formulas.ForOwner(def, owner))))
            .ToList();
        VariableActionParams.Change(def, updates, action, context, Definition.Display);
    }
}

public class ChangeVariableAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ChangeVariable, Key = "addToVariable", Display = "Add To Variable", Sentence = "Add {value} to {variable}[ for {players}][ for {teams}][ on the cards at {atPositions}][ where {which}]",
        Required = new() { new[] { (int)P.Variable } },
        NeedsWith = new() { CardVariables.WhoseChanges },
        Description = "Adds an amount (can be negative) to a number variable.",
        Module = Modules.Variables,
        Parameters = new List<ParameterDefinition>
        {
            VariableActionParams.VariableOrCardOf(VariableTypeEnum.Number),
            VariableActionParams.Players,
            VariableActionParams.Teams,
            CardVariables.OnCards,
            CardVariables.Which,
            new()
            {
                Id = (int)P.Value, Key = "value", Display = "Amount (default is 1)", Default = "1",
                Description = "A number (can be negative) or a formula like game.Bid * 2",
            },
        }.Concat(Effects.EffectSettings.OnValue()).ToList(),
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, context, "Add To Variable", Definition.Parameters[0]);
        if (def.Type != VariableTypeEnum.Number)
            throw new ArgumentException($"Add To Variable: {def.Name} is not a number variable.");
        if (def.Scope == VariableScopeEnum.Card)
        {
            CardVariables.Change(def, action, context, "Add To Variable", add: true);
            return;
        }

        var raw = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value) ?? "1";
        var formulas = VariableActionParams.Formulas(context);
        var updates = VariableActionParams.Owners(def, action, room, context).Select(owner =>
        {
            var amount = int.Parse(Expression.ValueFor(def, raw, formulas.ForOwner(def, owner)));
            var current = int.TryParse(room.VariableValues.Get(def.Id, owner), out var n) ? n : 0;
            return (owner, value: (current + amount).ToString());
        }).ToList();
        VariableActionParams.Change(def, updates, action, context, Definition.Display);
    }
}

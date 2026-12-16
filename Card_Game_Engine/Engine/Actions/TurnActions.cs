using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// Moves a variable forward (or back) along its order: the next choice of a Choice variable (phases),
/// the next player of a Player variable (turns, following a Player list or the seating order), or +n
/// for a Number. Wraps around at the end.
/// </summary>
public class AdvanceVariableAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.AdvanceVariable, Key = "advanceVariable", Display = "Advance Variable", Sentence = "Advance {variable}[ by {steps}][ for {players}][ for {teams}]",
        Required = new() { new[] { (int)P.Variable } },
        Description = "Next phase, next player's turn, or +1: moves a Choice, Player or Number variable along " +
                      "its order (wrapping around).",
        Module = Modules.Variables,
        Parameters = new()
        {
            VariableActionParams.VariableOf(VariableTypeEnum.Number, VariableTypeEnum.Enum, VariableTypeEnum.Player),
            VariableActionParams.Players,
            VariableActionParams.Teams,
            new()
            {
                Id = (int)P.Value, Key = "steps", Display = "Steps (default is 1)", Default = "1",
                Description = "How far to move: 2 skips one, -1 goes back. A formula works too.",
            },
            new()
            {
                Id = (int)P.Order, Key = "order", Display = "Order (Player variables)",
                Description = "A Player list variable to follow, e.g. Turn order. Default: the seating order.",
                Type = ParameterTypeEnum.Select, OptionSource = OptionSources.Variables,
                VariableTypes = new() { VariableTypeEnum.PlayerList }, VariableScopes = new() { VariableScopeEnum.Game },
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, room, "Advance Variable");
        var formulas = VariableActionParams.Formulas(context);
        var stepsText = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value) ?? "1";
        var steps = Expression.LooksLikeFormula(stepsText)
            ? (int)Expression.Evaluate(stepsText, formulas).AsNumber()
            : int.TryParse(stepsText, out var s) ? s : 1;

        var updates = VariableActionParams.Owners(def, action, room, context).Select(owner =>
        {
            var current = room.VariableValues.Get(def.Id, owner) ?? "";
            return (owner, value: Advance(def, current, steps, action, context));
        }).ToList();
        foreach (var (owner, value) in updates)
            room.VariableValues.Set(def.Id, owner, value);
    }

    private static string Advance(VariableDefinition def, string current, int steps, Action action,
        ActionContext context)
    {
        switch (def.Type)
        {
            case VariableTypeEnum.Number:
                return ((int.TryParse(current, out var n) ? n : 0) + steps).ToString();

            case VariableTypeEnum.Enum:
                var ids = def.Options.Select(o => o.Id.ToString()).ToList();
                return Step(ids, current, steps, $"{def.Name} has no choices.");

            case VariableTypeEnum.Player:
                var order = PlayerOrder(action, context);
                var seating = context.Room.Players.Select(p => p.Id.ToString()).ToList();
                return StepPlayer(order, seating, current, steps);

            default:
                throw new ArgumentException($"Advance Variable: {def.Name} is a {def.Type}; use Number, Choice or Player.");
        }
    }

    /// <summary>The players to cycle through: the chosen Player list variable, else the seating order.</summary>
    private static List<string> PlayerOrder(Action action, ActionContext context)
    {
        var room = context.Room;
        var orderId = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Order);
        if (orderId is not { } id) return room.Players.Select(p => p.Id.ToString()).ToList();

        var order = room.GetVariable(id);
        if (order is not { Type: VariableTypeEnum.PlayerList, Scope: VariableScopeEnum.Game })
            throw new ArgumentException("Advance Variable: the Order must be a game Player list variable.");
        return (room.VariableValues.Get(order.Id, VariableStore.GameOwner) ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    /// <summary>
    /// The player <paramref name="steps"/> after <paramref name="current"/> in the order. v0.46: a player who is no
    /// longer in it (just went out of the round, taken out of Turn order) hands on to the next player after their
    /// seat who still is, not to the first of the list.
    /// </summary>
    private static string StepPlayer(List<string> order, List<string> seating, string current, int steps)
    {
        var at = seating.IndexOf(current);
        if (order.Count == 0 || order.Contains(current) || at < 0 || steps == 0)
            return Step(order, current, steps, "There are no players to move to.");

        var direction = steps < 0 ? -1 : 1;
        for (var i = 1; i <= seating.Count; i++)
        {
            var next = seating[((at + direction * i) % seating.Count + seating.Count) % seating.Count];
            if (order.Contains(next)) return steps == direction ? next : Step(order, next, steps - direction, "");
        }

        return order[0];
    }

    /// <summary>The item <paramref name="steps"/> after <paramref name="current"/>, wrapping around.</summary>
    private static string Step(List<string> items, string current, int steps, string emptyMessage)
    {
        if (items.Count == 0) throw new ArgumentException($"Advance Variable: {emptyMessage}");
        var index = items.IndexOf(current);
        if (index < 0) return items[0]; // not in the order (e.g. removed): start from the first
        var next = ((index + steps) % items.Count + items.Count) % items.Count;
        return items[next];
    }
}

/// <summary>Reorders or edits a Player list variable: reverse (Uno), remove/add a player, rotate, shuffle.</summary>
public class ChangePlayerListAction : IActionHandler
{
    private enum Operation
    {
        Reverse = 0,
        Remove = 1,
        Add = 2,
        Rotate = 3,
        Shuffle = 4,
    }

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ChangePlayerList, Key = "changePlayerList", Display = "Change Player List",
        Required = new() { new[] { (int)P.Variable } },
        Description = "Reverses, rotates or shuffles a Player list variable (e.g. turn order), or removes/adds a player.",
        Module = Modules.Variables,
        Parameters = new()
        {
            VariableActionParams.VariableOf(VariableTypeEnum.PlayerList),
            new()
            {
                Id = (int)P.Operation, Key = "operation", Display = "Change", Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new("0", "Reverse", "Reverse the order (e.g. a reverse card)"),
                    new("1", "Remove player", "Take a player out (e.g. eliminated)"),
                    new("2", "Add player", "Add a player at the end"),
                    new("3", "Rotate", "The first player moves to the end"),
                    new("4", "Shuffle", "Random order"),
                },
            },
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "Player (remove/add)",
                Description = "A player's name, me, or a Player variable like [Current player]",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, room, "Change Player List");
        if (def.Type != VariableTypeEnum.PlayerList)
            throw new ArgumentException($"Change Player List: {def.Name} is not a Player list variable.");

        var operation = (Operation)(RetrievalUtils.GetIntParameterValue(action.Parameters, P.Operation) ?? 0);
        var formulas = VariableActionParams.Formulas(context);
        var playerText = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Player);
        var playerDef = new VariableDefinition { Name = "Player", Type = VariableTypeEnum.Player };

        foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
        {
            var list = (room.VariableValues.Get(def.Id, owner) ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            string Player() => Expression.ValueFor(playerDef, playerText, formulas.ForOwner(def, owner))
                is { Length: > 0 } p
                ? p
                : throw new ArgumentException("Change Player List: choose a player.");

            switch (operation)
            {
                case Operation.Reverse:
                    list.Reverse();
                    break;
                case Operation.Remove:
                    list.Remove(Player());
                    break;
                case Operation.Add:
                    var added = Player();
                    if (!list.Contains(added)) list.Add(added);
                    break;
                case Operation.Rotate:
                    if (list.Count > 1)
                    {
                        list.Add(list[0]);
                        list.RemoveAt(0);
                    }

                    break;
                case Operation.Shuffle:
                    list = list.OrderBy(_ => Random.Shared.Next()).ToList();
                    break;
            }

            room.VariableValues.Set(def.Id, owner, string.Join(",", list));
        }
    }
}

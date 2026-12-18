using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// Asks players to choose a variable's value during play (v0.41): a colour after a wild card, a trump, a bid.
/// The rules stop here until the asked players answered (nobody plays meanwhile), then carry on with the next
/// action, so a rule reads in order: Ask, then use the answer. The question shows the same widget as the
/// lobby's options (<see cref="Asking"/>); bots answer at once with the default.
/// </summary>
public class AskAction : IActionHandler
{
    public const string EveryPlayer = "every";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.Ask, Key = "ask", Display = "Ask",
        Sentence = "Ask[ {player}][ {answeredBy}] to choose {variable}[: \"{question}\"][, default {default}]",
        Required = new() { new[] { (int)P.Variable } },
        Description = "Asks a player (or every player) to choose a value: a colour, a trump, a bid. The rules " +
                      "wait for the answer, then carry on with the next action. Number, Yes/No, Choice or Player " +
                      "variables; a number's Choices or Min and Max limit what can be chosen. Bots take the default.",
        Module = Modules.Variables,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Variable, Key = "variable", Display = "Variable", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                VariableTypes = new()
                {
                    VariableTypeEnum.Number, VariableTypeEnum.Boolean, VariableTypeEnum.Enum, VariableTypeEnum.Player,
                },
                VariableScopes = new() { VariableScopeEnum.Game, VariableScopeEnum.Player },
                Description = "What the answer is stored in. A per-player variable: each asked player answers their own.",
            },
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "Who answers (formula)",
                Description = "One player, e.g. game.Turn or game.Dealer. Empty: the player who pressed or moved (me).",
                CannotBeUsedWith = new() { (int)P.AnsweredBy },
            },
            new()
            {
                Id = (int)P.AnsweredBy, Key = "answeredBy", Display = "Every player answers",
                Type = ParameterTypeEnum.Select,
                Options = new() { new(EveryPlayer, "every player", "Each player answers their own value (a per-player variable): a secret bid, a vote.") },
                CannotBeUsedWith = new() { (int)P.Player },
            },
            new()
            {
                Id = (int)P.Question, Key = "question", Holds = ParameterHoldsEnum.Message, Display = "Question",
                Description = "What players read, e.g. \"Choose the new colour\". {formulas} in braces are filled in. " +
                              "Empty: the variable's name.",
            },
            new()
            {
                Id = (int)P.Default, Key = "default", Display = "Default", Type = ParameterTypeEnum.VariableValue,
                DependsOn = (int)P.Variable,
                Description = "The value shown picked, and what bots answer: a value or a formula (this.Colour or " +
                              "game.Pile.first.Rank). Empty: the variable's value now.",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, room, "Ask");
        if (!Asking.CanAsk(def))
            throw new ArgumentException($"Ask: players can't choose {def.Name} (only Number, Yes/No, Choice or " +
                                        "Player variables).");
        if (def.Scope is not (VariableScopeEnum.Game or VariableScopeEnum.Player))
            throw new ArgumentException($"Ask: {def.Name} is a team or card variable; ask a game or player one.");

        var formulas = VariableActionParams.Formulas(context);
        var asked = Asked(action, def, room, formulas);
        var rawDefault = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Default);
        var defaults = new Dictionary<int, string>();
        foreach (var player in asked)
        {
            var owner = def.Scope == VariableScopeEnum.Player ? player : VariableStore.GameOwner;
            var wanted = string.IsNullOrWhiteSpace(rawDefault)
                ? room.VariableValues.Get(def.Id, owner)
                : Expression.ValueFor(def, rawDefault, new ExpressionContext(room, GameSnapshot.LiveOf(room), player));
            defaults[player] = Asking.Nearest(def, wanted, room.Players);
        }

        var question = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Question);
        room.RuleService.Ask(new Question
        {
            VariableId = def.Id,
            Text = string.IsNullOrWhiteSpace(question) ? def.Name : ShowMessageAction.Fill(question, formulas),
            EachOwn = def.Scope == VariableScopeEnum.Player,
            Waiting = asked,
            Defaults = defaults,
        });
    }

    /// <summary>The players asked: every player, the Who formula's player, or the player who acted.</summary>
    private static List<int> Asked(Action action, VariableDefinition def, Room room, ExpressionContext formulas)
    {
        if (RetrievalUtils.GetStringParameterValue(action.Parameters, P.AnsweredBy) == EveryPlayer)
        {
            if (def.Scope != VariableScopeEnum.Player)
                throw new ArgumentException($"Ask: every player can answer only a per-player variable " +
                                            $"({def.Name} has one value for the game).");
            return room.Players.Select(p => p.Id).ToList();
        }

        var who = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Player);
        if (string.IsNullOrWhiteSpace(who))
            return formulas.Me is { } me
                ? new List<int> { me }
                : throw new ArgumentException("Ask: nobody to ask (Who answers is empty and no player acted).");

        var playerDef = new VariableDefinition { Name = "Who answers", Type = VariableTypeEnum.Player };
        var id = Expression.ValueFor(playerDef, who, formulas);
        return id.Length > 0
            ? new List<int> { int.Parse(id) }
            : throw new ArgumentException($"Ask: \"{who}\" names no player right now.");
    }
}

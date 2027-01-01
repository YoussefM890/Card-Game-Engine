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
    public const string EveryPlayer = "every", WithBack = "yes", WithoutBack = "no";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.Ask, Key = "ask", Display = "Ask",
        Feature = BuilderFeatures.Questions,
        Sentence = "Ask[ {player}][ {answeredBy}] to choose {variable}[ from {cards}][, faces shown to {visibleTo}][: \"{question}\"][, default {default}][, {back}]",
        Required = new() { new[] { (int)P.Variable } },
        NeedsWith = new() { new((int)P.Variable, (int)P.Cards) }, // (a Cards variable)
        Description = "Asks a player (or every player) to choose a value: a colour, a trump, a bid. The rules " +
                      "wait for the answer, then carry on with the next action. Number, Yes/No, Choice or Player " +
                      "variables; a number's Choices or Min and Max limit what can be chosen. With a Cards variable and Cards to " +
                      "choose from, the player picks one of those cards, shown big. Bots take the default.",
        Module = Modules.Variables,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Variable, Key = "variable", Display = "Variable", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                VariableTypes = new()
                {
                    VariableTypeEnum.Number, VariableTypeEnum.Boolean, VariableTypeEnum.Enum, VariableTypeEnum.Player, VariableTypeEnum.Cards,
                },
                VariableScopes = new() { VariableScopeEnum.Game, VariableScopeEnum.Player },
                Description = "What the answer is stored in. A per-player variable: each asked player answers their own. A Cards variable: the card they choose.",
            },
            new()
            {
                Id = (int)P.Cards, Key = "cards", NamedOnly = true, Display = "Cards to choose from", Type = ParameterTypeEnum.Positions,
                AppliesToTypes = new() { VariableTypeEnum.Cards },
                Description = "Only with a Cards variable: cells (every card there), Cards variables or a formula giving cards. " +
                              "They come up big and one is picked. Who chooses from a pile that lies face up sees all its cards, the others only its top card. " +
                              "None there when the step runs: nobody is asked and the variable is empty.",
                CannotBeUsedWith = new() { (int)P.AnsweredBy },
            },
            new()
            {
                Id = (int)P.VisibleTo, Key = "visibleTo", NamedOnly = true, Display = "Who sees their faces (default: who sees them now)",
                Description = "Only with cards to choose from: players who see the cards' faces while the question is open, though they lie face down to them " +
                              "(the top cards of the deck): ids, names, me, or a Player variable.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players, AppliesToTypes = new() { VariableTypeEnum.Cards },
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
                AppliesToTypes = new() { VariableTypeEnum.Number, VariableTypeEnum.Boolean, VariableTypeEnum.Enum, VariableTypeEnum.Player },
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
                              "game.Pile.first.Rank). Empty: the variable's value now (with cards to choose from: the first of them; " +
                              "with a Back button and a value the player can't read: the variable's starting value).",
            },
            TimerActionParams.Limit, // v0.60
            new()
            {
                Id = (int)P.Back, Key = "back", Display = "Back button", Type = ParameterTypeEnum.Select, Default = WithoutBack,
                Description = "The player can change their mind: Back takes back their last answer, or the button or move that led to the question, and it is their move again. " +
                              "It shows as long as nothing else has happened since then: no card moved or turned up, no message, nothing the others saw.",
                Options = new() { new(WithoutBack, "without a Back button") { Key = WithoutBack }, new(WithBack, "with a Back button") { Key = WithBack } },
                CannotBeUsedWith = new() { (int)P.AnsweredBy },
            },
        },
    };

    /// <summary>v0.59: a question with a Back button.</summary>
    public static bool HasBack(Action step) => step.Id == (int)ActionEnum.Ask &&
        RetrievalUtils.GetStringParameterValue(step.Parameters, P.Back)?.Trim().ToLowerInvariant() == WithBack;

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var def = VariableActionParams.GetVariable(action, room, "Ask");
        if (def.Type == VariableTypeEnum.Cards)
        {
            AskForACard(action, def, context);
            return;
        }

        if (!Asking.CanAsk(def))
            throw new ArgumentException($"Ask: players can't choose {def.Name} (only Number, Yes/No, Choice or " +
                                        "Player variables, or Cards with cards to choose from).");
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
                // (a value the player can't read would be told by a question they may leave again)
                ? HasBack(action) && !room.SeesVariable(def, owner, player) ? VariableValues.Initial(def, room.Players) : room.VariableValues.Get(def.Id, owner)
                : Expression.ValueFor(def, rawDefault, new ExpressionContext(room, GameSnapshot.LiveOf(room), player).Drawing());
            defaults[player] = Asking.Nearest(def, wanted, room.Players);
        }

        var question = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Question);
        room.RuleService.Ask(new Question
        {
            VariableId = def.Id,
            Text = string.IsNullOrWhiteSpace(question) ? def.Name : ShowMessageAction.Fill(question, formulas),
            EachOwn = def.Scope == VariableScopeEnum.Player,
            Back = HasBack(action), Step = action,
            Waiting = asked,
            Defaults = defaults,
            TimerId = TimerActionParams.LimitOf(action, room, "Ask"),
        });
    }

    /// <summary>v0.59: "choose one": the answer is one of these cards. With none of them there, nobody is asked and the variable is empty.</summary>
    private static void AskForACard(Action action, VariableDefinition def, ActionContext context)
    {
        var room = context.Room;
        var formulas = VariableActionParams.Formulas(context);
        var from = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Cards);
        if (string.IsNullOrWhiteSpace(from))
            throw new ArgumentException($"Ask: {def.Name} is a Cards variable, so say which cards to choose from.");
        var asked = Asked(action, def, room, formulas);
        var cards = ChosenCards.Of(from, null, formulas, formulas.Me, "Ask: Cards to choose from").Select(x => new OfferedCard(x.Card.Id, x.Cell)).ToList();
        if (cards.Count == 0)
        {
            room.VariableValues.Set(def.Id, VariableStore.GameOwner, "");
            return;
        }

        var wanted = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Default);
        string First(int player)
        {
            if (string.IsNullOrWhiteSpace(wanted)) return "1";
            var theirs = new ExpressionContext(room, formulas.State, player, picks: formulas.Picks).Drawing();
            var first = ChosenCards.Of(wanted, null, theirs, player, "Ask: Default").Select(x => x.Card.Id).ToHashSet();
            return (Math.Max(0, cards.FindIndex(c => first.Contains(c.CardId))) + 1).ToString();
        }

        var text = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Question);
        var question = new Question
        {
            VariableId = def.Id, Text = string.IsNullOrWhiteSpace(text) ? "Choose a card" : ShowMessageAction.Fill(text, formulas), Waiting = asked,
            Cards = cards, CardsTold = Card_Game_Engine.Engine.Effects.EffectSpots.IsTold(from, null),
            FacesFor = VariableActionParams.PlayerIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.VisibleTo), room, context)?.ToHashSet() ?? new(),
            Back = HasBack(action), Step = action,
            Defaults = asked.ToDictionary(p => p, First),
            TimerId = TimerActionParams.LimitOf(action, room, "Ask"),
        };
        CardChoice.Learn(room, question);
        room.RuleService.Ask(question);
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

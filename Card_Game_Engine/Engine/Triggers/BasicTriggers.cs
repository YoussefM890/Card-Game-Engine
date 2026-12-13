using Card_Game_Engine.Functions;
using Card_Game_Engine.Models.Filter.Enums;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Classes.Triggers;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

public class GameStartTrigger : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.GameStart, Key = "gameStart", Display = "Game Start", Sentence = "The game starts",
        Description = "Fires once when the game is started.",
        Kind = TriggerKindEnum.Event,
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context) => false;
}

public class CardMovedTrigger : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.CardMoved, Key = "cardMoved", Display = "Card Moved", Sentence = "A card is moved[ from {fromPosition}][ to {toPosition}]",
        Description = "Fires when cards move from a position and/or to a position.",
        Parameters = new()
        {
            new() { Id = (int)P.FromPosition, Key = "fromPosition", Holds = ParameterHoldsEnum.Cells, Display = "From Position" },
            new() { Id = (int)P.ToPosition, Key = "toPosition", Holds = ParameterHoldsEnum.Cells, Display = "To Position" },
            new()
            {
                Id = (int)P.CardCount, Key = "cardCount", Display = "Card Count", Default = "1",
                Description = "How many cards must move at once (0: any number, e.g. a whole set or a hand-over)",
            },
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context)
    {
        var fromPosition = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.FromPosition);
        var toPosition = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.ToPosition);
        var cardCount = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.CardCount) ?? "1";

        if ((fromPosition == null && toPosition == null) || !int.TryParse(cardCount, out var count))
            return false;

        return TriggerFunctions.IsCardMoved(context.Before.Grid, context.After.Grid,
            ParsingUtils.ParseNullableInt(fromPosition), ParsingUtils.ParseNullableInt(toPosition), count);
    }
}

public class DeckCardCountTriggerHandler : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.DeckCardCount, Key = "deckCardCount", Display = "Deck Card Count", Sentence = "The number of cards at {positions}[ matching {filter}] is[ = {equalTo}][ ≠ {notEqualTo}][ < {lessThan}][ > {greaterThan}]",
        Required = new() { new[] { (int)P.Positions } },
        Description = "Matches when the number of cards (optionally filtered) at positions meets a comparison.",
        Parameters = new List<ParameterDefinition>
            {
                new() { Id = (int)P.Positions, Key = "positions", Display = "Positions", Type = ParameterTypeEnum.Positions },
                new()
                {
                    Id = (int)P.Filter, Key = "filter", Display = "Card Filter", Type = ParameterTypeEnum.Filter,
                    FilterType = (int)FilterEnum.Card,
                },
            }
            .Concat(TriggerParams.Comparators())
            .Append(new()
            {
                Id = (int)P.PositionsRelation, Key = "positionsRelation",
                Display = "Positions Relation (default is Sum)", Type = ParameterTypeEnum.Select, Default = "0",
                Options = new()
                {
                    new("0", "Sum", "Sum of the cards counts at the selected positions"),
                    new("2", "Any", "Any of the cards counts at the selected positions"),
                    new("1", "All", "All of the cards counts at the selected positions"),
                },
            })
            // Continuous by default: games made before this option relied on it.
            .Append(TriggerParams.Behavior(
                "Triggers when the count changes and then meets the comparison",
                "Triggers after every action while the count meets the comparison",
                TriggerBehaviourOptionEnum.Continuous))
            .ToList(),
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context)
    {
        var parameters = trigger.Parameters;
        var positionsString = RetrievalUtils.GetStringParameterValue(parameters, P.Positions);
        var filterString = RetrievalUtils.GetStringParameterValue(parameters, P.Filter);
        var equals = RetrievalUtils.GetIntParameterValue(parameters, P.EqualTo);
        var lessThan = RetrievalUtils.GetIntParameterValue(parameters, P.LessThan);
        var greaterThan = RetrievalUtils.GetIntParameterValue(parameters, P.GreaterThan);
        var notEquals = RetrievalUtils.GetIntParameterValue(parameters, P.NotEqualTo);
        var positionsRelation = RetrievalUtils.GetIntParameterValue(parameters, P.PositionsRelation,
            (int)PositionsRelationOptionEnum.Sum);

        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Invalid DeckCardCount trigger parameters.",
            positionsString);

        if (equals == null && lessThan == null && greaterThan == null && notEquals == null)
        {
            Console.WriteLine("Invalid DeckCardCount trigger parameters.");
            return false;
        }

        var positions = ParsingUtils.CsvToIntList(positionsString);
        var triggerParams = new DeckCardCountTrigger(positions!, (PositionsRelationOptionEnum)positionsRelation!.Value,
            filterString, equals, lessThan, greaterThan, notEquals);
        if (!TriggerFunctions.IsDeckCardCountMatching(triggerParams, context.After.Grid, context.Room.CardValues))
            return false;

        var onChange = RetrievalUtils.GetIntParameterValue(parameters, P.TriggerBehavior,
            (int)TriggerBehaviourOptionEnum.Continuous) == (int)TriggerBehaviourOptionEnum.OnChange;
        return !onChange || context.IsEventCheck ||
               !TriggerFunctions.IsDeckCardCountMatching(triggerParams, context.Before.Grid, context.Room.CardValues);
    }
}

public class FormulaTrigger : ITriggerHandler
{
    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.Formula, Key = "formula", Display = "Formula", Sentence = "{condition}",
        Required = new() { new[] { (int)P.Condition } },
        Description = "Matches when a formula condition over the game state is true.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Condition, Key = "condition", Display = "Condition",
                Description = "The formula to be evaluated", Type = ParameterTypeEnum.Formula,
            },
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context)
    {
        var condition = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.Condition);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Invalid Formula trigger parameters.", condition);
        // Old games write {...} chains; anything else is a formula like the Condition trigger's ([Phase] = Play and
        // cards(4) = 0), worked out the same way (true after every action while it holds).
        return TriggerFunctions.IsLegacyChain(condition!)
            ? TriggerFunctions.IsFormulaMatching(condition!, context.After.Grid, context.After.Players)
            : ConditionTrigger.Holds(condition!, context.Room, context.After);
    }
}

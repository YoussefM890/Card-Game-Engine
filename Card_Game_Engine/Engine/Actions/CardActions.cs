using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Classes.Actions;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

public class ShuffleDeckAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ShuffleDeck, Key = "shuffleDeck", Code = "shuffle", Display = "Shuffle Deck", Sentence = "Shuffle the cards at {atPositions}",
        Required = new() { new[] { (int)P.AtPositions } },
        Description = "Shuffles the cards at the given positions.",
        Parameters = new()
        {
            new() { Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions", Type = ParameterTypeEnum.Positions },
            Looks.MoveLooks.AnimationParameter(), Looks.MoveLooks.SoundParameter("Heard while the cards are shuffled"),
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var grid = context.Room.Grid;
        var positionsString = RetrievalUtils.GetStringParameterValue(action.Parameters, P.AtPositions);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Invalid ShuffleDeck action parameters.",
            positionsString);
        var positions = PickCells.NeedsWorkingOut(positionsString)
            ? PickCells.Cells(positionsString, VariableActionParams.Formulas(context), "Shuffle Deck: At Positions")
            : ParsingUtils.CsvToIntList(positionsString, "Shuffle Deck At Positions");
        ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId("Invalid ShuffleDeck action parameters.", grid,
            positions!.ToArray());
        context.Functions.ShuffleDeck(positions!, Looks.MoveLooks.Of(action, context, "Shuffle Deck"));
    }
}

public class MoveCardActionHandler : IActionHandler
{
    /// <summary>Why "From"/"To" has no cell: none given, or several in the one-cell setting.</summary>
    private static string OneCellProblem(List<Card_Game_Engine.Models.Global.Classes.Parameter> parameters, P single,
        string side)
    {
        var given = parameters.FirstOrDefault(p => p.Id == (int)single)?.Value?.Trim();
        return string.IsNullOrEmpty(given)
            ? $"no {side.ToLowerInvariant()} cell is set ({side} Position or {side} Positions)."
            : $"{side} Position takes one cell, not \"{given}\"; several cells go in {side} Positions.";
    }

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.MoveCard, Key = "moveCard", Code = "move_cards", Display = "Move Cards", Sentence = "Move {cardCount}[ where {which}][ (leaving {leave} on top)] from {fromPosition}{fromPositions} to {toPosition}{toPositions}[, {visibility}][, visible to {visibleTo}][, visible to team {visibleToTeams}]",
        Required = new() { new[] { (int)P.FromPosition, (int)P.FromPositions }, new[] { (int)P.ToPosition, (int)P.ToPositions } },
        Description = "Moves cards from one or more positions to one or more positions.",
        Parameters = new List<ParameterDefinition>
        {
            new()
            {
                Id = (int)P.FromPosition, Key = "fromPosition", Holds = ParameterHoldsEnum.Cells, Display = "From Position",
                CannotBeUsedWith = new() { (int)P.FromPositions },
            },
            new()
            {
                Id = (int)P.FromPositions, Key = "fromPositions", Display = "From Positions",
                Type = ParameterTypeEnum.Positions,
                CannotBeUsedWith = new() { (int)P.FromPosition, (int)P.ToPositions },
            },
            new()
            {
                Id = (int)P.ToPosition, Key = "toPosition", Holds = ParameterHoldsEnum.Cells, Display = "To Position",
                CannotBeUsedWith = new() { (int)P.ToPositions },
            },
            new()
            {
                Id = (int)P.ToPositions, Key = "toPositions", Display = "To Positions",
                Type = ParameterTypeEnum.Positions,
                CannotBeUsedWith = new() { (int)P.ToPosition, (int)P.FromPositions },
            },
            new()
            {
                Id = (int)P.CardCount, Key = "cardCount", Code = "count", Display = "Card Count (default is 1)",
                CodeWords = new() { ["0"] = "all" },
                Description = "Number of cards to move to each cell (0 to move all; to several cells they are dealt out evenly), " +
                              "or a formula like game.To_Draw " +
                              "(a formula that gives 0 moves nothing)",
                Default = "1",
            },
            new()
            {
                Id = (int)P.Leave, Key = "leave", Display = "Leave On Top",
                Description = "How many top cards stay where they are; the cards moved come from under them " +
                              "(e.g. 1 with Card Count 0 turns a discard pile back into the draw pile but its top card).",
                Default = "0",
            },
            new()
            {
                Id = (int)P.Which, Key = "which", Display = "Which Cards",
                Description = "Only cards this condition holds for are moved, from the top down; the others stay. " +
                              "this is each card: this.rank, this.suit, this.Strength (a card variable), e.g. " +
                              "this.rank = game.Asked_Rank (with Card Count 0: every card of that rank). " +
                              "Empty: cards from the top.",
                Type = ParameterTypeEnum.Formula,
            },
            new()
            {
                Id = (int)P.Visibility, Key = "visibility", Display = "Visibility (default is Cell)",
                Type = ParameterTypeEnum.Select, Default = "1",
                CannotBeUsedWith = new() { (int)P.VisibleTo, (int)P.VisibleToTeams },
                Options = new()
                {
                    new("0", "Keep", "Keep the same visibility as the card had before the action"),
                    new("1", "Cell", "Set the visibility of the card to the visibility of the cell"),
                    new("2", "Visible", "Visible to all players"),
                    new("3", "Hidden", "Hidden from all players"),
                    new("4", "Only the mover", "Visible only to the player who moved it"),
                    new("5", "Mover's team", "Visible to everyone on the mover's team"),
                },
            },
            new()
            {
                Id = (int)P.VisibleTo, Key = "visibleTo", Display = "Visible To Players",
                Description = "Players who can see the card after the action (hidden to others): ids, names, me, or a " +
                              "Player variable such as game.Player. Adds up with " +
                              "Visible To Teams; both replace Visibility.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
                CannotBeUsedWith = new() { (int)P.Visibility },
            },
            new()
            {
                Id = (int)P.VisibleToTeams, Key = "visibleToTeams", Display = "Visible To Teams",
                Description = "Teams whose members can see the card after the action (hidden to others). Adds up " +
                              "with Visible To Players; both replace Visibility.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams,
                CannotBeUsedWith = new() { (int)P.Visibility }, Module = Modules.Teams,
            },
        }.Concat(Looks.MoveLooks.Parameters()).ToList(),
    };

    public void Execute(Action action, ActionContext context)
    {
        var grid = context.Room.Grid;
        var parameters = action.Parameters;
        var look = Looks.MoveLooks.Of(action, context, "Move Cards");

        // From may name the cards of Cards variables (game.Taken: a player action's pick, or cards a rule noted); From
        // and To a Cell variable, the cell a card was picked from (from(game.Played)) or any formula that gives a
        // cell: worked out now, then moved as usual.
        List<Card>? picked = null;
        var cellSettings = new[] { P.FromPosition, P.FromPositions, P.ToPosition, P.ToPositions };
        if (cellSettings.Any(id => PickCells.NeedsWorkingOut(RetrievalUtils.GetStringParameterValue(parameters, id))))
        {
            var formulas = VariableActionParams.Formulas(context);
            parameters = parameters.Select(p => new Card_Game_Engine.Models.Global.Classes.Parameter { Id = p.Id, Value = p.Value }).ToList();
            foreach (var id in cellSettings)
            {
                var setting = parameters.FirstOrDefault(p => p.Id == (int)id);
                if (setting == null || !PickCells.NeedsWorkingOut(setting.Value)) continue;
                var from = id is P.FromPosition or P.FromPositions;
                var label = from ? "From" : "To";
                var (cells, given) = from
                    ? PickCells.Mixed(setting.Value, formulas, $"Move Cards: {label}")
                    : (PickCells.Resolve(setting.Value, formulas, $"Move Cards: {label}"), new List<Card>());
                if (given.Count > 0)
                {
                    // v0.47: From answered with cards themselves (me.Hand.cards.where(...)): they move as a Cards
                    // variable's cards do, wherever they lie now
                    if (!cells.All(CardLists.IsNumber))
                        throw new ArgumentException($"Move Cards: From \"{setting.Value}\" mixes cards and cells: use one Move Cards for each.");
                    picked = given.Concat(cells.SelectMany(n => formulas.CardsAt(n, "Move Cards"))).Distinct().ToList();
                    parameters.Remove(setting);
                }
                else if (!cells.Any(CardLists.IsNumber))
                {
                    setting.Value = string.Join(",", cells);
                }
                else if (!from)
                {
                    throw new ArgumentException($"Move Cards: To \"{setting.Value}\" names cards, not a cell. " +
                                                PickCells.CellHint(formulas, cells.First(CardLists.IsNumber)));
                }
                else if (!cells.All(CardLists.IsNumber))
                {
                    throw new ArgumentException($"Move Cards: From \"{setting.Value}\" mixes Cards variables and cells: use one Move Cards for each.");
                }
                else
                {
                    picked = cells.SelectMany(n => formulas.CardsAt(n, "Move Cards")).Distinct().ToList();
                    parameters.Remove(setting);
                }
            }
        }

        var fromPosition = RetrievalUtils.GetIntParameterValue(parameters, P.FromPosition);
        var fromPositionsString = RetrievalUtils.GetStringParameterValue(parameters, P.FromPositions);
        var toPosition = RetrievalUtils.GetIntParameterValue(parameters, P.ToPosition);
        var toPositionsString = RetrievalUtils.GetStringParameterValue(parameters, P.ToPositions);
        var cardCount = CardCount(RetrievalUtils.GetStringParameterValue(parameters, P.CardCount), context);
        if (cardCount == null) return; // a formula that gives 0 or less: nothing to move
        var visibility = RetrievalUtils.GetIntParameterValue(parameters, P.Visibility,
            (int)VisibilityOptionEnum.Cell);

        ExceptionHandlingUtils.ThrowExceptionIfAllFalse(OneCellProblem(parameters, P.FromPosition, "From"),
            fromPosition.HasValue, !string.IsNullOrEmpty(fromPositionsString), picked != null);
        ExceptionHandlingUtils.ThrowExceptionIfAllFalse(OneCellProblem(parameters, P.ToPosition, "To"),
            toPosition.HasValue, !string.IsNullOrEmpty(toPositionsString));

        var fromPositions = ParsingUtils.CsvToIntList(fromPositionsString, "FromPositions");
        var toPositions = ParsingUtils.CsvToIntList(toPositionsString, "ToPositions");

        if (picked != null)
        {
            // checked below, card by card
        }
        else if (fromPosition.HasValue)
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId($"From Position {fromPosition} is not a cell on the board.",
                grid, fromPosition.Value);
        else
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId($"From Positions \"{fromPositionsString}\" has a cell that is not on the board.",
                grid, fromPositions!.ToArray());

        if (toPosition.HasValue)
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId($"To Position {toPosition} is not a cell on the board.",
                grid, toPosition.Value);
        else
            ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId($"To Positions \"{toPositionsString}\" has a cell that is not on the board.",
                grid, toPositions!.ToArray());

        if (picked != null)
        {
            // The cards of a Cards variable move wherever they lie now, in the variable's order: all of them unless Card
            // Count names a number, and only those Which Cards holds for.
            var which = WhichCards(RetrievalUtils.GetStringParameterValue(parameters, P.Which), context);
            var cards = picked.Select(c => (Card: c, Cell: CardLists.CellOf(c.Id, grid)))
                .Where(x => x.Cell >= 0 && (which == null || which(x.Card, x.Cell))).ToList();
            var countGiven = !string.IsNullOrWhiteSpace(RetrievalUtils.GetStringParameterValue(parameters, P.CardCount));
            if (countGiven && cardCount > 0) cards = cards.Take(cardCount.Value).ToList();
            if (cards.Count == 0) return;
            var visibleTo = VariableActionParams.PlayerIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleTo), context.Room, context);
            var visibleToTeams = VariableActionParams.TeamIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleToTeams), context);
            for (var i = 0; i < cards.Count;)
            {
                var j = i;
                while (j < cards.Count && cards[j].Cell == cards[i].Cell) j++;
                context.Functions.MoveCards(new MoveCardAction(cards[i].Cell, null, toPosition, toPositions, 0,
                    (VisibilityOptionEnum)visibility!)
                {
                    VisibleTo = visibleTo, VisibleToTeams = visibleToTeams,
                    CardIds = cards.Skip(i).Take(j - i).Select(x => x.Card.Id).ToList(),
                    Look = look, First = i == 0, AllFrom = cards.Select(x => x.Cell).Distinct().ToList(),
                }, context.UserId);
                i = j;
            }

            return;
        }

        var actionParams = new MoveCardAction(fromPosition, fromPositions, toPosition, toPositions,
            cardCount!.Value, (VisibilityOptionEnum)visibility!)
        {
            VisibleTo = VariableActionParams.PlayerIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleTo), context.Room, context),
            VisibleToTeams =
                VariableActionParams.TeamIds(RetrievalUtils.GetStringParameterValue(parameters, P.VisibleToTeams), context),
            Leave = RetrievalUtils.GetIntParameterValue(parameters, P.Leave, 0) ?? 0,
            // Only hand moves set the card (by id), so it isn't listed in the builder's parameters.
            CardId = RetrievalUtils.GetIntParameterValue(parameters, P.Card),
            Place = RetrievalUtils.GetIntParameterValue(parameters, P.Place),
            Look = look,
            Which = WhichCards(RetrievalUtils.GetStringParameterValue(parameters, P.Which), context),
        };
        context.Functions.MoveCards(actionParams, context.UserId);
    }

    /// <summary>
    /// Card Count: a number (0 = every card, nothing = 1) or a formula worked out now ("me" = the player who
    /// acted). A formula that gives 0 or less moves nothing (null): only a written 0 means every card.
    /// </summary>
    internal static int? CardCount(string? text, ActionContext context)
    {
        if (string.IsNullOrWhiteSpace(text)) return 1;
        if (int.TryParse(text.Trim(), out var written)) return written;
        if (!Expression.LooksLikeFormula(text)) return 1;
        try
        {
            var count = (int)Math.Floor(Expression.Evaluate(text, VariableActionParams.Formulas(context)).AsNumber());
            return count > 0 ? count : null;
        }
        catch (ExpressionException e)
        {
            throw new ArgumentException($"Card Count \"{text}\": {e.Message}");
        }
    }

    /// <summary>
    /// Which Cards: the condition worked out for each card, as if a player were taking it (card references to
    /// "here" read that card, "here" alone is its cell). A broken condition stops the action with its message.
    /// </summary>
    private static Func<Card, int, bool>? WhichCards(string? condition, ActionContext context)
    {
        if (string.IsNullOrWhiteSpace(condition)) return null;
        var room = context.Room;
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;
        var state = GameSnapshot.LiveOf(room);
        return (card, cell) =>
        {
            try
            {
                return Expression.Evaluate(condition, new ExpressionContext(room, state, me, cell: cell, taking: card))
                    .AsBool();
            }
            catch (ExpressionException e)
            {
                throw new ArgumentException($"Which Cards \"{condition}\": {e.Message}");
            }
        };
    }
}

/// <summary>
/// Puts the cards of each cell in order (v0.35). The order is the cell's real card order, kept by the server: rules,
/// Undo and every player see the same one. Each card gets a value from Sort By (and Then By for ties), read with
/// "here" as that card, like Move Cards' Which Cards. Cards that tie keep the order they had.
/// </summary>
public class SortCardsAction : IActionHandler
{
    private const string HighToLow = "1";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.SortCards, Key = "sortCards", Display = "Sort Cards",
        Sentence = "Sort the cards at {atPositions} by {by}[, then {thenBy}][, {direction}]",
        Required = new() { new[] { (int)P.AtPositions }, new[] { (int)P.By } },
        Description = "Puts the cards of each cell in order, e.g. a hand by suit then rank after the deal. " +
                      "Everyone sees the same order, and rules that read one card of the cell read the top one.",
        Parameters = new()
        {
            new() { Id = (int)P.AtPositions, Key = "atPositions", Display = "At Positions", Type = ParameterTypeEnum.Positions },
            new()
            {
                Id = (int)P.By, Key = "by", Display = "Sort By",
                Description = "A formula worked out for each card; this is that card (this.rank, this.suit, a card " +
                              "variable this.Strength), or one of the game's functions given it (high(this)). E.g. this.suit (suits " +
                              "together) or this.rank.",
                Type = ParameterTypeEnum.Formula,
            },
            new()
            {
                Id = (int)P.ThenBy, Key = "thenBy", Display = "Then By",
                Description = "Orders the cards that Sort By leaves equal, e.g. this.rank inside each suit.",
                Type = ParameterTypeEnum.Formula,
            },
            new()
            {
                Id = (int)P.Direction, Key = "direction", Display = "Direction (default is Low to high)",
                Type = ParameterTypeEnum.Select, Default = "0",
                Options = new()
                {
                    new("0", "Low to high", "The lowest card first (left of a fan, bottom of a pile), the highest on top"),
                    new(HighToLow, "High to low", "The highest card first (left of a fan, bottom of a pile), the lowest on top"),
                },
            },
            Looks.MoveLooks.AnimationParameter(), Looks.MoveLooks.SoundParameter("Heard while the cards are put in order"),
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var parameters = action.Parameters;
        var positionsString = RetrievalUtils.GetStringParameterValue(parameters, P.AtPositions);
        var by = RetrievalUtils.GetStringParameterValue(parameters, P.By);
        ExceptionHandlingUtils.ThrowExceptionIfAnyNullOrEmpty("Sort Cards needs At Positions and Sort By.",
            positionsString, by);
        var thenBy = RetrievalUtils.GetStringParameterValue(parameters, P.ThenBy);
        var highToLow = RetrievalUtils.GetStringParameterValue(parameters, P.Direction)?.Trim() == HighToLow;
        var positions = PickCells.NeedsWorkingOut(positionsString)
            ? PickCells.Cells(positionsString, VariableActionParams.Formulas(context), "Sort Cards: At Positions")
            : ParsingUtils.CsvToIntList(positionsString, "Sort Cards At Positions");
        ExceptionHandlingUtils.ThrowExceptionIfAnyIsInvalidGridId(
            $"Sort Cards: At Positions \"{positionsString}\" has a cell that is not on the board.", room.Grid,
            positions!.ToArray());

        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;
        var state = GameSnapshot.LiveOf(room);
        var formulas = string.IsNullOrWhiteSpace(thenBy) ? new[] { by! } : new[] { by!, thenBy! };
        if (Looks.MoveLooks.Of(action, context, "Sort Cards") is var look && look != Looks.MoveLook.Automatic) room.Table.Sorting = look;

        foreach (var position in positions!)
        {
            var cell = room.Grid[position];
            if (cell.Cards.Count < 2) continue;
            // Every card's values first (a broken formula stops the action before anything moves).
            var keys = cell.Cards.ToDictionary(card => card, card => formulas.Select(formula =>
            {
                try
                {
                    return new SortKey(Expression.Evaluate(formula,
                        new ExpressionContext(room, state, me, cell: position, taking: card).Drawing()));
                }
                catch (ExpressionException e)
                {
                    throw new ArgumentException($"Sort Cards \"{formula}\": {e.Message}");
                }
            }).ToArray(), ReferenceEqualityComparer.Instance);

            // The list is kept top first; "first" in a sort is the bottom (the left end of a fan or row).
            var bottomFirst = cell.Cards.AsEnumerable().Reverse().ToList();
            var comparer = Comparer<object>.Create((a, b) =>
            {
                var (x, y) = (keys[a], keys[b]);
                for (var i = 0; i < x.Length; i++)
                {
                    var c = x[i].CompareTo(y[i]);
                    if (c != 0) return highToLow ? -c : c;
                }

                return 0;
            });
            var sorted = bottomFirst.OrderBy(card => (object)card, comparer).ToList(); // stable: ties keep their order
            sorted.Reverse();
            cell.Cards.Clear();
            cell.Cards.AddRange(sorted);
            room.ThrowAnew(cell);
        }
    }

    /// <summary>A card's sort value: numbers (and choices, by their position) compare as numbers, the rest as text.</summary>
    private readonly struct SortKey : IComparable<SortKey>
    {
        private readonly double? _number;
        private readonly string _text;

        public SortKey(ExprValue value)
        {
            _text = value.ToString();
            try
            {
                _number = value.AsNumber();
            }
            catch (ExpressionException)
            {
                _number = null;
            }
        }

        public int CompareTo(SortKey other) => _number is { } a && other._number is { } b
            ? a.CompareTo(b)
            : string.Compare(_text, other._text, StringComparison.OrdinalIgnoreCase);
    }
}

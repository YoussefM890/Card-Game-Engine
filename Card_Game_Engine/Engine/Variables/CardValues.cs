using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// The card variables every card has without the creator defining them: [Rank], [Suit], [Color] and [Name].
/// They describe the standard deck; a card that isn't a standard card (later: custom decks) simply has no rank
/// or suit. Rank, Suit and Color are Choice variables so the usual formula rules apply: <c>[Rank] = Queen</c>,
/// <c>[Rank] &gt; 10</c> (by order) and <c>min([Rank], 10)</c> (by number).
/// </summary>
public static class CardBuiltIns
{
    // Negative ids: creator variables always have positive ids.
    public const int RankId = -101;
    public const int SuitId = -102;
    public const int ColorId = -103;
    public const int NameId = -104;

    public static readonly VariableDefinition Rank = Def(RankId, "Rank",
        new[] { "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Joker" });

    public static readonly VariableDefinition Suit = Def(SuitId, "Suit",
        new[] { "Hearts", "Diamonds", "Clubs", "Spades", "Other" });

    public static readonly VariableDefinition Color = Def(ColorId, "Color", new[] { "Red", "Black", "None" });

    /// <summary>The card's name as text ("Queen of Spades"). Compared as text, case doesn't matter.</summary>
    public static readonly VariableDefinition Name = new()
    {
        Id = NameId, Name = "Name", Type = VariableTypeEnum.Enum, Scope = VariableScopeEnum.Card,
    };

    public static readonly IReadOnlyList<VariableDefinition> All = new[] { Rank, Suit, Color, Name };

    public static VariableDefinition? Find(string name) =>
        All.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));

    public static bool IsBuiltIn(VariableDefinition def) => def.Id is RankId or SuitId or ColorId or NameId;

    /// <summary>The stored value of a built-in for a card (an option id; Name is handled as text by the caller).</summary>
    public static string Value(VariableDefinition def, Card card) => def.Id switch
    {
        RankId => card.FaceValue.ToString(),
        SuitId => ((int)card.Suit).ToString(),
        ColorId => card.Suit switch
        {
            SuitEnum.Hearts or SuitEnum.Diamonds => "1",
            SuitEnum.Clubs or SuitEnum.Spades => "2",
            _ => "3",
        },
        _ => card.Name,
    };

    /// <summary>"Queen of Spades" style name for a rank and suit (cards keep their own names; this is for display).</summary>
    public static string RankName(int rank) =>
        rank >= 1 && rank <= Rank.Options.Count ? Rank.Options[rank - 1].Name : rank.ToString();

    private static VariableDefinition Def(int id, string name, string[] options) => new()
    {
        Id = id, Name = name, Type = VariableTypeEnum.Enum, Scope = VariableScopeEnum.Card,
        Options = options.Select((o, i) => new VariableOption { Id = i + 1, Name = o }).ToList(),
    };
}

/// <summary>
/// The order card variables are worked out in: a variable comes after every card variable its formulas use
/// (like a spreadsheet). Variables that use each other in a loop can't be ordered; they are reported and get
/// their type's default value instead.
/// </summary>
public static class CardValueOrder
{
    /// <param name="Order">Every card variable, each after the ones it uses (loop members included, last).</param>
    /// <param name="InLoop">Ids of the variables that are part of a loop.</param>
    /// <param name="Problems">One message per loop.</param>
    public record Result(List<VariableDefinition> Order, HashSet<int> InLoop, List<string> Problems);

    public static Result Of(IEnumerable<VariableDefinition> variables)
    {
        var defs = variables.Where(v => v.Scope == VariableScopeEnum.Card).ToList();
        var uses = defs.ToDictionary(d => d.Id, d => Uses(d, defs));

        // Kahn's sort: repeatedly take the variables whose used variables are all placed already.
        var order = new List<VariableDefinition>();
        var placed = new HashSet<int>();
        bool progress;
        do
        {
            progress = false;
            foreach (var def in defs.Where(d => !placed.Contains(d.Id) && uses[d.Id].All(placed.Contains)).ToList())
            {
                order.Add(def);
                placed.Add(def.Id);
                progress = true;
            }
        } while (progress);

        // What is left is in a loop or uses one. Follow the uses from each left-over variable to find the loops.
        var left = defs.Where(d => !placed.Contains(d.Id)).ToList();
        var inLoop = new HashSet<int>();
        var problems = new List<string>();
        string Name(int id) => defs.First(d => d.Id == id).Name;
        foreach (var start in left)
        {
            if (inLoop.Contains(start.Id)) continue;
            var path = new List<int>();
            var current = start.Id;
            while (!path.Contains(current))
            {
                path.Add(current);
                current = uses[current].First(id => !placed.Contains(id)); // a left-over always uses a left-over
            }

            var loop = path.Skip(path.IndexOf(current)).ToList();
            if (loop.Any(inLoop.Contains)) continue; // already reported from another start
            inLoop.UnionWith(loop);
            problems.Add(loop.Count == 1
                ? $"Card variable \"{Name(loop[0])}\" uses itself, so its values can't be worked out."
                : "Card variables use each other in a loop: " +
                  string.Join(", which uses ", loop.Append(loop[0]).Select(Name)) +
                  ". Change one of them to break the loop.");
        }

        order.AddRange(left);
        return new Result(order, inLoop, problems);
    }

    /// <summary>The ids of the creator's card variables (not the built-ins) a card variable's formulas use.</summary>
    public static HashSet<int> Uses(VariableDefinition def, List<VariableDefinition> cardVariables)
    {
        var texts = new List<string?> { def.InitialValue };
        foreach (var exception in def.Exceptions)
        {
            texts.Add(exception.When);
            texts.Add(exception.Value);
        }

        var used = new HashSet<int>();
        foreach (var text in texts.Where(t => !string.IsNullOrWhiteSpace(t) && Expression.LooksLikeFormula(t)))
        {
            List<string> names;
            try
            {
                names = Expression.Check(text!);
            }
            catch (ExpressionException)
            {
                continue; // a syntax error is reported when the value is worked out
            }

            foreach (var name in names)
            {
                var other = cardVariables.FirstOrDefault(v =>
                    string.Equals(v.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (other != null) used.Add(other.Id);
            }
        }

        return used;
    }
}

/// <summary>
/// The value of every card variable for every card of a game. Values are fixed: each is worked out once (on first
/// use, or all at once by <see cref="Build"/> when the game is created). A value typed by hand for one copy of a
/// card (<see cref="Card.PinnedValues"/>) wins; otherwise the variable's exceptions and starting value decide,
/// which are formulas about the card itself. Card variables may use each other; loops are found beforehand
/// (<see cref="CardValueOrder"/>) and the variables in them get their default value.
/// </summary>
public class CardValueTable
{
    private readonly Room _room;
    private readonly Dictionary<(int Card, int Variable), string> _values = new();
    private readonly HashSet<(int Card, int Variable)> _computing = new();
    private readonly CardValueOrder.Result _order;

    public CardValueTable(Room room)
    {
        _room = room;
        _order = CardValueOrder.Of(room.Variables);
    }

    /// <summary>
    /// Works out every card variable for every card on the board and returns the table with the problems found
    /// (one per variable at most). A value that fails falls back to its type's default.
    /// </summary>
    public static (CardValueTable Table, List<string> Problems) Build(Room room)
    {
        var table = new CardValueTable(room);
        var problems = new List<string>(table._order.Problems);
        var cards = room.Grid.SelectMany(g => g.Cards).ToList();
        foreach (var def in table._order.Order)
        {
            foreach (var card in cards)
            {
                try
                {
                    table.Get(card, def);
                }
                catch (ExpressionException e)
                {
                    problems.Add($"Card variable \"{def.Name}\" for the {card.Name}: {e.Message}");
                    break;
                }
            }
        }

        return (table, problems);
    }

    /// <summary>The stored (canonical) value of a creator's card variable for a card.</summary>
    public string Get(Card card, VariableDefinition def)
    {
        var key = (card.Id, def.Id);
        if (_values.TryGetValue(key, out var value)) return value;
        if (!_computing.Add(key))
            throw new ExpressionException($"\"{def.Name}\" depends on itself (through other card variables).");
        try
        {
            value = Compute(card, def);
        }
        catch (ExpressionException)
        {
            _values[key] = VariableValues.Parse(def, null, _room.Players); // fall back to the default, once
            throw;
        }
        finally
        {
            _computing.Remove(key);
        }

        _values[key] = value;
        return value;
    }

    /// <summary>
    /// A card filter condition on a card variable (creator's or built-in): compares the card's value with
    /// <paramref name="value"/> by the variable's type (numbers by value, choices by their order).
    /// </summary>
    public bool Matches(object item, int variableId, Models.Filter.Enums.OperatorEnum op, string value)
    {
        if (item is not Card card) return false;
        var def = _room.Variables.FirstOrDefault(v => v.Id == variableId && v.Scope == VariableScopeEnum.Card)
                  ?? CardBuiltIns.All.FirstOrDefault(b => b.Id == variableId)
                  ?? throw new ArgumentException($"The filter uses card variable {variableId}, which doesn't exist.");

        int? order;
        if (def.Id == CardBuiltIns.NameId)
        {
            order = string.Equals(card.Name, value.Trim(), StringComparison.OrdinalIgnoreCase) ? 0 : null;
        }
        else
        {
            var stored = CardBuiltIns.IsBuiltIn(def) ? CardBuiltIns.Value(def, card) : Get(card, def);
            order = VariableValues.Compare(def, stored, VariableValues.Parse(def, value, _room.Players));
        }

        return op switch
        {
            Models.Filter.Enums.OperatorEnum.EqualTo => order == 0,
            Models.Filter.Enums.OperatorEnum.NotEqualTo => order != 0,
            Models.Filter.Enums.OperatorEnum.GreaterThan => order > 0,
            Models.Filter.Enums.OperatorEnum.LessThan => order < 0,
            Models.Filter.Enums.OperatorEnum.GreaterThanOrEqualTo => order >= 0,
            Models.Filter.Enums.OperatorEnum.LessThanOrEqualTo => order <= 0,
            _ => throw new ArgumentException($"Operator {op} isn't supported for card variables."),
        };
    }

    private string Compute(Card card, VariableDefinition def)
    {
        var context = new ExpressionContext(_room, GameSnapshot.LiveOf(_room), card: card);
        try
        {
            if (card.PinnedValues.TryGetValue(def.Id, out var pinned))
                return Expression.ValueFor(def, pinned, context);
            // In a loop (reported by Build): the default, without trying.
            if (_order.InLoop.Contains(def.Id))
                return VariableValues.Parse(def, null, _room.Players);

            foreach (var exception in def.Exceptions)
            {
                if (string.IsNullOrWhiteSpace(exception.When)) continue;
                if (Expression.Evaluate(exception.When, context).AsBool())
                    return Expression.ValueFor(def, exception.Value, context);
            }

            return Expression.ValueFor(def, def.InitialValue, context);
        }
        catch (ArgumentException e)
        {
            throw new ExpressionException(e.Message);
        }
    }
}

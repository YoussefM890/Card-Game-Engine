using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// The card variables every game starts with, as the standard deck has them: Rank, Suit, Color and Name.
/// Rank, Suit and Color are Choice variables so the usual formula rules apply: <c>this.Rank = Queen</c>,
/// <c>this.Rank &gt; 10</c> (by order) and <c>min(this.Rank, 10)</c> (by number). A game may change them
/// (<see cref="CardColumns"/>): these are the defaults and the ids they keep.
/// </summary>
public static class CardBuiltIns
{
    // Negative ids: creator variables always have positive ids.
    public const int RankId = -101;
    public const int SuitId = -102;
    public const int ColorId = -103;
    public const int NameId = -104;

    // Ranks count their place (Ace 1 ... King 13, Joker 14), as a game's own Rank does by default: so
    // this.Rank <> 0 or this.Rank = 15 compare as numbers instead of failing as "not a choice" (v0.46)
    public static readonly VariableDefinition Rank = Numbered(Def(RankId, "Rank",
        new[] { "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Joker" }));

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

    /// <summary>Red for Hearts and Diamonds, Black for Clubs and Spades, None for everything else (as option ids).</summary>
    public static string StandardColor(int suit) => suit switch
    {
        (int)SuitEnum.Hearts or (int)SuitEnum.Diamonds => "1",
        (int)SuitEnum.Clubs or (int)SuitEnum.Spades => "2",
        _ => "3",
    };

    /// <summary>
    /// v0.54: the id a choice of a game's own Rank, Suit or Color has when none is said, for a game written as code. A
    /// standard name keeps the standard id (it is the picture the card shows), "No colour" is no suit, and the game's own
    /// choices count from 101: with 1, 2, 3... a card of the second colour would be drawn as a diamond.
    /// </summary>
    public static int ChoiceId(string column, string name, int index)
    {
        name = name.Trim();
        var standard = Find(column)?.Options.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
        if (standard != null) return standard.Id;
        if (column.Equals("suit", StringComparison.OrdinalIgnoreCase) &&
            (name.Equals("None", StringComparison.OrdinalIgnoreCase) || name.StartsWith("No ", StringComparison.OrdinalIgnoreCase)))
            return (int)SuitEnum.Other;
        return 101 + index;
    }

    private static VariableDefinition Numbered(VariableDefinition def)
    {
        foreach (var option in def.Options) option.Number = option.Id;
        return def;
    }

    private static VariableDefinition Def(int id, string name, string[] options) => new()
    {
        Id = id, Name = name, Type = VariableTypeEnum.Enum, Scope = VariableScopeEnum.Card,
        Options = options.Select((o, i) => new VariableOption { Id = i + 1, Name = o }).ToList(),
    };
}

/// <summary>
/// The default card variables of one game: the standard Rank, Suit and Color with the game's changes
/// (<see cref="CardColumnSettings"/>): its own names, its own choices (a Skip next to Ace…Joker, colours for
/// suits, Ace counting as 14) or switched off. A card stores its Rank and Suit as option ids
/// (<see cref="Card.FaceValue"/>, <see cref="Card.Suit"/>), so renaming or renumbering never touches a card.
/// </summary>
public class CardColumns
{
    /// <summary>What every game without <c>cardColumns</c> has: exactly the standard deck's variables.</summary>
    public static readonly CardColumns Standard = new(null);

    private readonly HashSet<int> _hidden = new();

    public CardColumns(CardColumnSettings? settings)
    {
        Changed = settings != null;
        Rank = Build(CardBuiltIns.Rank, settings?.Rank);
        Suit = Build(CardBuiltIns.Suit, settings?.Suit);
        Color = Build(CardBuiltIns.Color, settings?.Color);
        // Renaming Red to Rouge keeps the standard working out (by suit); only a rule of the game's own replaces it
        OwnColor = Color != null && settings?.Color is { } color &&
                   (color.Exceptions is { Count: > 0 } || !string.IsNullOrWhiteSpace(color.InitialValue));
        All = new[] { Rank, Suit, Color, CardBuiltIns.Name }.Where(d => d != null).Select(d => d!).ToList();
        foreach (var (column, def) in new[] { (settings?.Rank, Rank), (settings?.Suit, Suit), (settings?.Color, Color) })
            if (column?.Hidden == true && def != null)
                _hidden.Add(def.Id);
    }

    /// <summary>Null when the game switched it off.</summary>
    public VariableDefinition? Rank { get; }

    public VariableDefinition? Suit { get; }
    public VariableDefinition? Color { get; }

    /// <summary>The game wrote <c>cardColumns</c> (even an empty one).</summary>
    public bool Changed { get; }

    /// <summary>Color has the game's own value and exceptions: worked out like a creator's card variable.</summary>
    public bool OwnColor { get; }

    /// <summary>The ones the game uses, Name included.</summary>
    public IReadOnlyList<VariableDefinition> All { get; }

    /// <summary>Whether players see this column's value when they point at a card.</summary>
    public bool ShownToPlayers(VariableDefinition def) => !_hidden.Contains(def.Id);

    /// <summary>
    /// By the game's name for it, else by its standard name (a game that calls Suit "Colour" still understands
    /// this.Suit; the caller looks at the creator's own variables first, so one of those named Suit wins).
    /// </summary>
    public VariableDefinition? Find(string name)
    {
        bool Same(string a) => string.Equals(a, name.Trim(), StringComparison.OrdinalIgnoreCase);
        return All.FirstOrDefault(d => Same(d.Name))
               ?? All.FirstOrDefault(d => Same(CardBuiltIns.All.First(b => b.Id == d.Id).Name));
    }

    public VariableDefinition? ById(int id) => All.FirstOrDefault(d => d.Id == id);

    /// <summary>The stored value of a default card variable for a card (an option id; Name is the card's name).</summary>
    public string Stored(VariableDefinition def, Card card, Room room)
    {
        Running.SecretWatch.Now?.Card(card, def);
        return Of(def, card, room);
    }

    private string Of(VariableDefinition def, Card card, Room room) => def.Id switch
    {
        CardBuiltIns.RankId => card.FaceValue.ToString(),
        CardBuiltIns.SuitId => card.Suit.ToString(),
        CardBuiltIns.ColorId => OwnColor ? room.CardValues.Get(card, def) : CardBuiltIns.StandardColor(card.Suit),
        _ => card.Name,
    };

    /// <summary>"Queen of Spades", "Skip of Crimson", "Joker": the name of a card that has none of its own.</summary>
    public string CardName(int value, int suit)
    {
        var rank = Rank?.Options.FirstOrDefault(o => o.Id == value)?.Name;
        var suitName = suit == (int)SuitEnum.Other ? null : Suit?.Options.FirstOrDefault(o => o.Id == suit)?.Name;
        if (value == 14) suitName = null; // the Joker's id: a card of no suit
        if (rank == null) return suitName ?? "Card";
        return suitName == null ? rank : $"{rank} of {suitName}";
    }

    /// <summary>What's wrong with the game's changes, in words (the checker and Save &amp; play report them).</summary>
    public List<string> Problems()
    {
        var problems = new List<string>();
        foreach (var def in new[] { Rank, Suit, Color }.Where(d => d != null).Select(d => d!))
        {
            if (def.Options.Any(o => string.IsNullOrWhiteSpace(o.Name)))
                problems.Add($"Card variable \"{def.Name}\" has a choice without a name.");
            foreach (var same in def.Options.GroupBy(o => o.Id).Where(g => g.Count() > 1))
                problems.Add($"Card variable \"{def.Name}\": choices {string.Join(" and ", same.Select(o => $"\"{o.Name}\""))} " +
                             $"share the id {same.Key}; every choice needs its own.");
            foreach (var same in def.Options.Where(o => !string.IsNullOrWhiteSpace(o.Name))
                         .GroupBy(o => o.Name.Trim().ToLowerInvariant()).Where(g => g.Count() > 1))
                problems.Add($"Card variable \"{def.Name}\" has the choice \"{same.First().Name}\" {same.Count()} times.");
        }

        // Without a rule of its own, Color is still worked out from the four standard suits: it needs their choices
        if (Color != null && !OwnColor && CardBuiltIns.Color.Options.Any(o => Color.Options.All(c => c.Id != o.Id)))
            problems.Add($"Card variable \"{Color.Name}\" no longer has all of the standard choices (Red, Black, None) but " +
                         "nothing says how it's worked out: give it a value for every card and exceptions, or switch it off.");

        var names = new[] { Rank, Suit, Color }.Where(d => d != null).Select(d => d!.Name.Trim().ToLowerInvariant()).ToList();
        foreach (var same in names.GroupBy(n => n).Where(g => g.Count() > 1))
            problems.Add($"Two of the default card variables are both named \"{same.Key}\".");
        return problems;
    }

    private VariableDefinition? Build(VariableDefinition standard, CardColumn? column)
    {
        if (column == null) return standard;
        if (column.Off) return null;

        var options = (column.Options is { Count: > 0 } own ? own : standard.Options)
            .Select(o => new VariableOption { Id = o.Id, Name = (o.Name ?? "").Trim(), Number = o.Number }).ToList();
        // Every choice of a changed column counts as a number: a standard one as before (its id: Ace 1, King 13),
        // a game's own as the next number after the highest so far.
        var highest = options.Where(o => o.Id <= standard.Options.Count).Select(o => o.Number ?? o.Id)
            .Concat(options.Where(o => o.Number != null).Select(o => o.Number!.Value)).DefaultIfEmpty(0).Max();
        foreach (var option in options.Where(o => o.Number == null))
            option.Number = option.Id <= standard.Options.Count ? option.Id : ++highest;

        return new VariableDefinition
        {
            Id = standard.Id,
            Name = string.IsNullOrWhiteSpace(column.Name) ? standard.Name : column.Name.Trim(),
            ShownAs = string.IsNullOrWhiteSpace(column.ShownAs) ? null : column.ShownAs.Trim(),
            Type = VariableTypeEnum.Enum,
            Scope = VariableScopeEnum.Card,
            Options = options,
            InitialValue = column.InitialValue,
            Exceptions = column.Exceptions ?? new(),
        };
    }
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
                names = Expression.NamesRead(text!).ToList(); // this.Points, cell(3).top.Points: names after a dot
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
/// The value of every card variable for every card of a game. Rules may change them (v0.51: Set Variable, Add To
/// Variable and Reset Card Variables keep those in the game's VariableStore); the rest are fixed: each is worked out once (on first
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
    private readonly VariableStore? _moment;

    public CardValueTable(Room room)
    {
        _room = room;
        _order = CardValueOrder.Of(room.Variables);
    }

    private CardValueTable(CardValueTable now, VariableStore moment)
    {
        (_room, _values, _computing, _order, _moment) = (now._room, now._values, now._computing, now._order, moment);
    }

    /// <summary>
    /// v0.54: the cards' values as they were with these game values. A condition that waits to become true also looks
    /// at the moment before; read as they are now, a value a rule just set never seemed to have changed.
    /// </summary>
    public CardValueTable At(VariableStore values) => new(this, values);

    /// <summary>What has been worked out so far, as a copy (Rehearsal).</summary>
    public Dictionary<(int Card, int Variable), string> Known() => new(_values);

    /// <summary>What another room with the same game has worked out holds here too.</summary>
    public void Take(Dictionary<(int Card, int Variable), string> known)
    {
        _values.Clear();
        foreach (var (key, value) in known) _values[key] = value;
    }

    /// <summary>
    /// v0.58: these values for another room with the same cards (a bot's pretend room). The start values are worked out
    /// already; the copy keeps its own, so two threads never write in one table.
    /// </summary>
    public CardValueTable For(Room room) => new(this, room);

    private CardValueTable(CardValueTable of, Room room)
    {
        (_room, _order) = (room, of._order);
        lock (of._values) foreach (var (key, value) in of._values) _values[key] = value;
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
        // A Color the game wrote itself is worked out like the creator's own card variables
        var defs = room.Columns.OwnColor ? table._order.Order.Prepend(room.Columns.Color!) : table._order.Order;
        foreach (var def in defs)
        {
            foreach (var card in cards)
            {
                try
                {
                    table.Own(card, def); // every start value now, before any rule runs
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

    /// <summary>
    /// The stored (canonical) value of a creator's card variable for a card: the value a rule set on it (v0.51,
    /// kept with the game's other values, so a new game and the debugger's steps back bring it back too), else
    /// the card's own value. <paramref name="values"/>: at another moment (see <see cref="At"/>).
    /// </summary>
    public string Get(Card card, VariableDefinition def, VariableStore? values = null) =>
        def.Scope == VariableScopeEnum.Card && (values ?? _moment ?? _room.VariableValues).Get(def.Id, card.Id) is { } set ? set : Own(card, def);

    /// <summary>
    /// The card's own value of a card variable: what its formulas and exceptions gave when the game started (PO,
    /// 2026-12-19: a formula fills in every card at the start, so nobody types them by hand). It is never worked out
    /// again, also when a rule changes another of the card's values (Double = this.Power * 2 keeps its start value),
    /// so every card behaves the same. Values that keep being worked out are a later option (board, Later).
    /// </summary>
    public string Own(Card card, VariableDefinition def)
    {
        Running.SecretWatch.Now?.Card(card, def);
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
                  ?? _room.Columns.ById(variableId)
                  ?? throw new ArgumentException($"The filter uses card variable {variableId}, which doesn't exist.");

        int? order;
        bool same;
        if (def.Id == CardBuiltIns.NameId)
        {
            Running.SecretWatch.Now?.Card(card);
            same = string.Equals(card.Name, value.Trim(), StringComparison.OrdinalIgnoreCase);
            order = same ? 0 : null;
        }
        else
        {
            var stored = CardBuiltIns.IsBuiltIn(def) ? _room.Columns.Stored(def, card, _room) : Get(card, def);
            // A filter names a choice by its id (what the filter dialog writes); a name works too.
            var wanted = def.Type == VariableTypeEnum.Enum && def.Options.Any(o => o.Id.ToString() == value.Trim())
                ? value.Trim()
                : VariableValues.Parse(def, value, _room.Players);
            order = VariableValues.Compare(def, stored, wanted);
            same = VariableValues.Same(def, stored, wanted);
        }

        return op switch
        {
            Models.Filter.Enums.OperatorEnum.EqualTo => same,
            Models.Filter.Enums.OperatorEnum.NotEqualTo => !same,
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

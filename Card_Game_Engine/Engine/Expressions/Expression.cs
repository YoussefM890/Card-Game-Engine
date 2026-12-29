using System.Globalization;
using System.Text;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>A readable error in a formula, shown to creators.</summary>
public class ExpressionException : Exception
{
    public ExpressionException(string message) : base(message)
    {
    }
}

/// <summary>
/// A formula that can't be worked out only because a variable it names holds nothing yet (a Cell variable with
/// no cell, a Player variable with no player). An error where a value is needed now (a rule's step); where a
/// list is read as the game stands (v0.45: Card Moved's cells, a permission line, a pick's cells, who sees a
/// button) such a part just names nothing for now.
/// </summary>
public class NothingYetException : ExpressionException
{
    public NothingYetException(string message) : base(message)
    {
    }
}

/// <summary>
/// What a formula can see while it is evaluated: the room, the game state, and whose values unqualified
/// player/team references mean ("me" is the player who acted or is viewing).
/// </summary>
public class ExpressionContext
{
    public ExpressionContext(Room room, GameSnapshot state, int? me = null, int? currentPlayer = null,
        int? currentTeam = null, Card? card = null, int? cell = null, Card? taking = null, PickSet? picks = null,
        bool picking = false, Tables.TableRowRef? row = null)
    {
        Row = row;
        Cell = cell;
        Taking = taking;
        // The picks of the player action whose event is running, unless a draft's picks are given.
        Picks = picks ?? room.RuleService?.Current?.Picks;
        // v0.51: what started the rule whose step runs (moved, changed)
        Happened = room.RuleService?.Happening;
        Picking = picking;
        Room = room;
        State = state;
        Me = me;
        CurrentPlayer = currentPlayer;
        CurrentTeam = currentTeam;
        Card = card;
    }

    public Room Room { get; }
    public GameSnapshot State { get; }

    /// <summary>The player who acted (actions) or is looking (button availability), if any.</summary>
    public int? Me { get; }

    /// <summary>The player whose value is being computed (per-player actions and triggers).</summary>
    public int? CurrentPlayer { get; private set; }

    /// <summary>The team whose value is being computed (per-team actions and triggers).</summary>
    public int? CurrentTeam { get; private set; }

    /// <summary>
    /// The card unqualified card references mean: the card whose value is being worked out (card variable
    /// formulas), or each card in turn inside total().
    /// </summary>
    public Card? Card { get; private set; }

    /// <summary>The cell a move permission is being decided for: what "here" means in its condition.</summary>
    public int? Cell { get; }

    /// <summary>
    /// The card a player is taking, while a take-from permission is decided: card references to "here" read this
    /// card (this.Suit). For a cell where any card may be taken it is the card picked; elsewhere the top card.
    /// </summary>
    public Card? Taking { get; }

    /// <summary>
    /// The picks of a player action (v0.38): while they are in play, reading a pick's variable gives the pick. A
    /// draft's picks while a player is picking, else those of the action whose event is running; null outside both.
    /// </summary>
    public PickSet? Picks { get; }

    /// <summary>
    /// v0.51: what started the rule whose step is running (the cards that moved, whose variable changed): what moved
    /// and changed read. Null outside such a rule.
    /// </summary>
    public Card_Game_Engine.Engine.Running.Happened? Happened { get; private set; }

    /// <summary>The same context with what started a rule (tests and the debugger work out a step's formula with it).</summary>
    public ExpressionContext WithHappened(Card_Game_Engine.Engine.Running.Happened? happened)
    {
        var copy = Copy();
        copy.Happened = happened;
        return copy;
    }

    /// <summary>A pick is being decided (its condition): adds() leaves the cards already picked out.</summary>
    public bool Picking { get; }

    /// <summary>
    /// The row of a table whose formula column is being worked out (v0.45): the table's column names mean this
    /// row's cells there. Null everywhere else.
    /// </summary>
    public Tables.TableRowRef? Row { get; private set; }

    /// <summary>The same context inside one row of a table.</summary>
    public ExpressionContext WithRow(Tables.TableRowRef row)
    {
        var copy = Copy();
        copy.Row = row;
        copy.MayDraw = false; // (a table's cell is worked out again each time something reads it)
        return copy;
    }

    /// <summary>
    /// v0.61: whether chance may be asked here (random(1, 6), list.random). Only what is worked out once, when it is needed, says
    /// so: a step's boxes, a start value, a timer's time. Everything else is worked out again and again (a condition, a look, what
    /// counts for bots) and would give something else each time: chance is refused wherever nobody said that it may be asked.
    /// </summary>
    public bool MayDraw { get; private set; }

    /// <summary>v0.61: the same context where chance may be asked (<see cref="MayDraw"/>).</summary>
    public ExpressionContext Drawing()
    {
        if (MayDraw) return this;
        var copy = Copy();
        copy.MayDraw = true;
        return copy;
    }

    /// <summary>The same context with one thing changed (the named items of a formula go along).</summary>
    private ExpressionContext Copy() => (ExpressionContext)MemberwiseClone();

    /// <summary>
    /// The named values a formula part can read (v0.47): the item of a list's where(c => ...), a function's
    /// inputs and names. The innermost first.
    /// </summary>
    public FormulaLocal? Locals { get; private set; }

    /// <summary>Inside a game's own function: me, owner, this and here have no meaning there (only its inputs).</summary>
    public bool InFunction { get; private set; }

    public FormulaLocal? Local(string name)
    {
        for (var local = Locals; local != null; local = local.Next)
            if (string.Equals(local.Name, name, StringComparison.OrdinalIgnoreCase))
                return local;
        return null;
    }

    /// <summary>The same context with one more named value.</summary>
    public ExpressionContext WithLocal(string name, ExprValue value) => WithLocal(new FormulaLocal(name, value));

    public ExpressionContext WithLocal(FormulaLocal local)
    {
        var copy = Copy();
        local.Next = Locals;
        copy.Locals = local;
        return copy;
    }

    /// <summary>
    /// What a game's own function sees: the game, who acted and the picks in play. Not the asker's "here",
    /// current card, row, current player or named items: a function reads those only as inputs, so its answer
    /// depends on its inputs and the game alone.
    /// </summary>
    public ExpressionContext ForFunction() => new(Room, State, Me, picks: Picks, picking: Picking) { InFunction = true, MayDraw = MayDraw };

    /// <summary>The same with the function's inputs.</summary>
    public ExpressionContext ForFunction(IReadOnlyList<string> names, IReadOnlyList<ExprValue> values)
    {
        var inside = ForFunction();
        for (var i = 0; i < values.Count; i++) inside.Locals = new FormulaLocal(names[i], values[i]) { Next = inside.Locals };
        return inside;
    }

    /// <summary>The same context for one owner of a variable (its player or team).</summary>
    public ExpressionContext ForOwner(VariableDefinition def, int owner) => def.Scope switch
    {
        VariableScopeEnum.Player => WithOwner(owner, Room.GetTeamOf(owner)),
        VariableScopeEnum.Team => WithOwner(null, owner),
        _ => this,
    };

    private ExpressionContext WithOwner(int? player, int? team)
    {
        var copy = Copy();
        copy.CurrentPlayer = player;
        copy.CurrentTeam = team;
        return copy;
    }

    /// <summary>The same context about one card.</summary>
    public ExpressionContext WithCard(Card card)
    {
        var copy = Copy();
        copy.Card = card;
        return copy;
    }

    /// <summary>
    /// The cards a Cards variable names, each with the cell it was taken from: the pick that fills it while that
    /// pick is in play, else what a rule stored in it.
    /// </summary>
    public IReadOnlyList<PickedCard> Named(VariableDefinition cards) =>
        Picks?.Of(cards) is { } pick
            ? pick.Cards
            : CardLists.Read(State.Variables.Get(cards.Id, VariableStore.GameOwner));

    /// <summary>The cell a Cell variable holds (null: none): the pick that fills it, else what a rule stored.</summary>
    public int? CellIn(VariableDefinition cell) =>
        Picks?.Of(cell) is { } pick
            ? pick.Cell
            : int.TryParse(State.Variables.Get(cell.Id, VariableStore.GameOwner), out var stored) ? stored : null;

    /// <summary>
    /// The cards a cell number names: a cell of the board, or the cards of a Cards variable (game.Taken) wherever
    /// they lie now. <paramref name="what"/> names the formula part in the error.
    /// </summary>
    public IReadOnlyList<Card> CardsAt(int position, string what)
    {
        if (CardLists.VariableOf(Room, position) is { } variable)
            return CardLists.OnBoard(Named(variable), State.Grid);
        if (position < 0 || position >= State.Grid.Count)
            throw new ExpressionException($"{what}: there is no cell {position}.");
        return State.Grid[position].Cards;
    }
}

/// <summary>A named value of a formula (v0.47). A function's name is worked out the first time it is read.</summary>
public sealed class FormulaLocal
{
    private ExprValue? _value;
    private Func<ExprValue>? _work;
    private bool _working;

    public FormulaLocal(string name, ExprValue value) => (Name, _value) = (name, value);
    public FormulaLocal(string name, Func<ExprValue> work) => (Name, _work) = (name, work);

    public string Name { get; }
    public FormulaLocal? Next { get; internal set; }

    public ExprValue Value
    {
        get
        {
            if (_value != null) return _value;
            if (_working) throw new ExpressionException($"\"{Name}\" needs itself to be worked out.");
            _working = true;
            try
            {
                return _value = _work!();
            }
            finally
            {
                _working = false;
            }
        }
    }
}

/// <summary>What a formula value is beyond a number, yes/no or text (v0.47).</summary>
public enum ValueKind
{
    Plain,
    Player,
    Team,
    Cell,
    Card,
    List,

    /// <summary>A row of a table (v0.50): row, tables.Seats.first; what is asked of it is one of its columns.</summary>
    Row,

    /// <summary>
    /// v0.53: a player's, side's or card's variable read from a Variable column (lane.Damage), not yet a value:
    /// .of(player) says whose value (<see cref="ExprValue.Thing"/>).
    /// </summary>
    Variable,

    /// <summary>v0.60: a timer (game.Turn_Clock, me.Clock): what is asked of it comes after its dot.</summary>
    Timer,
}

/// <summary>
/// The result of a formula. Variable values keep their definition, so they compare by their type
/// (choices by order, players by identity) and plain words on the other side are read as names.
/// </summary>
public class ExprValue
{
    public double? Number { get; private init; }
    public bool? Bool { get; private init; }
    public string? Text { get; private init; }
    public VariableDefinition? Def { get; private init; }

    // ---- typed values (v0.47)

    /// <summary>What every player value is typed by, so it compares as a Player variable does (by name or id).</summary>
    public static readonly VariableDefinition PlayerDef = new() { Name = "Player", Type = VariableTypeEnum.Player };

    private IReadOnlyList<ExprValue>? _items;
    private Func<IReadOnlyList<ExprValue>>? _read;

    public ValueKind Kind { get; private init; }

    /// <summary>The card of a card value (null: no card, as an empty cell's top card).</summary>
    public Card? Card { get; private init; }

    /// <summary>What a list's items are, when known.</summary>
    public FormulaType? ItemType { get; private init; }

    /// <summary>An item that is not there (the first of an empty list): it reads as 0, no or nothing.</summary>
    public bool IsNothing { get; private init; }

    /// <summary>A list's items (null: not a list).</summary>
    public IReadOnlyList<ExprValue>? Items => Kind != ValueKind.List ? null : _items ??= _read!();

    public bool IsPlayer => Kind == ValueKind.Player || Def?.Type == VariableTypeEnum.Player;

    public static ExprValue OfCard(Card? card) => new() { Kind = ValueKind.Card, Card = card, IsNothing = card == null };
    public static ExprValue OfCell(int cell) => cell is >= 0 and < Most ? Cells[cell] : new() { Kind = ValueKind.Cell, Number = cell };
    public static ExprValue OfPlayer(int id) => id is >= 0 and < MostPlayers ? People[id] : Person(id);
    private static ExprValue Person(int id) => new() { Kind = ValueKind.Player, Text = id.ToString(CultureInfo.InvariantCulture), Def = PlayerDef };
    public static ExprValue OfTeam(string name) => new() { Kind = ValueKind.Team, Text = name };

    /// <summary>The row of a table a row value is (null: not a row).</summary>
    public Tables.TableRowRef? Row { get; private init; }

    public static ExprValue OfRow(Tables.TableRowRef row) => new() { Kind = ValueKind.Row, Row = row };

    /// <summary>v0.60: the timer this value is, and the player whose it is (0: the game's); null: no timer.</summary>
    public (Timers.TimerDefinition Timer, int Owner)? Timer { get; private init; }

    public static ExprValue OfTimer(Timers.TimerDefinition timer, int? owner) => new() { Kind = ValueKind.Timer, Timer = (timer, owner ?? 0), Text = timer.Name };

    /// <summary>
    /// v0.53: the variable this value is, when it was read from a Variable column (lane.Damage): what a step's
    /// Variable box changes. A game variable's value carries it; a player's, side's or card's variable is only that
    /// (<see cref="ValueKind.Variable"/>) until .of(...) reads one owner's value.
    /// </summary>
    public VariableDefinition? Thing { get; private set; }

    /// <summary>v0.53: a player's, side's or card's variable itself (see <see cref="Thing"/>).</summary>
    public static ExprValue OfThing(VariableDefinition def) => new() { Kind = ValueKind.Variable, Thing = def, Text = def.Name };

    /// <summary>v0.53: the same value, knowing it is the value of that variable (a game variable read from a Variable column).</summary>
    public ExprValue AsThing(VariableDefinition def)
    {
        var copy = (ExprValue)MemberwiseClone();
        copy.Thing = def;
        return copy;
    }

    /// <summary>v0.53: what to write where a variable is read without saying whose.</summary>
    private string Whose() => Tables.VariableColumns.SayWhose(Thing!);

    private string TimerSays() => $"{Text!.Trim()} is a timer: say what of it: .left (seconds), .running (yes/no) or .player.";

    public static ExprValue OfList(IReadOnlyList<ExprValue> items, FormulaType? itemType = null) =>
        new() { Kind = ValueKind.List, _items = items, ItemType = itemType };

    /// <summary>
    /// A Cards variable: a list of cards, and still the number that stands for it where a cell goes
    /// (cards(game.Taken), see <see cref="CardLists"/>). The cards are looked up when first read.
    /// </summary>
    public static ExprValue OfCards(double number, Func<IReadOnlyList<ExprValue>> read) =>
        new() { Kind = ValueKind.List, Number = number, _read = read, ItemType = FormulaType.Card };

    /// <summary>The value of something that is not there, of a type: no card, no player, an empty list, 0, no, "".</summary>
    public static ExprValue Nothing(FormulaType? type) => type?.Kind switch
    {
        FormulaKind.Card => OfCard(null),
        FormulaKind.Cell => new() { Kind = ValueKind.Cell, IsNothing = true },
        FormulaKind.Player => new() { Kind = ValueKind.Player, Text = "", Def = PlayerDef, IsNothing = true },
        FormulaKind.Team => new() { Kind = ValueKind.Team, Text = "", IsNothing = true },
        FormulaKind.List => OfList(Array.Empty<ExprValue>(), type.Item),
        FormulaKind.Number => new() { Number = 0, IsNothing = true },
        FormulaKind.YesNo => new() { Bool = false, IsNothing = true },
        _ => new() { Text = "", IsNothing = true },
    };

    /// <summary>The value's type as far as it shows (a bare name is not known to be more than a name).</summary>
    public FormulaType Type => Kind switch
    {
        ValueKind.Card => FormulaType.Card,
        ValueKind.List => FormulaType.ListOf(ItemType ?? FormulaType.Unknown),
        ValueKind.Cell => FormulaType.Cell,
        ValueKind.Team => FormulaType.Team,
        ValueKind.Row => FormulaType.RowOf(Row?.Table.Name),
        ValueKind.Timer => FormulaType.Timer,
        ValueKind.Variable => FormulaType.VariableOf(Tables.VariableKind.Of(Thing!)),
        _ => IsPlayer ? FormulaType.Player
            : Def?.Type == VariableTypeEnum.PlayerList ? FormulaType.ListOf(FormulaType.Player)
            : Def?.Type == VariableTypeEnum.Enum ? FormulaType.ChoiceOf(Def.Name)
            : Bool != null ? FormulaType.YesNo
            : Number != null ? FormulaType.Number
            : FormulaType.Unknown,
    };

    /// <summary>The value in a message: "a card", "a list of cards", "5", "\"Hearts\"".</summary>
    public string Described() => Kind switch
    {
        ValueKind.Card => Card == null ? "no card" : $"a card ({Card.Name})",
        ValueKind.List => Type.Words,
        ValueKind.Cell => Number == null ? "no cell" : $"cell {ToString()}",
        ValueKind.Row => $"row {Row!.Index + 1} of {Row.Table.Name.Trim()}",
        ValueKind.Timer => $"a timer ({Text!.Trim()})",
        ValueKind.Variable => $"{Tables.VariableKind.Of(Thing!).Words} variable ({Thing!.Name.Trim()})",
        _ => Number != null || Bool != null ? ToString() : $"\"{ToString()}\"",
    };

    public static ExprValue Of(double n) => n is >= -1 and < Most && n == (int)n && (n != 0 || !double.IsNegative(n)) ? Whole[(int)n + 1] : new() { Number = n };
    public static ExprValue Of(bool b) => b ? Yes : No;

    // Yes, no, small numbers and cells are what nearly every formula works with, and a value never changes once made: one of each
    // is enough (a bot that thinks works out thousands of formulas a second, and all those values had to be cleared away again)
    private const int Most = 256;
    private static readonly ExprValue Yes = new() { Bool = true }, No = new() { Bool = false };
    private static readonly ExprValue[] Whole = Enumerable.Range(-1, Most + 1).Select(n => new ExprValue { Number = n }).ToArray();
    private const int MostPlayers = 32;
    private static readonly ExprValue[] People = Enumerable.Range(0, MostPlayers).Select(Person).ToArray();
    private static readonly ExprValue[] Cells = Enumerable.Range(0, Most).Select(n => new ExprValue { Kind = ValueKind.Cell, Number = n }).ToArray();
    public static ExprValue OfText(string t) => new() { Text = t };

    /// <summary>A stored variable value, typed by its definition.</summary>
    public static ExprValue OfVariable(VariableDefinition def, string stored) => def.Type switch
    {
        VariableTypeEnum.Number => new() { Number = double.Parse(stored, CultureInfo.InvariantCulture), Def = def },
        VariableTypeEnum.Boolean => new() { Bool = stored == "true", Def = def },
        _ => new() { Text = stored, Def = def },
    };

    /// <summary>
    /// The value as a number. A choice counts as its position in its list (1 = first option): card ranks are
    /// numbers this way (Ace 1, Jack 11, King 13), which is what this.Rank + 1 and min(this.Rank, 10) need.
    /// </summary>
    public double AsNumber()
    {
        if (Number is { } number) return number;
        if (Kind == ValueKind.Card) throw new ExpressionException("A card is not a number: say what of it, e.g. card.rank.");
        if (Kind == ValueKind.Row) throw new ExpressionException("A row is not a number: say which of its columns, e.g. row.Score.");
        if (Kind == ValueKind.List) throw new ExpressionException("A list is not a number: say what of it, e.g. list.count.");
        if (Kind == ValueKind.Variable) throw new ExpressionException(Whose());
        if (Kind == ValueKind.Timer) throw new ExpressionException(TimerSays());
        if (Kind == ValueKind.Cell) throw new NothingYetException("There is no cell there (a cell was needed, and nothing was found).");
        return IsNothing ? 0 : PlainNumber();
    }

    private double PlainNumber() =>
        Number ?? (Bool is { } b ? (b ? 1 : 0)
            : Def is { Type: VariableTypeEnum.Enum } choice &&
              choice.Options.FirstOrDefault(o => o.Id.ToString() == Text)?.Number is { } numbered ? numbered
            : double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n
            : throw new ExpressionException($"\"{ToString()}\" is not a number."));

    public bool AsBool() =>
        Kind == ValueKind.Variable ? throw new ExpressionException(Whose())
        : Kind == ValueKind.Timer ? throw new ExpressionException(TimerSays())
        : Kind is ValueKind.Card or ValueKind.List
            ? throw new ExpressionException($"{(Kind == ValueKind.Card ? "A card" : "A list")} is not yes/no: ask something of it, e.g. {(Kind == ValueKind.Card ? "card.rank = 7" : "list.count > 0")}.")
            : Bool ?? (Number is { } n ? n != 0
            : Text?.ToLowerInvariant() switch
            {
                "true" or "yes" => true,
                "false" or "no" or "" => false,
                _ => throw new ExpressionException($"\"{ToString()}\" is not yes/no."),
            });

    /// <summary>
    /// The value as text: what VariableValues.Parse accepts and what players read. A choice is its option's
    /// name ("Spades"), never its stored id: ids only mean something inside their own variable (Spades is option 4
    /// of a card's suit but option 2 of a game's Lead Suit), names mean the same everywhere.
    /// </summary>
    public override string ToString() =>
        Kind == ValueKind.Card ? NameOf(Card)
        : Kind == ValueKind.List && Number == null ? string.Join(", ", Items!.Select(i => i.ToString()))
        : Number is { } n ? Math.Round(n).ToString(CultureInfo.InvariantCulture)
        : Bool is { } b ? (b ? "true" : "false")
        : Def is { Type: VariableTypeEnum.Enum } choice && Text != null
            ? VariableLookup.Of(choice).IndexOf(Text) is >= 0 and var at ? choice.Options[at].Name : Text
            : Text ?? "";

    private static string NameOf(Card? card)
    {
        if (card != null) Running.SecretWatch.Now?.Card(card);
        return card?.Name ?? "";
    }

    /// <summary>
    /// The value as text for storing into a variable: a number variable takes the value's number (so this.Rank gives
    /// Strength 11 for a Jack), every other type its text.
    /// </summary>
    public string ForVariable(VariableDefinition target) =>
        target.Type == VariableTypeEnum.Number
            ? Math.Round(AsNumber()).ToString(CultureInfo.InvariantCulture)
            : ToString();
}

/// <summary>
/// A small formula language shared by rule values, conditions and button availability.
/// <list type="bullet">
/// <item>Values: numbers, yes/no (true/false), names ("Big Blind" in quotes if it has spaces).</item>
/// <item>Names with what they belong to (v0.50): game.Round, me.Score, owner.Score, North.Score, game.Turn.Score
/// (a Player variable's player), this.Points (the card being worked out), cell(17).top.Points (the top card at
/// cell 17), row.Hand (the row a part for each row is at), tables.Seats (a table's rows).</item>
/// <item>A name after a list is read from every item: game.players.Score, tables.Seats.Hand.</item>
/// <item>Operators: + - * /, = &lt;&gt; &lt; &gt; &lt;= &gt;=, and, or, not, parentheses.</item>
/// <item>Functions: max, min, sum, avg, count (max(game.players.Score)), cards(position, ...),
/// total(c =&gt; c.Points, cells...) (added up over every card at those cells),
/// adds(c =&gt; c.Value, number, cells...) (can some of those cards add up to the number: capture games).</item>
/// </list>
/// </summary>
public static partial class Expression
{
    /// <summary>The functions every game has (max, total, if...): a game's own function can't take one of these names.</summary>
    public static IReadOnlyList<string> BuiltInFunctions => Call.Known;

    /// <summary>The words every list has after its dot (count, first, where...): what the engine works out.</summary>
    public static IReadOnlySet<string> ListWordNames => Member.ListOwn;

    /// <summary>Whether a rule value should be read as a formula rather than a plain value.</summary>
    public static bool LooksLikeFormula(string? text) => text != null && Remembered(LooksLike, text, LooksLikeOne);

    /// <summary>
    /// v0.58: what is only a matter of a text's own words, decided once for each text: rules ask it of the same few
    /// hundred settings after every action.
    /// </summary>
    private static bool Remembered(System.Collections.Concurrent.ConcurrentDictionary<string, bool> known, string text, Func<string, bool> decide)
    {
        if (known.TryGetValue(text, out var answer)) return answer;
        answer = decide(text);
        if (known.Count < 20_000) known.TryAdd(text, answer);
        return answer;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> LooksLike = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> PerCard = new();

    private static bool LooksLikeOne(string text) =>
        (text.Contains('[') || text.Contains('(') ||
                         text.IndexOfAny(new[] { '+', '*', '/', '<', '>', '=' }) >= 0 ||
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"\S\s*-\s*\S") ||
                         // v0.50: a name reached with a dot (game.Round, me.Score, "Seat 1".Score)
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"[\p{L}\p{N}_)""']\s*\.\s*[\p{L}_]") ||
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(and|or|not|me|this|here|owner)\b",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                         // v0.51: what started the rule, on its own (moved.first is a dot name above); not inside a
                         // text such as "Score changed", where they are plain English
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"^\s*(moved|changed)\s*$",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    /// <summary>
    /// Checks a formula's syntax and returns the variable names it refers to (throws ExpressionException
    /// on a syntax error). Used to check games without running them.
    /// </summary>
    /// <param name="functions">The game's own functions by name (null: none, only the built-in ones are known).</param>
    /// <param name="locals">Names the formula may read as they are: a function's inputs and names.</param>
    public static List<string> Check(string text, IReadOnlyList<string>? knownNames = null,
        IReadOnlyCollection<string>? functions = null, IEnumerable<string>? locals = null)
    {
        text = QuoteKnownNames(text, knownNames);
        var parser = new Parser(Tokenize(text), text, locals, functions ?? Array.Empty<string>());
        var root = parser.ParseExpression();
        parser.ExpectEnd();
        var names = new List<string>();
        Collect(root);
        return names;

        // Every game.Name in the order written (v0.50: the game's own variables; what comes after another value's dot
        // is told by its type, see TypeProblems)
        void Collect(Node node)
        {
            if (node is Reference reference) names.Add(reference.Name);
            foreach (var part in node.Parts) Collect(part);
        }
    }

    /// <summary>Whether a formula mentions "here" (outside quotes), so it must be worked out for each cell.</summary>
    public static bool UsesHere(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        System.Text.RegularExpressions.Regex.IsMatch(
            System.Text.RegularExpressions.Regex.Replace(text, "\"[^\"]*\"", ""), @"\bhere\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Whether a move permission's condition must be worked out for each cell and card it covers: it mentions
    /// "here", or asks adds(), which in a take-from permission is about the card being taken.
    /// </summary>
    public static bool DecidedPerCard(string? text) => Remembered(PerCard, text ?? "", DecidedPerCardOne);

    private static bool DecidedPerCardOne(string text) =>
        UsesHere(text) || System.Text.RegularExpressions.Regex.IsMatch(
            System.Text.RegularExpressions.Regex.Replace(text, "\"[^\"]*\"", ""), @"\badds\s*\(|\bthis\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static ExprValue Evaluate(string text, ExpressionContext context)
    {
        var node = Parsed(text, context.Room.FormulaNames);
        if (!EnterRun()) return node.Evaluate(context);
        try
        {
            return node.Evaluate(context);
        }
        finally
        {
            LeaveRun();
        }
    }

    /// <summary>
    /// A formula where a list goes (a rule's cells, a function's cells): a table's column gives every row's value
    /// (row.Hand), anything else its one value.
    /// </summary>
    public static List<ExprValue> EvaluateMany(string text, ExpressionContext context)
    {
        var node = Parsed(text, context.Room.FormulaNames);
        if (!EnterRun()) return Spread(node, context).ToList();
        try
        {
            return Spread(node, context).ToList();
        }
        finally
        {
            LeaveRun();
        }
    }

    /// <summary>
    /// A part where a list goes: a list gives its items (me.Hand, tables.Seats.Spot), anything else its one value. A
    /// Cards variable stays one value: the number that stands for it where a cell goes.
    /// </summary>
    private static IEnumerable<ExprValue> Spread(Node node, ExpressionContext context)
    {
        var value = node.Evaluate(context);
        return value is { Kind: ValueKind.List, Number: null } ? value.Items! : new[] { value };
    }

    // Parsed formulas, per list of known names (a game's; a new list when a game is loaded, and the old list's
    // formulas go with it). A parsed formula keeps no state, so rooms and threads share it. Bots and the board
    // work out the same formulas over and over (a pick's condition for every card), so each is parsed once.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,
        System.Collections.Concurrent.ConcurrentDictionary<string, Node>> ParsedByNames = new();

    private static readonly object NoNames = new();

    /// <summary>
    /// v0.54: the formula mixes and and or at one level without brackets ("A and B or C" reads as (A and B) or C).
    /// False for a formula that doesn't parse (the checker says that apart).
    /// </summary>
    public static bool MixesAndOr(string text, IReadOnlyList<string>? knownNames = null) => MixedOrs(text, knownNames).Count > 0;

    /// <summary>v0.54: where the or words of <see cref="MixesAndOr"/> are in the text as written (start, end); empty: none.</summary>
    public static List<(int Start, int End)> MixedOrs(string text, IReadOnlyList<string>? knownNames = null)
    {
        List<int> mixed;
        try
        {
            var quoted = QuoteKnownNames(text, knownNames);
            var parser = new Parser(Tokenize(quoted), quoted);
            parser.ParseExpression();
            mixed = parser.MixedOrs;
        }
        catch (ExpressionException)
        {
            return new();
        }

        if (mixed.Count == 0) return new();
        // The or words as written: outside quotes, not part of a longer name (quoting names adds no or)
        var blanked = System.Text.RegularExpressions.Regex.Replace(text, "\"[^\"]*\"", m => new string(' ', m.Length));
        var words = System.Text.RegularExpressions.Regex.Matches(blanked, @"(?<![\p{L}\p{N}_.])or(?![\p{L}\p{N}_])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase).Select(m => (m.Index, m.Index + m.Length)).ToList();
        return mixed.Where(i => i < words.Count).Select(i => words[i]).ToList();
    }

    private static Node Parsed(string text, IReadOnlyList<string>? names)
    {
        var cache = ParsedByNames.GetValue(names ?? NoNames, _ => new());
        if (cache.TryGetValue(text, out var node)) return node;
        var quoted = QuoteKnownNames(text, names);
        var parser = new Parser(Tokenize(quoted), quoted);
        node = parser.ParseExpression();
        parser.ExpectEnd(); // a formula that doesn't parse throws every time and is never kept
        if (cache.Count < 20000) cache[text] = node;
        return node;
    }

    /// <summary>
    /// The multi-word names a game's formulas may use without quotes: player roles, team names and choice
    /// options ("Seat 1", "Team Gold", "Round over"). Longest first, so "Seat 10" wins over "Seat 1".
    /// </summary>
    public static List<string> MultiWordNames(IEnumerable<Player> players, IEnumerable<Team> teams,
        IEnumerable<VariableDefinition> variables) =>
        players.Select(p => p.Role)
            .Concat(teams.Select(t => t.Name))
            .Concat(variables.Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options.Select(o => o.Name)))
            .Where(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Contains(' '))
            .Select(n => n.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(n => n.Length)
            .ToList();

    /// <summary>
    /// Puts quotes around known multi-word names written without them, so game.Phase = Round over reads as
    /// game.Phase = "Round over", and Seat 1.Score as "Seat 1".Score. Text already in quotes is left alone, and a
    /// name only matches whole words.
    /// </summary>
    public static string QuoteKnownNames(string text, IReadOnlyList<string>? names) => QuoteKnownNames(text, names, null);

    /// <param name="added">Filled with the places in the result where a quote was put in (for mapping back).</param>
    private static string QuoteKnownNames(string text, IReadOnlyList<string>? names, List<int>? added)
    {
        if (names == null || names.Count == 0 || string.IsNullOrEmpty(text)) return text;
        var result = new StringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            // Copy quoted text as it is
            if (c is '"' or '\'')
            {
                var close = text.IndexOf(c, i + 1);
                var end = close < 0 ? text.Length : close + 1;
                result.Append(text, i, end - i);
                i = end;
                continue;
            }

            var startsWord = !char.IsLetterOrDigit(c) || i == 0 || !char.IsLetterOrDigit(text[i - 1]);
            var match = startsWord && char.IsLetterOrDigit(c)
                ? names.FirstOrDefault(n => i + n.Length <= text.Length &&
                                            string.Compare(text, i, n, 0, n.Length, StringComparison.OrdinalIgnoreCase) == 0 &&
                                            (i + n.Length == text.Length || !char.IsLetterOrDigit(text[i + n.Length])))
                : null;
            if (match != null)
            {
                added?.Add(result.Length);
                result.Append('"').Append(text, i, match.Length);
                added?.Add(result.Length);
                result.Append('"');
                i += match.Length;
                continue;
            }

            result.Append(c);
            i++;
        }

        return result.ToString();
    }

    /// <summary>
    /// A rule value for a variable: a formula when it looks like one, else a plain value. Returns the
    /// canonical stored value, or throws ArgumentException.
    /// </summary>
    public static string ValueFor(VariableDefinition def, string? text, ExpressionContext context)
    {
        if (!LooksLikeFormula(text))
            return VariableValues.Parse(def, text, context.Room.Players);
        try
        {
            return VariableValues.Parse(def, Evaluate(text!, context).ForVariable(def), context.Room.Players);
        }
        catch (ExpressionException e)
        {
            // Not a formula after all (e.g. a name with a hyphen)? Then it must be a plain value.
            try
            {
                return VariableValues.Parse(def, text, context.Room.Players);
            }
            catch (ArgumentException)
            {
                // A problem from a nested card variable already names its formula: don't repeat the prefix.
                throw new ArgumentException(e.Message.StartsWith("Formula \"") ? e.Message : $"Formula \"{text}\": {e.Message}");
            }
        }
    }

    // ---------------------------------------------------------------- tokens

    private enum TokenKind
    {
        Number,
        Text,
        Word,
        Operator,
        LParen,
        RParen,
        Comma,

        /// <summary>The dot before what is asked of a value: card.rank, me.Hand.count.</summary>
        Dot,

        /// <summary>=&gt; after the name of each item: where(c =&gt; c.rank &gt; 5).</summary>
        Arrow,
    }

    /// <summary>Start and End: where the token stands in the text (End is one past its last character).</summary>
    private record Token(TokenKind Kind, string Text, int Start = 0, int End = 0);

    /// <summary>What a formula written with [ ] is told (v0.50: brackets are gone, a name is reached with a dot).</summary>
    public const string Brackets =
        "Formulas have no [ ] since v0.50: reach a name with a dot, e.g. game.Round, me.Score, North.Score, this.Rank, " +
        "cell(17).top.Points, row.Hand, and an item of a list with .at(0).";

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (char.IsDigit(c) || (c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))
            {
                var start = i;
                while (i < text.Length && (char.IsDigit(text[i]) ||
                                           (text[i] == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))) i++;
                tokens.Add(new(TokenKind.Number, text[start..i], start, i));
            }
            else if (c is '[' or ']')
            {
                throw new ExpressionException(Brackets);
            }
            else if (c == '"' || c == '\'')
            {
                var end = text.IndexOf(c, i + 1);
                if (end < 0) throw new ExpressionException("A quoted name is missing its closing quote.");
                tokens.Add(new(TokenKind.Text, text[(i + 1)..end], i, end + 1));
                i = end + 1;
            }
            else if (c == '#' && i + 7 <= text.Length && Appearance.Colors.Is(text[i..(i + 7)]) && (i + 7 == text.Length || !char.IsLetterOrDigit(text[i + 7])))
            {
                tokens.Add(new(TokenKind.Text, text[i..(i + 7)], i, i + 7)); // v0.57: a color needs no quotes
                i += 7;
            }
            else if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                tokens.Add(new(TokenKind.Word, text[start..i], start, i));
            }
            else if (c == '(')
            {
                tokens.Add(new(TokenKind.LParen, "(", i, i + 1));
                i++;
            }
            else if (c == ')')
            {
                tokens.Add(new(TokenKind.RParen, ")", i, i + 1));
                i++;
            }
            else if (c == ',')
            {
                tokens.Add(new(TokenKind.Comma, ",", i, i + 1));
                i++;
            }
            else if (c == '.')
            {
                tokens.Add(new(TokenKind.Dot, ".", i, i + 1));
                i++;
            }
            else
            {
                var two = i + 1 < text.Length ? text.Substring(i, 2) : "";
                if (two == "=>")
                {
                    tokens.Add(new(TokenKind.Arrow, two, i, i + 2));
                    i += 2;
                }
                else if (two is "<=" or ">=" or "<>" or "!=" or "==")
                {
                    tokens.Add(new(TokenKind.Operator, two == "!=" ? "<>" : two == "==" ? "=" : two, i, i + 2));
                    i += 2;
                }
                else if ("+-*/=<>".Contains(c))
                {
                    tokens.Add(new(TokenKind.Operator, c.ToString(), i, i + 1));
                    i++;
                }
                else
                {
                    throw new ExpressionException($"Unexpected character '{c}'.");
                }
            }
        }

        return tokens;
    }

    // ---------------------------------------------------------------- parser

    private class Parser
    {
        private readonly List<Token> _tokens;
        private readonly string _source;
        private int _pos;

        // Names read as they are, innermost last: a function's inputs and names, the item of where(c => ...)
        private readonly List<string> _locals = new();

        // The game's own functions (null: not known here, any name may be one and is looked up when worked out)
        private readonly IReadOnlyCollection<string>? _functions;

        public Parser(List<Token> tokens, string source, IEnumerable<string>? locals = null,
            IReadOnlyCollection<string>? functions = null)
        {
            _tokens = tokens;
            _source = source;
            if (locals != null) _locals.AddRange(locals);
            _functions = functions;
        }

        private Token? Peek => _pos < _tokens.Count ? _tokens[_pos] : null;

        private bool IsWord(string word) =>
            Peek is { Kind: TokenKind.Word } t && string.Equals(t.Text, word, StringComparison.OrdinalIgnoreCase);

        private bool IsOp(params string[] ops) => Peek is { Kind: TokenKind.Operator } t && ops.Contains(t.Text);

        public void ExpectEnd()
        {
            if (Peek != null) throw new ExpressionException($"Unexpected \"{Peek.Text}\" in \"{_source}\".");
        }

        /// <summary>
        /// How deep a formula may go (v0.54): brackets inside each other while it is read, parts inside each other in what
        /// was read (a + a + a is one inside the next). Without a limit one long enough ends the whole server, because a
        /// full stack can't be caught. The deepest real game has 12 brackets.
        /// </summary>
        private const int MostNested = 100, MostParts = 1000;

        private int _nested;

        private Node Nested(Func<Node> read)
        {
            if (++_nested > MostNested) throw new ExpressionException($"This formula has more than {MostNested} parts inside each other: write it simpler.");
            var node = read();
            _nested--;
            return node;
        }

        /// <summary>A part made of parts that were read before it.</summary>
        private static T Made<T>(T node) where T : Node
        {
            node.Height = 1 + node.Parts.Select(p => p.Height).DefaultIfEmpty(0).Max();
            if (node.Height > MostParts) throw new ExpressionException($"This formula is too long (more than {MostParts} parts in a row): split it over variables or a function.");
            return node;
        }

        public Node ParseExpression() => Nested(ParseOr);

        /// <summary>
        /// v0.54: the or words (counted from 0 in the order written) at a level where and and or meet without
        /// brackets (A and B or C). Empty: none.
        /// </summary>
        public List<int> MixedOrs { get; } = new();

        private Node ParseOr()
        {
            var left = ParseAnd(out var ands);
            var ors = new List<int>();
            while (IsWord("or"))
            {
                ors.Add(_tokens.Take(_pos).Count(t => t.Kind == TokenKind.Word && string.Equals(t.Text, "or", StringComparison.OrdinalIgnoreCase)));
                _pos++;
                left = Made(new Logic("or", left, ParseAnd(out var more)));
                ands |= more;
            }

            if (ors.Count > 0 && ands) MixedOrs.AddRange(ors);
            return left;
        }

        private Node ParseAnd(out bool joined)
        {
            joined = false;
            var left = ParseNot();
            while (IsWord("and"))
            {
                _pos++;
                joined = true;
                left = Made(new Logic("and", left, ParseNot()));
            }

            return left;
        }

        private Node ParseNot()
        {
            if (IsWord("not"))
            {
                _pos++;
                return Made(new Not(Nested(ParseNot)));
            }

            return ParseComparison();
        }

        private Node ParseComparison()
        {
            var left = ParseAdditive();
            if (IsOp("=", "<>", "<", ">", "<=", ">="))
            {
                var op = _tokens[_pos++].Text;
                return Made(new Comparison(op, left, ParseAdditive()));
            }

            return left;
        }

        private Node ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (IsOp("+", "-"))
            {
                var op = _tokens[_pos++].Text;
                left = Made(new Arithmetic(op, left, ParseMultiplicative()));
            }

            return left;
        }

        private Node ParseMultiplicative()
        {
            var left = ParseUnary();
            while (IsOp("*", "/"))
            {
                var op = _tokens[_pos++].Text;
                left = Made(new Arithmetic(op, left, ParseUnary()));
            }

            return left;
        }

        private Node ParseUnary()
        {
            if (IsOp("-"))
            {
                _pos++;
                return Made(new Arithmetic("-", new Literal(ExprValue.Of(0)), Nested(ParseUnary)));
            }

            return ParsePostfix(ParsePrimary());
        }

        /// <summary>What comes right after a value (v0.47): .name and .name(...).</summary>
        private Node ParsePostfix(Node node)
        {
            while (Peek?.Kind == TokenKind.Dot)
            {
                _pos++;
                var name = DotName("card.rank or me.Hand.count");
                var called = Peek?.Kind == TokenKind.LParen;
                var args = called ? ParseArguments(name.Text) : new List<Node>();
                if (called && name.Text.Trim().ToLowerInvariant() is "find" or "where" && ByColumns(args) is { } each) args = new List<Node> { each };
                node = Made(new Member(node, name.Text.Trim(), args) { Source = name });
            }

            return node;
        }

        /// <summary>
        /// v0.52 (n-table-find): find(Player = me, Lane = 2) and where(Player = me) name the item's own values (a
        /// table's columns, a card's or a player's variables): each "Name = value" means it.Name = value, all of
        /// them together. Read as find(it => it.Player = me and it.Lane = 2), so the rest of the engine sees one
        /// lambda. Null when the arguments are not all "Name = value".
        /// </summary>
        private static Node? ByColumns(List<Node> args)
        {
            if (args.Count == 0 || !args.All(a => a is Comparison { Op: "=", Left: Literal { Word: not null } })) return null;
            const string item = "·item"; // a name nobody can write, so it never hides one of the formula's own
            Node? body = null;
            foreach (var comparison in args.Cast<Comparison>())
            {
                var column = ((Literal)comparison.Left).Word!;
                var test = Made(new Comparison("=", Made(new Member(new LocalRef(item), column.Text.Trim(), new List<Node>()) { Source = column }), comparison.Right));
                body = body == null ? test : Made(new Logic("and", body, test));
            }

            return Made(new Lambda(item, body!));
        }

        /// <summary>The name after a dot.</summary>
        private Token DotName(string example)
        {
            if (Peek is not { Kind: TokenKind.Word } name)
                throw new ExpressionException($"A dot is followed by a name, e.g. {example}, in \"{_source}\".");
            _pos++;
            return name;
        }

        /// <summary>game.Round, tables.Seats: the dot and the name a word of the language must have after it.</summary>
        private Token After(Token word, string example)
        {
            if (Peek?.Kind != TokenKind.Dot)
                throw new ExpressionException($"\"{word.Text}\" is followed by a dot and a name, e.g. {example}, in \"{_source}\".");
            _pos++;
            return DotName(example);
        }

        private Node ParsePrimary()
        {
            var token = Peek ?? throw new ExpressionException($"\"{_source}\" ends too early.");
            _pos++;
            switch (token.Kind)
            {
                case TokenKind.Number:
                    return new Literal(ExprValue.Of(double.Parse(token.Text, CultureInfo.InvariantCulture))) { Source = token };
                case TokenKind.Text:
                    return new Literal(ExprValue.OfText(token.Text)) { Quoted = token };
                case TokenKind.LParen:
                    var inner = ParseExpression();
                    if (Peek?.Kind != TokenKind.RParen) throw new ExpressionException("A ( is missing its ).");
                    _pos++;
                    return inner;
                case TokenKind.Word:
                    if (Peek?.Kind == TokenKind.LParen) return ParseCall(token.Text);
                    if (_locals.FindLast(l => string.Equals(l, token.Text, StringComparison.OrdinalIgnoreCase)) is { } local)
                        return new LocalRef(local);
                    switch (token.Text.ToLowerInvariant())
                    {
                        case "game":
                        {
                            // v0.50: game.Round (a game variable), game.players, game.teams
                            var name = After(token, "game.Round or game.players");
                            return name.Text.ToLowerInvariant() switch
                            {
                                "players" => new Everyone(players: true),
                                "teams" => new Everyone(players: false),
                                _ => Reference.OfGame(name.Text, name),
                            };
                        }
                        case "tables":
                            return new TableRows(After(token, "tables.Seats.Hand"));
                        case "row":
                            return new RowNode();
                        case "owner":
                            return new OwnerNode();
                        case "moved":
                            return new MovedNode();
                        case "changed":
                            return new ChangedNode();
                    }

                    return token.Text.ToLowerInvariant() switch
                    {
                        "true" or "yes" => new Literal(ExprValue.Of(true)),
                        "false" or "no" => new Literal(ExprValue.Of(false)),
                        "me" => new Me(),
                        "here" => new Here(),
                        "this" => new This(),
                        _ => new Literal(ExprValue.OfText(token.Text)) { Word = token },
                    };
                default:
                    throw new ExpressionException($"Unexpected \"{token.Text}\" in \"{_source}\".");
            }
        }

        /// <summary>The values between ( and ); one may name each item of a list: c =&gt; c.rank &gt; 5.</summary>
        private List<Node> ParseArguments(string name)
        {
            _pos++; // (
            var args = new List<Node>();
            if (Peek?.Kind != TokenKind.RParen)
            {
                args.Add(ParseArgument());
                while (Peek?.Kind == TokenKind.Comma)
                {
                    _pos++;
                    args.Add(ParseArgument());
                }
            }

            if (Peek?.Kind != TokenKind.RParen) throw new ExpressionException($"{name}( is missing its ).");
            _pos++;
            return args;
        }

        private Node ParseArgument()
        {
            // v0.61: here.path(up, until c => c.count > 0)
            if (Peek is { Kind: TokenKind.Word } word && word.Text.ToLowerInvariant() is "until" or "while" && _pos + 2 < _tokens.Count &&
                _tokens[_pos + 1].Kind == TokenKind.Word && _tokens[_pos + 2].Kind == TokenKind.Arrow)
            {
                _pos++;
                return Made(new Stop(string.Equals(word.Text, "until", StringComparison.OrdinalIgnoreCase), (Lambda)ParseArgument()));
            }

            if (Peek is not { Kind: TokenKind.Word } item || _pos + 1 >= _tokens.Count || _tokens[_pos + 1].Kind != TokenKind.Arrow)
                return ParseExpression();
            _pos += 2;
            _locals.Add(item.Text);
            try
            {
                return Made(new Lambda(item.Text, ParseExpression()));
            }
            finally
            {
                _locals.RemoveAt(_locals.Count - 1);
            }
        }

        private Node ParseCall(string name)
        {
            var args = ParseArguments(name);
            // Said when the formula is read, so the checker catches it and not the first game that gets there
            var known = name.ToLowerInvariant();
            if (!Call.Known.Contains(known))
            {
                // One of the game's own functions (v0.47); where they are not known here, it is looked up when worked out
                if (_functions == null || _functions.Contains(name, StringComparer.OrdinalIgnoreCase)) return Made(new OwnCall(name, args));
                throw new ExpressionException(UnknownFunction(name, _functions));
            }

            if (known is "players" or "teams" && args.Count != 0)
                throw new ExpressionException($"{known}() takes nothing: it is how many {(known == "players" ? "players" : "sides")} play, e.g. 100 / {known}().");
            return Made(new Call(known, args));
        }
    }

    // ---------------------------------------------------------------- nodes

    private abstract class Node
    {
        public abstract ExprValue Evaluate(ExpressionContext context);

        /// <summary>How many parts lie inside each other below this one (0: a value by itself).</summary>
        public int Height { get; set; }

        /// <summary>The parts this one is made of, for code that reads a formula without working it out.</summary>
        public virtual IReadOnlyList<Node> Parts => Array.Empty<Node>();

        /// <summary>
        /// The type this part gives, as far as it can be told without playing (v0.47), noting what can't work
        /// (a wrong name after a dot, a wrong value for a function). See Expression.Types.cs.
        /// </summary>
        public virtual FormulaType Infer(TypeEnv env)
        {
            foreach (var part in Parts) part.Infer(env);
            return FormulaType.Unknown;
        }
    }

    private class Literal : Node
    {
        private readonly ExprValue _value;
        public Literal(ExprValue value) => _value = value;

        /// <summary>The number as written, when it was written as one (null: a word, a quoted text, a worked-in 0).</summary>
        public Token? Source { get; init; }

        /// <summary>The word as written, when it was a plain word (North, Hearts).</summary>
        public Token? Word { get; init; }

        /// <summary>The text as written, quotes included, when it was quoted ("Seat 1").</summary>
        public Token? Quoted { get; init; }

        public ExprValue Value => _value;
        public override ExprValue Evaluate(ExpressionContext context) => _value;

        public override FormulaType Infer(TypeEnv env) =>
            _value.Number != null ? FormulaType.Number : _value.Bool != null ? FormulaType.YesNo : FormulaType.Unknown;
    }

    /// <summary>"me": the player who acted or is looking, as a player value.</summary>
    private class Me : Node
    {
        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Me is { } me
                ? ExprValue.OfPlayer(me)
                : throw new ExpressionException("\"me\" has no meaning here (nobody acted).");

        public override FormulaType Infer(TypeEnv env) => FormulaType.Player;
    }

    /// <summary>
    /// "this" (v0.47): the card the formula is about, as a card: the card being picked, taken or turned (a pick's or a
    /// permission's condition, Which Cards), the card a card variable is worked out for, or each card in total().
    /// this.Rank read it as a value; "this" gives the card itself, so it can be handed to a function: isPlus(this).
    /// </summary>
    private class This : Node
    {
        public override ExprValue Evaluate(ExpressionContext context) =>
            (context.Taking ?? context.Card) is { } card
                ? ExprValue.OfCard(card)
                // a pick of a cell: the card on top there (none on an empty cell, as .top says), as a permission has it
                : context is { InFunction: false, Picking: true, Cell: { } cell }
                ? ExprValue.OfCard(context.State.Grid.FirstOrDefault(g => g.Id == cell)?.Cards.FirstOrDefault())
                : throw new ExpressionException(context.InFunction
                    ? "\"this\" has no meaning inside a function: give the function the card as an input."
                    : "\"this\" is the card a condition is about (a pick, a permission, Which Cards, a card variable); here there is none.");

        public override FormulaType Infer(TypeEnv env)
        {
            if (env.InFunction) env.Problems.Add("\"this\" has no meaning inside a function: give the function the card as an input.");
            return FormulaType.Card;
        }
    }

    /// <summary>"here": in a move permission's condition, the number of the cell being decided.</summary>
    private class Here : Node
    {
        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Cell is { } cell
                ? ExprValue.OfCell(cell)
                : throw new ExpressionException(context.InFunction
                    ? "\"here\" has no meaning inside a function: give the function the cell as an input."
                    : "\"here\" only has a meaning in a move permission's condition (the cell being checked).");

        public override FormulaType Infer(TypeEnv env)
        {
            if (env.InFunction) env.Problems.Add("\"here\" has no meaning inside a function: give the function the cell as an input.");
            return FormulaType.Cell;
        }
    }

    private class Logic : Node
    {
        private readonly string _op;
        private readonly Node _left, _right;

        public Logic(string op, Node left, Node right) => (_op, _left, _right) = (op, left, right);
        public override IReadOnlyList<Node> Parts => new[] { _left, _right };

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var left = _left.Evaluate(context).AsBool();
            if (_op == "and" && !left) return ExprValue.Of(false);
            if (_op == "or" && left) return ExprValue.Of(true);
            return ExprValue.Of(_right.Evaluate(context).AsBool());
        }

        public override FormulaType Infer(TypeEnv env)
        {
            env.NeedsYesNo(_left, _op);
            env.NeedsYesNo(_right, _op);
            return FormulaType.YesNo;
        }
    }

    private class Not : Node
    {
        private readonly Node _inner;
        public Not(Node inner) => _inner = inner;
        public override IReadOnlyList<Node> Parts => new[] { _inner };
        public override ExprValue Evaluate(ExpressionContext context) => ExprValue.Of(!_inner.Evaluate(context).AsBool());

        public override FormulaType Infer(TypeEnv env)
        {
            env.NeedsYesNo(_inner, "not");
            return FormulaType.YesNo;
        }
    }

    private class Arithmetic : Node
    {
        private readonly string _op;
        private readonly Node _left, _right;

        public Arithmetic(string op, Node left, Node right) => (_op, _left, _right) = (op, left, right);
        public override IReadOnlyList<Node> Parts => new[] { _left, _right };

        /// <summary>A number written with a minus in front (-3): the parser reads it as 0 - 3.</summary>
        public bool IsNegativeNumber => _op == "-" && _left is Literal { Source: null } && _right is Literal { Source: not null };

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var a = _left.Evaluate(context).AsNumber();
            var b = _right.Evaluate(context).AsNumber();
            return ExprValue.Of(_op switch
            {
                "+" => a + b,
                "-" => a - b,
                "*" => a * b,
                _ => b == 0 ? throw new ExpressionException("Division by zero.") : Math.Floor(a / b),
            });
        }

        public override FormulaType Infer(TypeEnv env)
        {
            env.NeedsNumber(_left, _op);
            env.NeedsNumber(_right, _op);
            return FormulaType.Number;
        }
    }

    private class Comparison : Node
    {
        private readonly string _op;
        private readonly Node _left, _right;

        public Comparison(string op, Node left, Node right) => (_op, _left, _right) = (op, left, right);
        public override IReadOnlyList<Node> Parts => new[] { _left, _right };
        public string Op => _op;
        public Node Left => _left;
        public Node Right => _right;

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var a = _left.Evaluate(context);
            var b = _right.Evaluate(context);
            if (OnlyTyped(a) || OnlyTyped(b))
            {
                foreach (var side in new[] { a, b })
                    if (side.Kind == ValueKind.Timer) side.AsNumber(); // v0.60: (says what to ask of it)
                if (_op is not ("=" or "<>"))
                    throw new ExpressionException($"{_op} compares numbers: say what of the {(a.Kind == ValueKind.List || b.Kind == ValueKind.List ? "list, e.g. list.count" : "card, e.g. card.rank")}.");
                return ExprValue.Of(Same(a, b, context) == (_op == "="));
            }

            var (order, same) = Order(a, b, context);
            return ExprValue.Of(_op switch
            {
                "=" => same,
                "<>" => !same,
                "<" => order < 0,
                ">" => order > 0,
                "<=" => order <= 0,
                _ => order >= 0,
            });
        }

        /// <summary>
        /// Compares by the variable's type when one side is a typed variable value. Order is for &lt; and &gt;;
        /// "same" is for = (two choices that share a number are level but not the same).
        /// </summary>
        public override FormulaType Infer(TypeEnv env)
        {
            var (a, b) = (_left.Infer(env), _right.Infer(env));
            foreach (var (one, other, node) in new[] { (a, b, _left), (b, a, _right) })
            {
                if (one.Kind == FormulaKind.Card && other.Kind is not (FormulaKind.Card or FormulaKind.Unknown))
                    env.Problems.Add($"\"{_op}\" compares a card with {other.Words}: say what of the card, e.g. card.rank.");
                else if (one.Kind == FormulaKind.Timer)
                    env.Problems.Add($"\"{_op}\" compares a timer: say what of it, e.g. game.Turn_Clock.left < 10.");
                else if (one.Kind == FormulaKind.List && node is not Reference && other.Kind is not (FormulaKind.List or FormulaKind.Unknown))
                    env.Problems.Add($"\"{_op}\" compares {one.Words} with {other.Words}: ask something of the list, e.g. list.count or list.has(...).");
            }

            return FormulaType.YesNo;
        }

        internal static (int? Order, bool Same) Order(ExprValue a, ExprValue b, ExpressionContext context)
        {
            var def = a.Def?.Type is VariableTypeEnum.Enum or VariableTypeEnum.Player or VariableTypeEnum.PlayerList
                ? a.Def
                : b.Def?.Type is VariableTypeEnum.Enum or VariableTypeEnum.Player or VariableTypeEnum.PlayerList
                    ? b.Def
                    : null;
            // A numbered choice against a number is compared as numbers: this.Rank >= 10 is true for a Jack that
            // counts 10, and this.Rank = 14 finds the Ace of a game where Ace is 14. The number may be written
            // out, worked out or held by a number variable (this.Rank = game.Card_Played).
            var plain = ReferenceEquals(def, a.Def) ? b : a;
            if (def is { Type: VariableTypeEnum.Enum } && def.Options.Any(o => o.Number != null) &&
                plain is { Number: not null, Def: null or { Type: VariableTypeEnum.Number } })
            {
                var byNumber = a.AsNumber().CompareTo(b.AsNumber());
                return (byNumber, byNumber == 0);
            }

            // v0.54: a choice against nothing (the rank of an empty pile's top card): nothing is no choice, so it is the
            // same as none of them and counts 0, as beside a number. It was read as the first choice: an Ace had
            // the rank of an empty pile, and a 1 was not above one.
            if (def is { Type: VariableTypeEnum.Enum } && (a.IsNothing || b.IsNothing))
                return a.IsNothing && b.IsNothing ? (0, true) : (a.AsNumber().CompareTo(b.AsNumber()), false);

            // v0.61: no cell (past the edge of the board) is no cell of the board
            if (a is { Kind: ValueKind.Cell, IsNothing: true } || b is { Kind: ValueKind.Cell, IsNothing: true })
                return (null, a.IsNothing && b.IsNothing);

            if (def != null)
            {
                try
                {
                    var left = Stored(a) ?? VariableValues.Parse(def, a.ToString(), context.Room.Players);
                    var right = Stored(b) ?? VariableValues.Parse(def, b.ToString(), context.Room.Players);
                    return (VariableValues.Compare(def, left, right), VariableValues.Same(def, left, right));
                }
                catch (ArgumentException) when (ReferenceEquals(def, ExprValue.PlayerDef))
                {
                    // "me" or a player worked out, against something that names no player: compared as written
                }
                catch (ArgumentException e)
                {
                    throw new ExpressionException(e.Message);
                }
            }

            // v0.58: a choice of this very variable is stored as its id already (rank against rank)
            string? Stored(ExprValue value) =>
                def.Type == VariableTypeEnum.Enum && ReferenceEquals(value.Def, def) && value is { Text: { } id, IsNothing: false } &&
                VariableLookup.Of(def).IndexOf(id) >= 0
                    ? id
                    : null;

            int? order;
            if (a.Bool != null || b.Bool != null) order = a.AsBool() == b.AsBool() ? 0 : null;
            else if (a.Number != null || b.Number != null) order = a.AsNumber().CompareTo(b.AsNumber());
            else order = string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase) ? 0 : null;
            return (order, order == 0);
        }
    }

    /// <summary>
    /// A variable read by its name: game.Round (a game variable, v0.50), or one owner's variable the engine asks for
    /// (me.Score is the variable Score of the player me is).
    /// </summary>
    private class Reference : Node
    {
        public string Name { get; private init; } = "";

        /// <summary>The owner the engine asks for: a player's id, a player's or a team's name (null: game.Name).</summary>
        public string? Owner { get; private init; }

        /// <summary>The name as written after game. (null: made by the engine, not written).</summary>
        public Token? Source { get; private init; }

        /// <summary>game.Name as written.</summary>
        public static Reference OfGame(string name, Token source) => new() { Name = name.Trim(), Source = source };

        /// <summary>A reference the engine makes: a variable of one owner (player.Score).</summary>
        public static Reference Of(string name, string? owner) => new() { Name = name, Owner = owner };

        public override FormulaType Infer(TypeEnv env) => env.OfGameVariable(Name);

        private VariableDefinition? Variable(ExpressionContext context) =>
            VariableLookup.Find(context.Room.Variables, Name);

        public override ExprValue Evaluate(ExpressionContext context)
        {
            if (Variable(context) is not { } def)
            {
                if (Owner == null && Timers.TimerDefinition.Named(context.Room.TimerDefinitions, Name) is { } timer) // v0.60
                    return timer.Each ? throw new ExpressionException(EachHasOne(timer)) : ExprValue.OfTimer(timer, null);
                throw new ExpressionException(context.Room.Tables.Find(Name) is { } column
                    ? $"game.{Name}: {column.Column.Name} is a column of {column.Table.Name}: write tables.{column.Table.Name}.{column.Column.Name} " +
                      $"(every row), me.{column.Column.Name} or row.{column.Column.Name}."
                    : context.Room.Columns.Find(Name) is { } card ? $"game.{Name}: {card.Name} belongs to each card: write this.{card.Name} or cell(17).top.{card.Name}."
                    : CardBuiltIns.Find(Name) != null ? $"This game switched the card variable {Name} off."
                    : $"There is no variable named \"{Name}\".");
            }

            if (Owner == null && def.Scope != VariableScopeEnum.Game) throw new ExpressionException(NotOfTheGame(def));

            // Cards and Cell variables stand where a cell number goes: cards(game.Taken), Move Cards to game.Pile
            // (v0.47: a Cards variable is also a list of cards: game.Taken.count, game.Taken.first.rank)
            if (def.Type == VariableTypeEnum.Cards)
                return ExprValue.OfCards(CardLists.NumberOf(context.Room, def), () =>
                    CardLists.OnBoard(context.Named(def), context.State.Grid).Select(ExprValue.OfCard).ToList());
            if (def.Type == VariableTypeEnum.Cell)
                return ExprValue.OfCell(context.CellIn(def) ?? throw new NothingYetException($"game.{Name} holds no cell yet."));
            var owner = ResolveOwner(def, context);
            var stored = context.State.Variables.Get(def.Id, owner)
                         ?? throw new ExpressionException($"{def.Name} has no value for that owner.");
            return ExprValue.OfVariable(def, stored);
        }

        /// <summary>v0.60: game.Clock where every player has one: how to write it.</summary>
        public static string EachHasOne(Timers.TimerDefinition timer) =>
            $"game.{timer.Name.Trim()}: every player has that timer: say whose, e.g. me.{timer.Name.Trim()}.left or game.Turn.{timer.Name.Trim()}.left.";

        /// <summary>game.Score where Score belongs to each player, side or card: how to write it.</summary>
        public static string NotOfTheGame(VariableDefinition def) => def.Scope switch
        {
            VariableScopeEnum.Player => $"game.{def.Name.Trim()}: {def.Name.Trim()} belongs to each player: say whose, e.g. me.{def.Name.Trim()}, " +
                                        $"owner.{def.Name.Trim()}, North.{def.Name.Trim()} or game.players.{def.Name.Trim()} (every player's).",
            VariableScopeEnum.Team => $"game.{def.Name.Trim()}: {def.Name.Trim()} belongs to each side: say whose, e.g. me.{def.Name.Trim()} (my side's), " +
                                      $"owner.{def.Name.Trim()} or game.teams.{def.Name.Trim()} (every side's).",
            _ => $"game.{def.Name.Trim()}: {def.Name.Trim()} belongs to each card: say which, e.g. this.{def.Name.Trim()} or cell(17).top.{def.Name.Trim()}.",
        };

        /// <summary>A card variable of one card (no card: 0, No, or no choice).</summary>
        public static ExprValue CardValue(VariableDefinition def, Card? card, ExpressionContext context)
        {
            if (card == null)
            {
                return def.Type switch
                {
                    VariableTypeEnum.Number => ExprValue.Of(0),
                    VariableTypeEnum.Boolean => ExprValue.Of(false),
                    // no rank: "" beside a word, 0 beside a number (an empty pile's top.Rank >= 9 is simply not true)
                    _ => ExprValue.Nothing(null),
                };
            }

            if (def.Id == CardBuiltIns.NameId)
            {
                Running.SecretWatch.Now?.Card(card);
                return ExprValue.OfText(card.Name);
            }

            var stored = CardBuiltIns.IsBuiltIn(def)
                ? context.Room.Columns.Stored(def, card, context.Room)
                : context.Room.CardValues.Get(card, def, context.State.Variables);
            return ExprValue.OfVariable(def, stored);
        }

        private int ResolveOwner(VariableDefinition def, ExpressionContext context)
        {
            if (def.Scope == VariableScopeEnum.Game) return VariableStore.GameOwner;

            int? player = null, team = null;
            if (context.Room.Players.FirstOrDefault(pl => Names.OneName.SameWords(pl.Role, Owner)) is { } named)
            {
                player = named.Id;
                team = named.TeamId;
            }
            else if (int.TryParse(Owner, out var ownerId) && context.Room.Players.FirstOrDefault(pl => pl.Id == ownerId) is { } byId)
            {
                // A player's id, the value a Player variable holds
                player = byId.Id;
                team = byId.TeamId;
            }
            else if (context.Room.Teams.FirstOrDefault(t => string.Equals(t.Name, Owner, StringComparison.OrdinalIgnoreCase)) is { } namedTeam)
            {
                team = namedTeam.Id;
            }
            else
            {
                throw new ExpressionException($"\"{Owner}\" is not a player or a side.");
            }

            var result = def.Scope == VariableScopeEnum.Player ? player : team;
            return result ?? throw new ExpressionException(
                $"{def.Name.Trim()} belongs to each {(def.Scope == VariableScopeEnum.Player ? "player" : "side")}, and a side was given: say which player, e.g. me.{def.Name.Trim()}.");
        }
    }

    /// <summary>game.players, game.teams (v0.50): every player, every side, as a list.</summary>
    private sealed class Everyone : Node
    {
        private readonly bool _players;
        public Everyone(bool players) => _players = players;

        public override ExprValue Evaluate(ExpressionContext context) =>
            _players
                ? ExprValue.OfList(context.Room.Players.Select(p => ExprValue.OfPlayer(p.Id)).ToList(), FormulaType.Player)
                : ExprValue.OfList(context.Room.Teams.Select(t => ExprValue.OfTeam(t.Name)).ToList(), FormulaType.Team);

        public override FormulaType Infer(TypeEnv env) => FormulaType.ListOf(_players ? FormulaType.Player : FormulaType.Team);
    }

    /// <summary>
    /// "owner" (v0.50): whose value a step works out for each player or side (Set Variable of a player variable, a
    /// variable's trigger, Change List): that player, or that side.
    /// </summary>
    private sealed class OwnerNode : Node
    {
        public const string NoOwner = "\"owner\" is the player or side a step works out a value for (Set Variable or Add to a player's or a " +
                                      "side's variable, a variable's trigger); here there is none: write me or a player's name.";

        public override ExprValue Evaluate(ExpressionContext context)
        {
            if (context.CurrentPlayer is { } player) return ExprValue.OfPlayer(player);
            if (context.CurrentTeam is { } team && context.Room.Teams.FirstOrDefault(t => t.Id == team) is { } side) return ExprValue.OfTeam(side.Name);
            throw new ExpressionException(context.InFunction ? "\"owner\" has no meaning inside a function: give the function the player as an input." : NoOwner);
        }

        public override FormulaType Infer(TypeEnv env)
        {
            if (env.InFunction) env.Problems.Add("\"owner\" has no meaning inside a function: give the function the player as an input.");
            return FormulaType.Player;
        }
    }

    /// <summary>
    /// "moved" (v0.51): in a rule started by Card Moved (and its inner rules), the cards that moved, as a list:
    /// moved.first.Cost, count(moved), moved.Rank.
    /// </summary>
    private sealed class MovedNode : Node
    {
        public const string NoMoved = "\"moved\" is the cards that moved: it has a meaning in a rule started by Card Moved " +
                                      "(and the rules inside it). Elsewhere name the cards, e.g. game.Pile.cards or cell(12).top.";

        public override ExprValue Evaluate(ExpressionContext context)
        {
            if (context.InFunction) throw new ExpressionException("\"moved\" has no meaning inside a function: give the function the cards as an input.");
            return context.Happened?.Moved is { } cards
                ? ExprValue.OfList(cards.Select(ExprValue.OfCard).ToList(), FormulaType.Card)
                : throw new ExpressionException(NoMoved);
        }

        public override FormulaType Infer(TypeEnv env)
        {
            if (env.InFunction) env.Problems.Add("\"moved\" has no meaning inside a function: give the function the cards as an input.");
            else if (env.Words is { Moved: false }) env.Problems.Add(NoMoved);
            return FormulaType.ListOf(FormulaType.Card);
        }
    }

    /// <summary>
    /// "changed" (v0.51): in a rule started by a Variable trigger on a player's or a side's variable (On change or
    /// Whenever it changes), the player or side whose value changed: changed.Hand, changed.Score.
    /// </summary>
    private sealed class ChangedNode : Node
    {
        public const string NoChanged = "\"changed\" is the player, side or card whose variable changed: it has a meaning in a rule " +
                                        "started by a Variable trigger on a player's, a side's or a card's variable (On change or Whenever it changes).";

        public override ExprValue Evaluate(ExpressionContext context)
        {
            if (context.InFunction) throw new ExpressionException("\"changed\" has no meaning inside a function: give the function the player as an input.");
            var happened = context.Happened;
            if (happened?.ChangedPlayer is { } player) return ExprValue.OfPlayer(player);
            if (happened?.ChangedTeam is { } team && context.Room.Teams.FirstOrDefault(t => t.Id == team) is { } side) return ExprValue.OfTeam(side.Name);
            // The card as it lies now (it may have moved since its value changed)
            if (happened?.ChangedCard is { } cardId)
                return ExprValue.OfCard(context.State.Grid.SelectMany(g => g.Cards).FirstOrDefault(c => c.Id == cardId));
            throw new ExpressionException(NoChanged);
        }

        public override FormulaType Infer(TypeEnv env)
        {
            if (env.InFunction)
            {
                env.Problems.Add("\"changed\" has no meaning inside a function: give the function the player as an input.");
                return FormulaType.Unknown;
            }

            if (env.Words is not { } words) return FormulaType.Unknown;
            if (words.Changed == null) env.Problems.Add(NoChanged);
            return words.Changed ?? FormulaType.Unknown;
        }
    }

    /// <summary>
    /// "row" (v0.50): in a table's formula column, the row being worked out. In a part written for each row it is
    /// put in when the game is loaded (see TableOpening), so the engine never meets it there.
    /// </summary>
    private sealed class RowNode : Node
    {
        public const string NoRow = "\"row\" is the row of a table: it has a meaning in a table's formula column and in a part written " +
                                    "for each row of a table. Elsewhere name the row, e.g. me.Hand or tables.Seats.at(0).Hand.";

        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Row is { } row ? ExprValue.OfRow(row) : throw new ExpressionException(NoRow);

        public override FormulaType Infer(TypeEnv env) => env.OfRow();
    }

    /// <summary>tables.Seats (v0.50): every row of a table, as a list (tables.Seats.Hand: every row's Hand).</summary>
    private sealed class TableRows : Node
    {
        public TableRows(Token name) => Name = name;

        /// <summary>The table's name as written.</summary>
        public Token Name { get; }

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var name = Name.Text.Trim();
            var table = context.Room.Tables.All.FirstOrDefault(t => string.Equals(t.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
                        ?? throw new ExpressionException($"There is no table named \"{name}\"." +
                                                         (context.Room.Tables.All.Count > 0 ? $" Tables: {string.Join(", ", context.Room.Tables.All.Select(t => t.Name.Trim()))}." : ""));
            return ExprValue.OfList(Enumerable.Range(0, table.Rows.Count).Select(i => ExprValue.OfRow(new Tables.TableRowRef(table, i))).ToList(),
                FormulaType.RowOf(table.Name));
        }

        public override FormulaType Infer(TypeEnv env) => env.OfTable(Name.Text.Trim());
    }

    private class Call : Node
    {
        private readonly string _name;
        private readonly List<Node> _args;

        /// <summary>Every function a formula may call. Keep in step with Evaluate below.</summary>
        public static readonly string[] Known =
        {
            "max", "min", "sum", "avg", "count", "cards", "rank", "suit", "abs", "total", "adds", "odd", "even", "mod",
            "from", "players", "teams", "if", "range", "list", "cell", "random",
        };

        public Call(string name, List<Node> args) => (_name, _args) = (name, args);
        public override IReadOnlyList<Node> Parts => _args;
        public string Name => _name;

        /// <summary>
        /// Whether an argument is a place for a cell: cards(cell, ...), total(value, cell, ...),
        /// adds(value, number, cell, ...), rank(cell, ..., rank), suit(cell, ..., suit), from(cards or cell).
        /// Keep in step with Evaluate below.
        /// </summary>
        public bool TakesCellAt(int index) => _name switch
        {
            "cards" or "from" or "cell" => true,
            "total" => index >= 1,
            "adds" => index >= 2,
            "rank" or "suit" => index < _args.Count - 1,
            _ => false,
        };

        /// <summary>
        /// Whether an argument is a place for a list, where a table's column gives every row's value (v0.45):
        /// the cells of cards(), total(), adds(), rank() and suit(), and all of max(), min(), sum(), avg(), count().
        /// </summary>
        public bool SpreadsAt(int index) => _name switch
        {
            "max" or "min" or "sum" or "avg" or "count" => true,
            "from" => false,
            _ => TakesCellAt(index),
        };

        public override ExprValue Evaluate(ExpressionContext context)
        {
            switch (_name)
            {
                case "max":
                case "min":
                case "sum":
                case "avg":
                case "count":
                    // count() counts whatever it is given (a list of cards: count(moved)); the others need numbers
                    if (_name == "count") return ExprValue.Of(Collect(context).Count());
                    var values = Collect(context).Select(v => v.AsNumber()).ToList();
                    if (values.Count == 0) return ExprValue.Of(0);
                    return ExprValue.Of(_name switch
                    {
                        "max" => values.Max(),
                        "min" => values.Min(),
                        "sum" => values.Sum(),
                        _ => Math.Round(values.Average()),
                    });
                case "cards":
                    // Number of cards at one or more grid positions.
                    return ExprValue.Of(_args.SelectMany(a => CellsOf(a, context)).Sum(cell =>
                        context.CardsAt(cell, "cards()").Count));
                case "from":
                {
                    // from(game.Played): the cell the first card of a Cards variable was taken from (a cell: that cell)
                    if (_args.Count != 1)
                        throw new ExpressionException("from() takes one Cards variable, e.g. from(game.Played): the cell its card was picked from.");
                    var number = (int)_args[0].Evaluate(context).AsNumber();
                    if (CardLists.VariableOf(context.Room, number) is not { } cards) return ExprValue.Of(number);
                    return ExprValue.OfCell((context.Named(cards).FirstOrDefault()
                                         ?? throw new NothingYetException($"from(game.{cards.Name.Trim()}): it holds no card yet.")).From);
                }
                case "if":
                    // if(condition, then, else): only the side that counts is worked out (so a function can stop)
                    if (_args.Count != 3)
                        throw new ExpressionException("if(condition, then, else) takes three parts, e.g. if(game.Round = 1, 5, 10).");
                    return EvalTyped(_args[_args[0].Evaluate(context).AsBool() ? 1 : 2], context);
                case "cell":
                    // cell(17): the cell with that number, to ask its cards: cell(17).cards
                    return ExprValue.OfCell((int)Math.Round(Single(context).AsNumber()));
                case "range":
                {
                    // range(1, 13): the whole numbers from 1 to 13, as a list (empty when the end is below the start)
                    if (_args.Count != 2) throw new ExpressionException("range(from, to) takes two numbers, e.g. range(1, 13).");
                    var first = (long)Math.Round(_args[0].Evaluate(context).AsNumber());
                    var last = (long)Math.Round(_args[1].Evaluate(context).AsNumber());
                    if (last - first >= 10_000) throw new ExpressionException("range(from, to) gives at most 10,000 numbers.");
                    var numbers = new List<ExprValue>();
                    for (var n = first; n <= last; n++) numbers.Add(ExprValue.Of(n));
                    return ExprValue.OfList(numbers, FormulaType.Number);
                }
                case "random":
                    // random(1, 6): a whole number from 1 to 6 by chance (a game from before v0.61 may have a function of that name)
                    if (context.Room.Functions.Find(_name) is { } own) return Asked(own, _args.Select(a => EvalTyped(a, context)).ToList(), context);
                    return RandomNumber(_args, context);
                case "list":
                {
                    // list(9, 10, 11): a list of the values given (a list among them gives its items)
                    var items = new List<ExprValue>();
                    foreach (var arg in _args)
                    {
                        var value = EvalTyped(arg, context);
                        if (ItemsOf(value, context) is { } inner) items.AddRange(inner);
                        else items.Add(value);
                    }

                    return ExprValue.OfList(items, items.Count > 0 ? items[0].Type : null);
                }
                case "players":
                case "teams":
                    // How many play (v0.45): the game's players as it was loaded, or its sides (the teams, and
                    // every player in no team as a side of their own)
                    return ExprValue.Of(_name == "players" ? context.Room.Players.Count : context.Room.Teams.Count);
                case "abs":
                    return ExprValue.Of(Math.Abs(Single(context).AsNumber()));
                case "odd":
                case "even":
                {
                    // odd(game.Round): whole numbers only; 0 and negatives work too (-3 is odd)
                    var n = (long)Math.Round(Single(context).AsNumber());
                    return ExprValue.Of(_name == "odd" ? n % 2 != 0 : n % 2 == 0);
                }
                case "mod":
                {
                    // mod(a, b): what's left after taking b away as often as possible; never negative (mod(-1, 4) = 3)
                    if (_args.Count != 2) throw new ExpressionException("mod(a, b) takes two numbers, e.g. mod(game.Turn_Count, 4).");
                    var a = _args[0].Evaluate(context).AsNumber();
                    var b = _args[1].Evaluate(context).AsNumber();
                    if (b == 0) throw new ExpressionException("mod(a, 0): can't divide by zero.");
                    var r = a % b;
                    return ExprValue.Of(r < 0 ? r + Math.Abs(b) : r);
                }
                case "total":
                {
                    // total(c => c.Points, 9, 10, 11): the first part worked out for every card at those cells,
                    // added up. Any formula about a card works: total(c => c.Suit = Hearts, 13) counts the hearts.
                    if (_args.Count < 2 || _args[0] is not Lambda each)
                        throw new ExpressionException("total(c => ..., cell, ...) names each card and says what it counts, then at least one " +
                                                      "cell, e.g. total(c => c.Points, 9, 10).");
                    double total = 0;
                    foreach (var cell in _args.Skip(1).SelectMany(a => CellsOf(a, context)).ToList())
                    {
                        foreach (var card in context.CardsAt(cell, "total()"))
                            total += each.For(ExprValue.OfCard(card), context).AsNumber();
                    }

                    return ExprValue.Of(total);
                }
                case "adds":
                {
                    // adds(c => c.Value, 7, 14): can some of the cards at cell 14 add up to exactly 7? The first
                    // part is worked out for every card, as in total(); cards worth 0 or less are left out.
                    // In a take-from permission for one of those cells the question is about the card being
                    // taken: can it be part of such a group? (So only those cards can be picked.)
                    if (_args.Count < 3 || _args[0] is not Lambda each)
                        throw new ExpressionException("adds(c => ..., number, cell, ...) names each card and says what it is worth, then the number " +
                                                      "to reach and at least one cell, e.g. adds(c => c.Value, 7, 14).");
                    var target = _args[1].Evaluate(context).AsNumber();
                    var worth = new List<double>();
                    double? taken = null;
                    foreach (var cell in _args.Skip(2).SelectMany(a => CellsOf(a, context)).ToList())
                    {
                        foreach (var card in context.CardsAt(cell, "adds()"))
                        {
                            var value = each.For(ExprValue.OfCard(card), context).AsNumber();
                            if (context.Taking != null && card.Id == context.Taking.Id) taken = value;
                            // While a pick is decided, the cards already picked are spoken for
                            else if (context.Picking && context.Picks?.Holds(card.Id) == true) continue;
                            else if (value > 0) worth.Add(value);
                        }
                    }

                    return ExprValue.Of(AddsUp(worth, taken, target));
                }
                case "rank":
                case "suit":
                    // rank(position, 7) = how many 7s are at that position; suit(position, Diamonds) = how many
                    // diamonds. Several positions may come first: rank(6, 28, 7).
                    if (_args.Count < 2)
                        throw new ExpressionException($"{_name}(position, {(_name == "rank" ? "rank" : "suit")}) " +
                                                      "needs a position and a value.");
                    var wanted = _args[^1].Evaluate(context);
                    var match = OwnChoice(_name == "rank" ? context.Room.Columns.Rank : context.Room.Columns.Suit, wanted)
                                ?? (_name == "rank" ? RankOf(wanted) : SuitOf(wanted));
                    return ExprValue.Of(_args.Take(_args.Count - 1).SelectMany(a => CellsOf(a, context)).Sum(cell =>
                        context.CardsAt(cell, $"{_name}()").Count(card =>
                        {
                            Running.SecretWatch.Now?.Card(card);
                            return _name == "rank" ? card.FaceValue == match : card.Suit == match;
                        })));
                default:
                    throw new ExpressionException($"Unknown function {_name}(). Known: {string.Join(", ", Known)}.");
            }
        }

        /// <summary>
        /// Whether some of these values (all above 0) add up to exactly the target; with a start value, whether
        /// it and some of them do (the start alone counts). Every total a group can reach is kept, never one over
        /// the target, so whole-number card values stay cheap however many cards there are.
        /// </summary>
        private static bool AddsUp(List<double> values, double? start, double target)
        {
            const int Digits = 6, MostTotals = 100_000;
            target = Math.Round(target, Digits);
            if (target <= 0 || start <= 0) return false;
            var reached = new HashSet<double> { Math.Round(start ?? 0, Digits) };
            if (reached.Contains(target)) return start != null;
            foreach (var value in values)
            {
                foreach (var sum in reached.ToList())
                {
                    var next = Math.Round(sum + value, Digits);
                    if (next == target) return true;
                    if (next < target) reached.Add(next);
                }

                if (reached.Count > MostTotals)
                    throw new ExpressionException("adds(): too many different totals to go through. Use whole-number card values.");
            }

            return false;
        }

        /// <summary>One of the game's own ranks or suits by name (Skip, Crimson); null for anything else.</summary>
        private static int? OwnChoice(VariableDefinition? column, ExprValue value) =>
            value.Number == null && column?.Options.FirstOrDefault(o =>
                string.Equals(o.Name, value.ToString().Trim(), StringComparison.OrdinalIgnoreCase)) is { } option
                ? option.Id
                : null;

        /// <summary>A card rank from a number (1-14) or a name: Ace, Jack, Queen, King, Joker.</summary>
        private static int RankOf(ExprValue value)
        {
            if (value.Number is { } n) return (int)n;
            return value.ToString().Trim().ToLowerInvariant() switch
            {
                "ace" or "a" => 1,
                "jack" or "j" => 11,
                "queen" or "q" => 12,
                "king" or "k" => 13,
                "joker" => 14,
                var other => int.TryParse(other, out var r)
                    ? r
                    : throw new ExpressionException($"\"{value}\" is not a card rank (1-13, Ace, Jack, Queen, King)."),
            };
        }

        /// <summary>A suit from its name (Hearts, Diamonds, Clubs, Spades) or number (1-4).</summary>
        private static int SuitOf(ExprValue value)
        {
            if (value.Number is { } n) return (int)n;
            var text = value.ToString().Trim().ToLowerInvariant();
            return text.TrimEnd('s') switch
            {
                "heart" => 1,
                "diamond" => 2,
                "club" => 3,
                "spade" => 4,
                _ => throw new ExpressionException($"\"{value}\" is not a suit (Hearts, Diamonds, Clubs, Spades)."),
            };
        }

        /// <summary>The cells an argument names: one, or each of a list (cards(me.Hand), cards(tables.Seats.Spot)).</summary>
        private static IEnumerable<int> CellsOf(Node arg, ExpressionContext context) =>
            Spread(arg, context).Select(v => (int)v.AsNumber());

        private ExprValue Single(ExpressionContext context) =>
            _args.Count == 1 ? _args[0].Evaluate(context) : throw new ExpressionException($"{_name}() takes one value.");

        /// <summary>A list gives its items (max(game.players.Score)); anything else counts once.</summary>
        private IEnumerable<ExprValue> Collect(ExpressionContext context) => _args.SelectMany(a => ItemsOrOne(a.Evaluate(context)));

        private static bool IsNumberAndChoice(FormulaKind a, FormulaKind b) =>
            (a, b) is (FormulaKind.Number, FormulaKind.Choice) or (FormulaKind.Choice, FormulaKind.Number);

        /// <summary>v0.47: max(list), sum(list), count(list) go through the list's items.</summary>
        private static IEnumerable<ExprValue> ItemsOrOne(ExprValue value) =>
            value is { Kind: ValueKind.List, Number: null } ? value.Items! : new[] { value };

        public override FormulaType Infer(TypeEnv env)
        {
            if (_name == "random") return env.Schema.Function(_name) != null ? env.OfCall(_name, _args) : env.OfRandom(_args);
            var types = _args.Select((a, i) => a is Lambda each
                ? _name is "total" or "adds" && i == 0 ? env.EachCard(each, _name) : env.Misplaced(each)
                : _name is "list" or "if" ? env.Typed(a) : a.Infer(env)).ToList();
            if (_name is "total" or "adds" && (_args.Count == 0 || _args[0] is not Lambda))
                env.Problems.Add($"{_name}() names each card first and says what it {(_name == "total" ? "counts" : "is worth")}, e.g. " +
                                 (_name == "total" ? "total(c => c.Points, 9, 10)." : "adds(c => c.Value, 7, 14)."));
            return _name switch
            {
                "odd" or "even" or "adds" => FormulaType.YesNo,
                "from" or "cell" => FormulaType.Cell,
                "range" => FormulaType.ListOf(FormulaType.Number),
                "list" => FormulaType.ListOf(types.Count == 0 ? FormulaType.Unknown : types[0].Kind == FormulaKind.List ? types[0].Item ?? FormulaType.Unknown : types[0]),
                // A function calling itself (or one that calls it back) is still being worked out: the other branch tells
                "if" when types.Count == 3 && ReferenceEquals(types[1], FormulaType.Calling) => types[2],
                "if" when types.Count == 3 && ReferenceEquals(types[2], FormulaType.Calling) => types[1],
                "if" => types.Count == 3 && types[1].Kind == types[2].Kind ? types[1]
                    // a number or a choice (if(card.rank = Ace, 14, card.rank)): a number, as a choice counts as one
                    : types.Count == 3 && IsNumberAndChoice(types[1].Kind, types[2].Kind) ? FormulaType.Number
                    : FormulaType.Unknown,
                _ => FormulaType.Number,
            };
        }
    }
}

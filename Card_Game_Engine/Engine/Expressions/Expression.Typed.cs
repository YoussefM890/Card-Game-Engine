using System.Globalization;
using System.Runtime.CompilerServices;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>A formula problem that already names the function it happened in.</summary>
public class FunctionException : ExpressionException
{
    public FunctionException(string message) : base(message)
    {
    }
}

/// <summary>
/// Typed formulas (v0.47): what comes after a dot (card.rank, me.Hand.cards.count), one list for every type
/// with one set of methods, a named item for going through a list (where(c =&gt; c.rank &gt; 5)), and a game's own
/// functions. Everything written before v0.47 reads and means the same.
/// </summary>
public static partial class Expression
{
    /// <summary>How deep a game's own functions may call each other or themselves.</summary>
    public const int DeepestCalls = 100;

    /// <summary>How much one formula may do: every function called and every item gone through is a step.</summary>
    public const int MostSteps = 200_000;

    private const int MostKept = 50_000;

    // ---------------------------------------------------------------- one look at the game

    /// <summary>
    /// What is kept while one formula is worked out: the answers of the game's own functions by their inputs
    /// (a function changes nothing and reads only its inputs and the game, so the same inputs give the same
    /// answer until the game changes), and how much work was done.
    /// </summary>
    private sealed class Run
    {
        public readonly Dictionary<string, ExprValue> Kept = new();

        /// <summary>The same for inputs that are only small numbers, cells, players, yes or no (<see cref="SmallKey"/>).</summary>
        public readonly Dictionary<(CompiledFunction, long), ExprValue> KeptSmall = new();
        public int Steps;
        public int Depth;

        /// <summary>v0.61: how often chance was asked.</summary>
        public int Draws;
        public object? State;
        public object? Picks;
        public int? Me;
    }

    [ThreadStatic] private static Run? _run;
    [ThreadStatic] private static bool _running;
    [ThreadStatic] private static int _looks;

    /// <summary>True for the outermost formula being worked out on this thread (it must call <see cref="LeaveRun"/>).</summary>
    private static bool EnterRun()
    {
        if (_running) return false;
        _running = true;
        if (_run != null) (_run.Steps, _run.Depth) = (0, 0);
        return true;
    }

    private static void LeaveRun()
    {
        _running = false;
        if (_looks == 0) _run = null;
    }

    /// <summary>
    /// One look at the game: until the result is disposed, formulas worked out on this thread share the answers of
    /// the game's own functions. Only for code that changes nothing in between (deciding what every card or cell
    /// may do for one picture of the game); never across an await. Without it, answers are kept for one formula.
    /// </summary>
    public static IDisposable Look()
    {
        _looks++;
        return new LookScope();
    }

    private sealed class LookScope : IDisposable
    {
        private bool _done;

        public void Dispose()
        {
            if (_done) return;
            _done = true;
            if (--_looks == 0 && !_running) _run = null;
        }
    }

    private static Run Step()
    {
        var run = _run ??= new Run();
        if (++run.Steps > MostSteps)
            throw new ExpressionException($"This formula does too much work (more than {MostSteps:N0} steps): a list is gone " +
                                          "through too many times, or a function calls itself too often.");
        return run;
    }

    // ---------------------------------------------------------------- values

    /// <summary>What a table's column holds, one value of it.</summary>
    internal static FormulaType ColumnType(TableColumn column) => column.Kind switch
    {
        ColumnTypeEnum.Number => FormulaType.Number,
        ColumnTypeEnum.YesNo => FormulaType.YesNo,
        ColumnTypeEnum.Text => FormulaType.Text,
        ColumnTypeEnum.Player or ColumnTypeEnum.Players => FormulaType.Player,
        ColumnTypeEnum.Team => FormulaType.Team,
        ColumnTypeEnum.Cell or ColumnTypeEnum.Cells => FormulaType.Cell,
        ColumnTypeEnum.Choice => FormulaType.ChoiceOf(column.Of),
        // v0.53: a game variable's value, or a player's, side's or card's variable until .of(...) says whose
        ColumnTypeEnum.Variable => VariableColumns.KindOf(column) is { } kind ? FormulaType.VariableOf(kind) : FormulaType.Unknown,
        _ => FormulaType.Unknown,
    };

    /// <summary>What a variable holds.</summary>
    internal static FormulaType DefType(VariableDefinition def) => def.Type switch
    {
        VariableTypeEnum.Number => FormulaType.Number,
        VariableTypeEnum.Boolean => FormulaType.YesNo,
        VariableTypeEnum.Enum => FormulaType.ChoiceOf(def.Name),
        VariableTypeEnum.Player => FormulaType.Player,
        VariableTypeEnum.PlayerList => FormulaType.ListOf(FormulaType.Player),
        VariableTypeEnum.Cards => FormulaType.ListOf(FormulaType.Card),
        VariableTypeEnum.Cell => FormulaType.Cell,
        _ => FormulaType.Unknown,
    };

    /// <summary>v0.53: what a variable holds (<see cref="DefType"/>), for code outside the formulas.</summary>
    internal static FormulaType TypeOfVariable(VariableDefinition def) => DefType(def);

    /// <summary>
    /// v0.53: one owner's value of a variable, as game.X, me.X or North.X reads it: the game's (owner null), a
    /// player's (their id) or a side's (its name, or a player's id for that player's side).
    /// </summary>
    internal static ExprValue ValueOfVariable(VariableDefinition def, string? owner, ExpressionContext context) =>
        Reference.Of(def.Name.Trim(), owner).Evaluate(context);

    /// <summary>A part worked out where a typed value goes (before a dot, as a function's input).</summary>
    private static ExprValue EvalTyped(Node node, ExpressionContext context) => node.Evaluate(context);

    /// <summary>A column's cell (or, with a key, the row's of that key) as one value: a list column's cells as a list, an empty cell nothing.</summary>
    internal static ExprValue ColumnValue(List<ExprValue> values, TableColumn column)
    {
        var type = ColumnType(column);
        if (column.IsList || values.Count > 1) return ExprValue.OfList(values, type);
        return values.Count == 1 ? values[0] : ExprValue.Nothing(type);
    }

    /// <summary>A list's items: of a list value, or of a Player list variable (null: not a list).</summary>
    private static IReadOnlyList<ExprValue>? ItemsOf(ExprValue value, ExpressionContext context)
    {
        if (value.Kind == ValueKind.List) return value.Items;
        if (value.Def?.Type != VariableTypeEnum.PlayerList) return null;
        return (value.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(id => int.TryParse(id, out var player) ? ExprValue.OfPlayer(player) : ExprValue.OfText(id)).ToList();
    }

    /// <summary>A card, or a list that is nothing but a list (a Cards variable still compares as it did).</summary>
    private static bool OnlyTyped(ExprValue value) => value.Kind is ValueKind.Card or ValueKind.Row or ValueKind.Variable or ValueKind.Timer || value is { Kind: ValueKind.List, Number: null };

    /// <summary>Two values are the same one: the same card, lists with the same items in order, else as = says.</summary>
    private static bool Same(ExprValue a, ExprValue b, ExpressionContext context)
    {
        if (a.Kind == ValueKind.Card || b.Kind == ValueKind.Card) return a.Kind == b.Kind && a.Card?.Id == b.Card?.Id;
        if (a.Kind == ValueKind.Row || b.Kind == ValueKind.Row)
            return a.Kind == b.Kind && ReferenceEquals(a.Row!.Table, b.Row!.Table) && a.Row.Index == b.Row.Index;
        if (a.Kind == ValueKind.List && b.Kind == ValueKind.List)
        {
            var (left, right) = (a.Items!, b.Items!);
            return left.Count == right.Count && !left.Where((item, i) => !Same(item, right[i], context)).Any();
        }

        if (OnlyTyped(a) || OnlyTyped(b)) return false;
        return Comparison.Order(a, b, context).Same;
    }

    /// <summary>A value as a key: equal values of one type give the same text.</summary>
    private static string KeyOf(ExprValue value) =>
        value.Kind == ValueKind.Card ? "c" + (value.Card?.Id.ToString(CultureInfo.InvariantCulture) ?? "-")
        : value.Kind == ValueKind.Row ? "r" + value.Row!.Table.Name + ":" + value.Row.Index.ToString(CultureInfo.InvariantCulture)
        : value.Kind == ValueKind.Variable ? "v" + value.Thing!.Id.ToString(CultureInfo.InvariantCulture)
        : value.Kind == ValueKind.List ? "[" + string.Join(",", value.Items!.Select(KeyOf)) + "]"
        : value.Number is { } n ? "n" + n.ToString("R", CultureInfo.InvariantCulture)
        : value.Bool is { } b ? (b ? "b1" : "b0")
        : value.Def is { Type: VariableTypeEnum.Enum } choice ? "e" + choice.Name + ":" + value.Text
        : "t" + (value.Text ?? "").ToLowerInvariant();

    /// <summary>
    /// The inputs of a function as one number, when each is a small whole number, a cell, a player, yes or no: what most functions
    /// are asked with, thousands of times while a bot thinks. Else false.
    /// </summary>
    private static bool SmallKey(ExprValue[] inputs, out long key)
    {
        key = 1;
        if (inputs.Length > 5) return false;
        foreach (var value in inputs)
        {
            int part;
            if (value.Kind is ValueKind.Plain or ValueKind.Cell && value.Number is { } n)
            {
                if (n is not (>= -1 and <= 1000) || n != (int)n) return false;
                part = (int)n + 1;
            }
            else if (value.IsPlayer && int.TryParse(value.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id < 1024) part = 1024 + id;
            else if (value.Kind == ValueKind.Plain && value.Def == null && value.Bool is { } yes) part = yes ? 2049 : 2048;
            else return false;
            key = key << 12 | (uint)part;
        }

        return true;
    }

    /// <summary>A value that is what a type asks for as it is (most are): nothing to change and nothing to say about it.</summary>
    private static bool Fits(ExprValue value, FormulaType type) => type.Kind switch
    {
        FormulaKind.Number => value.Kind == ValueKind.Plain && value.Number != null && value.Def == null,
        FormulaKind.YesNo => value.Kind == ValueKind.Plain && value.Bool != null,
        FormulaKind.Player => value.IsPlayer,
        FormulaKind.Cell => value.Kind == ValueKind.Cell,
        _ => false,
    };

    private static string UnknownFunction(string name, IEnumerable<string>? own)
    {
        var mine = (own ?? Array.Empty<string>()).ToList();
        return $"Unknown function {name}(). Known: {string.Join(", ", Call.Known)}." +
               (mine.Count > 0 ? $" This game's own: {string.Join(", ", mine)}." : "") +
               Names.CloseNames.DidYouMean(name, Call.Known.Concat(mine)); // v0.49: the same "Did you mean" as the builder's
    }

    /// <summary>A value as a type asks for it (a function's input or answer), or a plain-words error.</summary>
    private static ExprValue Coerce(ExprValue value, FormulaType type, ExpressionContext context, Func<string> what)
    {
        ExpressionException Wrong() => new($"{what()} takes {type.Words}, and it was given {value.Described()}.");
        try
        {
            switch (type.Kind)
            {
                case FormulaKind.Number:
                    if (OnlyTyped(value)) throw Wrong();
                    return value.Number != null && value.Kind == ValueKind.Plain && value.Def == null ? value : ExprValue.Of(value.AsNumber());
                case FormulaKind.YesNo:
                    if (OnlyTyped(value)) throw Wrong();
                    return value.Bool != null ? value : ExprValue.Of(value.AsBool());
                case FormulaKind.Text:
                    return ExprValue.OfText(value.ToString());
                case FormulaKind.Choice:
                {
                    if (OnlyTyped(value)) throw Wrong();
                    if (type.Of == null || ChoiceDef(type.Of, context.Room) is not { } def || ReferenceEquals(value.Def, def)) return value;
                    if (value.IsNothing || value.ToString() == "") return ExprValue.Nothing(type);
                    return ExprValue.OfVariable(def, VariableValues.Parse(def, value.ToString(), context.Room.Players));
                }
                case FormulaKind.Player:
                    if (value.IsPlayer) return value;
                    if (OnlyTyped(value)) throw Wrong();
                    if (value.ToString() == "") return ExprValue.Nothing(type);
                    return ExprValue.OfPlayer((TableCells.PlayerOf(value.ToString(), context.Room.Players) ?? throw Wrong()).Id);
                case FormulaKind.Team:
                    if (value.Kind == ValueKind.Team) return value;
                    if (OnlyTyped(value)) throw Wrong();
                    if (value.ToString() == "") return ExprValue.Nothing(type);
                    return ExprValue.OfTeam((TableCells.TeamOf(value.ToString(), context.Room.Teams) ?? throw Wrong()).Name);
                case FormulaKind.Cell:
                    if (value.Kind == ValueKind.Cell) return value;
                    if (OnlyTyped(value)) throw Wrong();
                    return ExprValue.OfCell((int)Math.Round(value.AsNumber()));
                case FormulaKind.Card:
                    return value.Kind == ValueKind.Card ? value : throw Wrong();
                case FormulaKind.List:
                {
                    var items = ItemsOf(value, context) ?? throw Wrong();
                    var item = type.Item ?? FormulaType.Unknown;
                    if (item.Kind == FormulaKind.Unknown) return value.Kind == ValueKind.List ? value : ExprValue.OfList(items);
                    return ExprValue.OfList(items.Select(i => Coerce(i, item, context, what)).ToList(), item);
                }
                default:
                    return value;
            }
        }
        catch (ArgumentException)
        {
            throw Wrong();
        }
        catch (ExpressionException e) when (e is not NothingYetException && !e.Message.Contains(" takes "))
        {
            throw Wrong();
        }
    }

    private static VariableDefinition? ChoiceDef(string of, Room room) =>
        room.Variables.FirstOrDefault(v => v.Type == VariableTypeEnum.Enum && string.Equals(v.Name.Trim(), of.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? (room.Columns.Find(of) is { Type: VariableTypeEnum.Enum } column ? column : null);

    // ---------------------------------------------------------------- nodes

    /// <summary>A named value: a function's input or name, or the item of where(c =&gt; ...).</summary>
    private sealed class LocalRef : Node
    {
        private readonly string _name;
        public LocalRef(string name) => _name = name;
        public string Name => _name;

        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Local(_name)?.Value ?? throw new ExpressionException($"\"{_name}\" has no value here.");

        public override FormulaType Infer(TypeEnv env) => env.Local(_name);
    }

    /// <summary>c =&gt; c.rank &gt; 5: a name for each item of a list and what to work out for it.</summary>
    private sealed class Lambda : Node
    {
        private readonly Node[] _parts;

        public Lambda(string item, Node body)
        {
            Item = item;
            Body = body;
            _parts = new[] { body };
        }

        public string Item { get; }
        public Node Body { get; }
        public override IReadOnlyList<Node> Parts => _parts;

        public ExprValue For(ExprValue item, ExpressionContext context)
        {
            Step();
            return Body.Evaluate(context.WithLocal(Item, item));
        }

        public override ExprValue Evaluate(ExpressionContext context) => throw new ExpressionException(Misplaced);

        public string Misplaced => $"\"{Item} => ...\" names each item of a list: it goes inside a list's where(), any(), all(), " +
                                   "count(), sum(), max(), min(), map(), sort(), distinct() or find(), or first in total() and adds().";

        public override FormulaType Infer(TypeEnv env) => env.Misplaced(this);
    }

    /// <summary>
    /// What is asked of a value after a dot: card.rank, me.Hand.cards, list.where(c =&gt; ...), cell(17).top, row.next.
    /// A name that is not a list's own (count, where...) asked of a list is asked of every item (game.players.Score).
    /// </summary>
    private sealed partial class Member : Node
    {
        public const string ListHas = "count, first, last, at(n), has(x), where(x => ...), find(x => ...), any(x => ...), all(x => ...), " +
                                      "count(x => ...), map(x => ...), sum, max, min, sort, reverse, distinct, take(n), skip(n), " +
                                      "plus(x), without(x), flat, cards, random, random(n)";

        private readonly Node _on;
        private readonly string _name;
        private readonly string _key;
        private readonly List<Node> _args;
        private readonly Node[] _parts;

        public Member(Node on, string name, List<Node> args)
        {
            _on = on;
            _name = name;
            _key = name.ToLowerInvariant();
            _args = args;
            _parts = new[] { on }.Concat(args).ToArray();
        }

        public Node On => _on;
        public string Name => _name;
        public IReadOnlyList<Node> Args => _args;
        public override IReadOnlyList<Node> Parts => _parts;

        /// <summary>The name after the dot as written.</summary>
        public Token? Source { get; init; }

        /// <summary>The names every list has (count, where...): never asked of each item.</summary>
        public static readonly IReadOnlySet<string> ListOwn = ListHas.Split(',').Select(m => m.Trim().Split('(')[0].Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        public override ExprValue Evaluate(ExpressionContext context) => Ask(EvalTyped(_on, context), context);

        private ExprValue Ask(ExprValue on, ExpressionContext context)
        {
            // v0.53: a variable read from a Variable column: .of(player) is whose value; a player's, side's or card's
            // variable has nothing else after its dot until then
            if (_key == "of" && on.Thing != null) return Whose(on.Thing, context);
            if (on.Kind == ValueKind.Variable) throw new ExpressionException(VariableColumns.SayWhose(on.Thing!));
            if (ItemsOf(on, context) is { } items) return OfList(on, items, context);
            return on.Kind switch
            {
                ValueKind.Card => OfCard(on, context),
                ValueKind.Cell => OfCell(on, context),
                ValueKind.Team => OfTeam(on, context),
                ValueKind.Row => OfRow(on, context),
                ValueKind.Timer => OfTimer(on, context), // v0.60
                _ when on.IsPlayer => OfPlayer(on, context),
                // v0.50: a player's or a side's name before a dot (North.Score, "Seat 1".Score)
                _ when on is { Kind: ValueKind.Plain, Def: null, Number: null, Bool: null, Text: { Length: > 0 } text } && Named(text, context) is { } named =>
                    Ask(named, context),
                // v0.50: nothing (a list's item past its end, at(3) of 3) has nothing after its dot
                _ when on is { IsNothing: true, Kind: ValueKind.Plain } => throw new ExpressionException(
                    $"\".{_name}\" is asked of nothing: an item past the end of its list (at() counts from 0: at(0) is the first) " +
                    "or a value that is empty."),
                _ => throw new ExpressionException(NothingAfter(on.Type, on.Described())),
            };
        }

        /// <summary>
        /// v0.53: lane.Damage.of(lane.Player): one owner's value of a variable read from a Variable column: a player's
        /// (a player given), a side's (a side, or a player for their side) or a card's (a card given).
        /// </summary>
        private ExprValue Whose(VariableDefinition def, ExpressionContext context)
        {
            if (def.Scope == VariableScopeEnum.Game)
                throw new ExpressionException($".of() says whose value is read, and {def.Name.Trim()} is the game's (one value): leave .of() out.");
            var who = One(context);
            if (def.Scope == VariableScopeEnum.Card)
            {
                if (who.Kind != ValueKind.Card) throw new ExpressionException($".of() of {def.Name.Trim()}, a card's variable, takes a card, and it was given {who.Described()}.");
                return Reference.CardValue(def, who.Card, context);
            }

            if (who.Kind == ValueKind.Team) return ValueOfVariable(def, who.ToString(), context);
            if (def.Scope == VariableScopeEnum.Team && who.IsNothing) throw new NothingYetException($".of(): there is no side there to ask {def.Name.Trim()} of.");
            var player = Coerce(who, FormulaType.Player, context, () => $".of() of {def.Name.Trim()}");
            if (player.IsNothing || player.ToString() == "") throw new NothingYetException($".of(): there is no player there to ask {def.Name.Trim()} of.");
            return ValueOfVariable(def, player.ToString(), context);
        }

        /// <summary>A player (first) or a side by its name; null: neither.</summary>
        private static ExprValue? Named(string text, ExpressionContext context) =>
            TableCells.PlayerOf(text, context.Room.Players.Where(p => !int.TryParse(text, out _))) is { } player ? ExprValue.OfPlayer(player.Id)
            : TableCells.TeamOf(text, context.Room.Teams.Where(t => !int.TryParse(text, out _))) is { } team ? ExprValue.OfTeam(team.Name)
            : null;

        private string NothingAfter(FormulaType type, string what) =>
            $"\".{_name}\" can't be asked of {what}: only a list, a card, a cell, a row, a player or a side has something after a dot" +
            (type.Kind == FormulaKind.Unknown && what.StartsWith('"') ? $" (and {what} is not a player's or a side's name)." : ".") +
            ((_key is "cards" or "top" || Ways.Has(_key)) && type.Kind == FormulaKind.Number ? $" For a cell by its number write cell(17).{_key}." : "");

        // ---- a list

        private Lambda Each() =>
            _args.Count == 1 && _args[0] is Lambda each
                ? each
                : throw new ExpressionException($".{_name}() names each item and says what to work out for it, e.g. .{_name}(c => c.rank{(_key is "where" or "find" or "any" or "all" or "count" ? " > 5" : "")})" +
                                                (_key is "where" or "find" ? $", or names the values it must have, e.g. .{_name}(Player = me)." : "."));

        private ExprValue One(ExpressionContext context) =>
            _args.Count == 1 && _args[0] is not Lambda
                ? EvalTyped(_args[0], context)
                : throw new ExpressionException($".{_name}() takes one value, e.g. .{_name}({(_key is "at" or "take" or "skip" ? "2" : "x")}).");

        private void Nothing()
        {
            if (_args.Count > 0) throw new ExpressionException($".{_name} takes nothing between brackets.");
        }

        private ExprValue OfList(ExprValue list, IReadOnlyList<ExprValue> items, ExpressionContext context)
        {
            var type = list.ItemType ?? (list.Def?.Type == VariableTypeEnum.PlayerList ? FormulaType.Player : items.Count > 0 ? items[0].Type : FormulaType.Unknown);
            ExprValue Listed(IEnumerable<ExprValue> of) => ExprValue.OfList(of as IReadOnlyList<ExprValue> ?? of.ToList(), type);
            switch (_key)
            {
                case "count":
                    if (_args.Count == 0) return ExprValue.Of(items.Count);
                    var counted = Each();
                    return ExprValue.Of(items.Count(i => counted.For(i, context).AsBool()));
                case "first":
                    Nothing();
                    return items.Count > 0 ? items[0] : ExprValue.Nothing(type);
                case "last":
                    Nothing();
                    return items.Count > 0 ? items[^1] : ExprValue.Nothing(type);
                case "at":
                {
                    var at = (int)Math.Round(One(context).AsNumber());
                    if (at < 0) at += items.Count; // at(-1): the last
                    return at >= 0 && at < items.Count ? items[at] : ExprValue.Nothing(type);
                }
                case "has":
                {
                    var wanted = One(context);
                    return ExprValue.Of(items.Any(i => Same(i, wanted, context)));
                }
                case "where":
                {
                    var each = Each();
                    return Listed(items.Where(i => each.For(i, context).AsBool()).ToList());
                }
                case "find":
                {
                    // v0.52: one item or nothing; more than one is a mistake of the game, never one picked silently
                    var each = Each();
                    var found = items.Where(i => each.For(i, context).AsBool()).Take(3).ToList();
                    if (found.Count > 1)
                        throw new ExpressionException($".{_name}() expects one, and more than one {(type.Kind == FormulaKind.Row ? "row" : "item")} matches " +
                                                      $"(of {items.Count}): use where() for all of them, or name another value so only one matches.");
                    return found.Count == 1 ? found[0] : ExprValue.Nothing(type);
                }
                case "any":
                {
                    var each = Each();
                    return ExprValue.Of(items.Any(i => each.For(i, context).AsBool()));
                }
                case "all":
                {
                    var each = Each();
                    return ExprValue.Of(items.All(i => each.For(i, context).AsBool()));
                }
                case "map":
                {
                    var each = Each();
                    var made = items.Select(i => each.For(i, context)).ToList();
                    return ExprValue.OfList(made, made.Count > 0 ? made[0].Type : null);
                }
                case "sum":
                case "max":
                case "min":
                {
                    var each = _args.Count == 0 ? null : Each();
                    if (each == null && items.Any(OnlyTyped))
                        throw new ExpressionException($".{_name} needs numbers: say what of each item, e.g. .{_name}(c => c.rank).");
                    var numbers = items.Select(i => (each == null ? i : each.For(i, context)).AsNumber()).ToList();
                    return ExprValue.Of(_key == "sum" ? numbers.Sum() : numbers.Count == 0 ? 0 : _key == "max" ? numbers.Max() : numbers.Min());
                }
                case "sort":
                {
                    var each = _args.Count == 0 ? null : Each();
                    var keys = each == null ? items : items.Select(i => each.For(i, context)).ToList();
                    if (keys.Any(OnlyTyped))
                        throw new ExpressionException(".sort() needs to know by what: a number, a choice or a text of each item, e.g. .sort(c => c.rank).");
                    return Listed(Sorted(items, keys));
                }
                case "reverse":
                    Nothing();
                    return Listed(items.Reverse().ToList());
                case "distinct":
                {
                    var each = _args.Count == 0 ? null : Each();
                    var seen = new HashSet<string>();
                    return Listed(items.Where(i => seen.Add(KeyOf(each == null ? i : each.For(i, context)))).ToList());
                }
                case "take":
                    return Listed(items.Take(Math.Max(0, (int)Math.Round(One(context).AsNumber()))).ToList());
                case "skip":
                    return Listed(items.Skip(Math.Max(0, (int)Math.Round(One(context).AsNumber()))).ToList());
                case "plus":
                {
                    // One more item, or every item of another list of the same kind
                    var more = One(context);
                    var added = type.Kind != FormulaKind.List && ItemsOf(more, context) is { } several ? several : new[] { more };
                    return Listed(items.Concat(added).ToList());
                }
                case "without":
                {
                    // One item taken out (once, the first found), or each item of another list once
                    var less = One(context);
                    var gone = type.Kind != FormulaKind.List && ItemsOf(less, context) is { } several ? several : new[] { less };
                    var left = items.ToList();
                    foreach (var one in gone)
                    {
                        var at = left.FindIndex(i => Same(i, one, context));
                        if (at >= 0) left.RemoveAt(at);
                    }

                    return Listed(left);
                }
                case "flat":
                {
                    Nothing();
                    var flat = items.SelectMany(i => ItemsOf(i, context) ?? new[] { i }).ToList();
                    return ExprValue.OfList(flat, type.Kind == FormulaKind.List ? type.Item : type);
                }
                case "random" when _args.Count > 0 || !HoldsOwnRandom(items, type, context):
                    // v0.61: one of them by chance; random(3): three different ones, in any order
                    return _args.Count == 0 ? RandomItem(items, context) : Listed(RandomItems(items, One(context), context));
                case "cards":
                    // Of a list of cells: the cards of all of them
                    Nothing();
                    return ExprValue.OfList(items.SelectMany(i => CardsOf(i, context)).ToList(), FormulaType.Card);
                default:
                {
                    // v0.50: asked of every item (game.players.Score, tables.Seats.Hand); lists it gives are put
                    // together (every row's cells of a list column)
                    var each = items.Select(i => Ask(i, context)).ToList();
                    var flat = each.SelectMany(v => v is { Kind: ValueKind.List, Number: null } ? v.Items! : new[] { v }).ToList();
                    return ExprValue.OfList(flat, flat.Count > 0 ? flat[0].Type : null);
                }
            }
        }

        /// <summary>v0.61: what the list holds has a value of the game's own called so (a game from before .random): that one is read of each.</summary>
        private bool HoldsOwnRandom(IReadOnlyList<ExprValue> items, FormulaType type, ExpressionContext context)
        {
            var room = context.Room;
            bool Of(params VariableScopeEnum[] scopes) => room.Variables.Any(v => scopes.Contains(v.Scope) && Named(v.Name));
            bool Found(params ColumnTypeEnum[] keys) => room.Tables.All.Any(t => t.KeyColumn?.Kind is { } kind && keys.Contains(kind) && t.Column(_name) != null);
            return type.Kind switch
            {
                FormulaKind.Row => items.Any(i => i.Row?.Table.Column(_name) != null),
                FormulaKind.Card => Of(VariableScopeEnum.Card) || room.Columns.Find(_name) != null,
                FormulaKind.Player => Of(VariableScopeEnum.Player, VariableScopeEnum.Team) || Found(ColumnTypeEnum.Player, ColumnTypeEnum.Players)
                                      || room.TimerDefinitions.Any(t => t.Each && Named(t.Name)),
                FormulaKind.Team => Of(VariableScopeEnum.Team) || Found(ColumnTypeEnum.Team),
                FormulaKind.Cell => Found(ColumnTypeEnum.Cell, ColumnTypeEnum.Cells),
                _ => false,
            };
        }

        /// <summary>Smallest first, by number when every key is one (a choice counts as its number), else by text; ties keep their order.</summary>
        private static List<ExprValue> Sorted(IReadOnlyList<ExprValue> items, IReadOnlyList<ExprValue> keys)
        {
            var order = Enumerable.Range(0, items.Count);
            double[]? numbers;
            try
            {
                numbers = keys.Select(k => k.AsNumber()).ToArray();
            }
            catch (ExpressionException)
            {
                numbers = null;
            }

            var sorted = numbers != null
                ? order.OrderBy(i => numbers[i])
                : order.OrderBy(i => keys[i].ToString(), StringComparer.OrdinalIgnoreCase);
            return sorted.Select(i => items[i]).ToList();
        }

        private List<ExprValue> CardsOf(ExprValue cell, ExpressionContext context)
        {
            if (cell.Kind == ValueKind.Cell && cell.Number == null) return new(); // no cell: no cards
            if (OnlyTyped(cell)) throw new ExpressionException($".cards is asked of a cell, and it was given {cell.Described()}.");
            return context.CardsAt((int)Math.Round(cell.AsNumber()), ".cards").Select(ExprValue.OfCard).ToList();
        }

        // ---- a card, a cell, a player, a team

        private sealed record Meant(object Variables, object Columns, VariableDefinition? Def);

        private Meant? _meant;

        /// <summary>The game's card variable of this name. Kept for the game last asked about: bots ask it of every card, thousands of times a second.</summary>
        private VariableDefinition? CardVariable(Room room)
        {
            var known = _meant;
            if (known != null && ReferenceEquals(known.Variables, room.Variables) && ReferenceEquals(known.Columns, room.Columns)) return known.Def;
            var def = room.Variables.FirstOrDefault(v => v.Scope == VariableScopeEnum.Card && Named(v.Name)) ?? room.Columns.Find(_name);
            _meant = new(room.Variables, room.Columns, def);
            return def;
        }

        private ExprValue OfCard(ExprValue card, ExpressionContext context)
        {
            Nothing();
            var def = CardVariable(context.Room);
            if (def != null) return Reference.CardValue(def, card.Card, context);
            if (_key == "cell")
            {
                var cell = card.Card == null ? -1 : CardLists.CellOf(card.Card.Id, context.State.Grid);
                return cell < 0 ? ExprValue.Nothing(FormulaType.Cell) : ExprValue.OfCell(cell);
            }

            var has = context.Room.Columns.All.Concat(context.Room.Variables.Where(v => v.Scope == VariableScopeEnum.Card)).Select(v => v.Name);
            throw new ExpressionException($"A card has no \".{_name}\"." +
                                          (CardBuiltIns.Find(_name) != null ? $" This game switched the card variable {_name} off." : "") +
                                          $" A card has: {string.Join(", ", has.Append("cell"))}.");
        }

        private ExprValue OfCell(ExprValue cell, ExpressionContext context)
        {
            if (OfPlace(cell, context) is { } place) return place; // v0.61: here.up, here.path(left), here.row (Expression.Ways.cs)
            Nothing();
            if (_key == "cards") return ExprValue.OfList(CardsOf(cell, context), FormulaType.Card);
            // v0.50: the top card (an empty cell: no card, whose values are 0, no or nothing)
            if (_key == "top") return CardsOf(cell, context) is { Count: > 0 } cards ? cards[0] : ExprValue.OfCard(null);
            // v0.51 (note 32): how many cards lie there, as a pile is asked (row.Lane.count = row.Lane.cards.count)
            if (_key == "count") return ExprValue.Of(CardsOf(cell, context).Count);
            if (cell.Number is { } number &&
                Keyed(context, number.ToString(CultureInfo.InvariantCulture), ColumnTypeEnum.Cell, ColumnTypeEnum.Cells) is { } column)
                return column;
            if (cell.Number == null && KnownOfCells(context)) throw new NothingYetException($".{_name}: there is no cell there to ask it of.");
            throw new ExpressionException($"A cell has no \".{_name}\". A cell has: cards, top, count, {string.Join(", ", Ways.Words)}{KeyedNames(context, ColumnTypeEnum.Cell, ColumnTypeEnum.Cells)}.");
        }

        /// <summary>row.Hand: that row's cell; row.next, row.previous(2): another row, going round.</summary>
        private ExprValue OfRow(ExprValue row, ExpressionContext context)
        {
            var (table, index) = (row.Row!.Table, row.Row.Index);
            if (_key is "next" or "previous")
            {
                var step = _args.Count == 0 ? 1 : (int)Math.Round(One(context).AsNumber());
                var count = table.Rows.Count;
                var at = ((index + (_key == "next" ? step : -step)) % count + count) % count;
                return ExprValue.OfRow(new TableRowRef(table, at));
            }

            Nothing();
            if (table.Column(_name) is { } column) return CellValue(table, column, index, context);
            throw new ExpressionException($"A row of {table.Name.Trim()} has no \".{_name}\". It has: " +
                                          string.Join(", ", table.Columns.Select(c => c.Name.Trim()).Append("next").Append("previous")) + ".");
        }

        private ExprValue OfPlayer(ExprValue player, ExpressionContext context)
        {
            var id = player.ToString();
            var who = int.TryParse(id, out var number) ? context.Room.Players.FirstOrDefault(p => p.Id == number) : null;
            // v0.51 (note 33): the player after or before in seating order, going round (as Advance Variable does)
            if (_key is "next" or "previous")
            {
                if (who == null) throw new NothingYetException($".{_name}: there is no player there to ask it of.");
                var seats = context.Room.Players;
                var step = _args.Count == 0 ? 1 : (int)Math.Round(One(context).AsNumber());
                var at = ((seats.IndexOf(who) + (_key == "next" ? step : -step)) % seats.Count + seats.Count) % seats.Count;
                return ExprValue.OfPlayer(seats[at].Id);
            }

            Nothing();
            var def = context.Room.Variables.FirstOrDefault(v => v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team && Named(v.Name));
            if (def == null && _key == "name") return ExprValue.OfText(who?.Role ?? "");
            if (def == null && _key == "team")
                return who != null && context.Room.Teams.FirstOrDefault(t => t.Id == who.TeamId) is { } team
                    ? ExprValue.OfTeam(team.Name)
                    : ExprValue.Nothing(FormulaType.Team);
            if (who == null) throw new NothingYetException($".{_name}: there is no player there to ask it of.");
            if (def != null) return Reference.Of(def.Name, id).Evaluate(context);
            if (Timers.TimerDefinition.Named(context.Room.TimerDefinitions, _name) is { } timer) // v0.60
                return timer.Each ? ExprValue.OfTimer(timer, who.Id) : throw new ExpressionException($".{_name}: that timer is the game's (one for everybody): write game.{timer.Name.Trim()}.");
            return Keyed(context, id, ColumnTypeEnum.Player, ColumnTypeEnum.Players)
                   ?? throw new ExpressionException($"A player has no \".{_name}\". A player has: name, team, next, previous" +
                                                    Names(context, VariableScopeEnum.Player, VariableScopeEnum.Team) +
                                                    KeyedNames(context, ColumnTypeEnum.Player, ColumnTypeEnum.Players) + ".");
        }

        /// <summary>v0.60: what a timer tells: the whole seconds left (not started: 0), whether it runs, and the player it runs for.</summary>
        private ExprValue OfTimer(ExprValue value, ExpressionContext context)
        {
            Nothing();
            var (timer, owner) = value.Timer!.Value;
            var running = Timers.RunningTimers.Of(context.State.Timers, timer.Id, timer.Each ? owner : null);
            return _key switch
            {
                "left" => ExprValue.Of(running == null ? 0 : Math.Ceiling(running.LeftAt(context.Room.Timers.Time.Now) / 1000)),
                "running" => ExprValue.Of(running?.Runs == true),
                "player" => running?.For is { } player ? ExprValue.OfPlayer(player) : ExprValue.Nothing(FormulaType.Player),
                _ => throw new ExpressionException($"A timer has no \".{_name}\". A timer has: {Timers.TimerDefinition.Has}."),
            };
        }

        private ExprValue OfTeam(ExprValue team, ExpressionContext context)
        {
            Nothing();
            var name = team.ToString();
            var which = TableCells.TeamOf(name, context.Room.Teams);
            var def = context.Room.Variables.FirstOrDefault(v => v.Scope == VariableScopeEnum.Team && Named(v.Name));
            if (def == null && _key == "name") return ExprValue.OfText(which?.Name ?? "");
            if (def == null && _key == "players")
                return ExprValue.OfList(context.Room.Players.Where(p => which != null && p.TeamId == which.Id)
                    .Select(p => ExprValue.OfPlayer(p.Id)).ToList(), FormulaType.Player);
            if (which == null) throw new NothingYetException($".{_name}: there is no team there to ask it of.");
            if (def != null) return Reference.Of(def.Name, which.Name).Evaluate(context);
            return Keyed(context, which.Name, ColumnTypeEnum.Team)
                   ?? throw new ExpressionException($"A team has no \".{_name}\". A team has: name, players" +
                                                    Names(context, VariableScopeEnum.Team) + KeyedNames(context, ColumnTypeEnum.Team) + ".");
        }

        /// <summary>
        /// One row's cell. One value read from an empty cell is a mistake to see, as in v0.49 (a list column gives
        /// an empty list).
        /// </summary>
        private ExprValue CellValue(GameTable table, TableColumn column, int index, ExpressionContext context)
        {
            var values = context.Room.Tables.Cell(table, column, index, context);
            if (values.Count == 0 && !column.IsList)
                throw new ExpressionException($"{table.Name.Trim()}, row {index + 1}: its {column.Name.Trim()} is empty, so .{_name} has no value.");
            return ColumnValue(values, column);
        }

        private bool Named(string name) => string.Equals(name.Trim(), _name, StringComparison.OrdinalIgnoreCase);

        private static string Names(ExpressionContext context, params VariableScopeEnum[] scopes) =>
            string.Concat(context.Room.Variables.Where(v => scopes.Contains(v.Scope)).Select(v => ", " + v.Name.Trim()));

        private static string KeyedNames(ExpressionContext context, params ColumnTypeEnum[] keys) =>
            string.Concat(context.Room.Tables.All.Where(t => t.KeyColumn?.Kind is { } kind && keys.Contains(kind))
                .SelectMany(t => t.Columns.Where(c => c != t.KeyColumn).Select(c => ", " + c.Name.Trim())));

        /// <summary>
        /// player.Hand: the column of a table whose rows are found by a player (its key column), in that
        /// player's row. The same for a team and a cell. Null: no such table has the column.
        /// </summary>
        private ExprValue? Keyed(ExpressionContext context, string owner, params ColumnTypeEnum[] keys)
        {
            foreach (var table in context.Room.Tables.All)
            {
                if (table.KeyColumn?.Kind is not { } kind || !keys.Contains(kind) || table.Column(_name) is not { } column) continue;
                return CellValue(table, column, context.Room.Tables.Row(table, owner, context), context);
            }

            return null;
        }

        public override FormulaType Infer(TypeEnv env) => env.OfMember(this, _on, _name, _key, _args);
    }

    // ---------------------------------------------------------------- a game's own functions

    private sealed class CompiledFunction
    {
        public IReadOnlyList<string>? Names;
        public FormulaType[] Inputs = Array.Empty<FormulaType>();
        public string[] InputNames = Array.Empty<string>();
        /// <summary>What each input is called in a message.</summary>
        public Func<string>[] Says = Array.Empty<Func<string>>();
        public List<(string Name, Node Node)> With = new();
        public Node Body = null!;
    }

    private static readonly ConditionalWeakTable<GameFunction, CompiledFunction> CompiledFunctions = new();

    /// <summary>A function read once per game (its names list), then kept.</summary>
    private static CompiledFunction Compiled(GameFunction function, IReadOnlyList<string>? names)
    {
        if (CompiledFunctions.TryGetValue(function, out var done) && ReferenceEquals(done.Names, names)) return done;
        var compiled = Build(function, names, null);
        CompiledFunctions.AddOrUpdate(function, compiled);
        return compiled;
    }

    /// <param name="functions">The game's functions by name (null: looked up when worked out).</param>
    private static CompiledFunction Build(GameFunction function, IReadOnlyList<string>? names, IReadOnlyCollection<string>? functions)
    {
        var title = $"Function {function.Signature()}";
        FormulaType Type(string? written, string of) =>
            FormulaType.Parse(written) ?? throw new FunctionException($"{title}: {of} has the type \"{written}\", which is not one. Types: {FormulaType.Known}.");

        var compiled = new CompiledFunction
        {
            Names = names,
            Inputs = function.Inputs.Select(i => Type(i.Type, $"input \"{i.Name}\"")).ToArray(),
            InputNames = function.Inputs.Select(i => i.Name.Trim()).ToArray(),
            Says = function.Inputs.Select(i => (Func<string>)(() => $"{function.Signature()}: \"{i.Name.Trim()}\"")).ToArray(),
        };
        var locals = function.Inputs.Select(i => i.Name.Trim()).ToList();
        foreach (var name in function.With ?? new())
        {
            compiled.With.Add((name.Name.Trim(), Read(name.Formula, $"{title}, \"{name.Name.Trim()}\"")));
            locals.Add(name.Name.Trim());
        }

        compiled.Body = Read(function.Formula, title);
        return compiled;

        Node Read(string? text, string where)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new FunctionException($"{where} has no formula.");
            try
            {
                var quoted = QuoteKnownNames(text, names);
                var parser = new Parser(Tokenize(quoted), quoted, locals, functions);
                var node = parser.ParseExpression();
                parser.ExpectEnd();
                return node;
            }
            catch (ExpressionException e) when (e is not FunctionException)
            {
                throw new FunctionException($"{where}: formula \"{text}\": {e.Message}");
            }
        }
    }

    /// <summary>
    /// Asks one of the game's own functions with values already worked out (the checker's sample values, tests).
    /// Throws ExpressionException in plain words when it can't answer.
    /// </summary>
    public static ExprValue Ask(GameFunction function, IReadOnlyList<ExprValue> inputs, ExpressionContext context)
    {
        if (!EnterRun()) return Asked(function, inputs, context);
        try
        {
            return Asked(function, inputs, context);
        }
        finally
        {
            LeaveRun();
        }
    }

    private static ExprValue Asked(GameFunction function, IReadOnlyList<ExprValue> given, ExpressionContext context)
    {
        var compiled = Compiled(function, context.Room.FormulaNames);
        var name = function.Name.Trim();
        if (given.Count != compiled.Inputs.Length)
            throw new FunctionException($"{function.Signature()} takes {compiled.Inputs.Length} value{(compiled.Inputs.Length == 1 ? "" : "s")}, and {given.Count} {(given.Count == 1 ? "was" : "were")} given.");
        var inputs = new ExprValue[given.Count];
        for (var i = 0; i < inputs.Length; i++)
            inputs[i] = Fits(given[i], compiled.Inputs[i]) ? given[i] : Coerce(given[i], compiled.Inputs[i], context, compiled.Says[i]);

        // The same inputs give the same answer while the game, who acted and the picks in play stay the same
        var run = Step();
        // The same game: the same board, players and variables (a live snapshot is made anew for each formula, of
        // the same lists, so the snapshot itself is not compared)
        if (run.State is not GameSnapshot lastGame || !ReferenceEquals(lastGame.Grid, context.State.Grid) ||
            !ReferenceEquals(lastGame.Players, context.State.Players) || !ReferenceEquals(lastGame.Variables, context.State.Variables) ||
            !ReferenceEquals(run.Picks, context.Picks) || run.Me != context.Me)
        {
            run.Kept.Clear();
            run.KeptSmall.Clear();
            (run.State, run.Picks, run.Me) = (context.State, context.Picks, context.Me);
        }

        var small = SmallKey(inputs, out var number);
        var key = small ? "" : name.ToLowerInvariant() + "(" + string.Join(";", inputs.Select(KeyOf)) + ")";
        if (small ? run.KeptSmall.TryGetValue((compiled, number), out var kept) : run.Kept.TryGetValue(key, out kept)) return kept;

        string TooDeep() => $"{name}() called itself more than {DeepestCalls} times, one call inside the other: it never comes to " +
                            "an end. Give it a case that answers without calling itself, e.g. if(cards.count = 0, ...).";
        if (++run.Depth > DeepestCalls)
        {
            run.Depth--;
            throw new FunctionException(TooDeep());
        }

        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            var inside = context.ForFunction(compiled.InputNames, inputs);
            if (compiled.With.Count > 0) inside = Named(compiled, inside);

            var drawn = run.Draws;
            var answer = EvalTyped(compiled.Body, inside);
            if (run.Draws != drawn) return answer; // v0.61: it asked chance: the next call may answer something else, so this one is never kept
            if (run.Kept.Count + run.KeptSmall.Count >= MostKept)
            {
                run.Kept.Clear();
                run.KeptSmall.Clear();
            }

            if (small) run.KeptSmall[(compiled, number)] = answer;
            else run.Kept[key] = answer;
            return answer;
        }
        catch (InsufficientExecutionStackException)
        {
            throw new FunctionException(TooDeep());
        }
        catch (ExpressionException e) when (e is not (FunctionException or NothingYetException or ChanceException))
        {
            throw new FunctionException($"{name}(): {e.Message}");
        }
        finally
        {
            run.Depth--;
        }
    }

    /// <summary>With the names a function works out before its answer, each only when something reads it.</summary>
    private static ExpressionContext Named(CompiledFunction compiled, ExpressionContext inside)
    {
        foreach (var (local, node) in compiled.With)
        {
            var seen = inside; // a name reads the inputs and the names above it
            inside = inside.WithLocal(new FormulaLocal(local, () => EvalTyped(node, seen)));
        }

        return inside;
    }

    /// <summary>isSet(me.Meld.cards): one of the game's own functions asked in a formula.</summary>
    private sealed class OwnCall : Node
    {
        private readonly string _name;
        private readonly List<Node> _args;

        public OwnCall(string name, List<Node> args) => (_name, _args) = (name, args);
        public override IReadOnlyList<Node> Parts => _args;
        public string Name => _name;

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var function = context.Room.Functions.Find(_name)
                           ?? throw new ExpressionException(UnknownFunction(_name, context.Room.Functions.All.Select(f => f.Name.Trim())));
            var inputs = new ExprValue[_args.Count];
            for (var i = 0; i < inputs.Length; i++) inputs[i] = EvalTyped(_args[i], context);
            return Asked(function, inputs, context);
        }

        public override FormulaType Infer(TypeEnv env) => env.OfCall(_name, _args);
    }
}

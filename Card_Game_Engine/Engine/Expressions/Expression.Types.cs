using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>
/// What a game declares, for telling a formula's types without playing (v0.47): its variables, the card
/// variables every game has, its tables and its own functions.
/// </summary>
public sealed class FormulaSchema
{
    private readonly CardColumns _columns;

    public FormulaSchema(IEnumerable<VariableDefinition>? variables, CardColumns columns, IEnumerable<GameTable>? tables,
        IEnumerable<GameFunction>? functions)
    {
        Variables = (variables ?? Array.Empty<VariableDefinition>()).ToList();
        _columns = columns;
        Tables = (tables ?? Array.Empty<GameTable>()).ToList();
        Functions = (functions ?? Array.Empty<GameFunction>()).ToList();
        FunctionNames = Functions.Select(f => f.Name.Trim()).Where(n => n.Length > 0).ToList();
    }

    public static FormulaSchema Of(global::CreateGame game) =>
        new(game.Variables, new CardColumns(game.CardColumns), game.Tables, game.Functions)
        {
            Players = (game.Players ?? new()).Select(p => p.Role?.Trim() ?? "").Where(n => n.Length > 0).ToList(),
            Teams = (game.Teams ?? new()).Select(t => t.Name?.Trim() ?? "").Where(n => n.Length > 0).ToList(),
            Timers = game.Timers ?? new(),
        };

    /// <summary>v0.60: the game's timers (game.Turn_Clock.left, me.Clock.left).</summary>
    public IReadOnlyList<Card_Game_Engine.Engine.Timers.TimerDefinition> Timers { get; init; } = Array.Empty<Card_Game_Engine.Engine.Timers.TimerDefinition>();

    /// <summary>The players' names (v0.50: North.Score), when known.</summary>
    public IReadOnlyList<string> Players { get; init; } = Array.Empty<string>();

    /// <summary>The sides' names (Team_Gold.Score), when known.</summary>
    public IReadOnlyList<string> Teams { get; init; } = Array.Empty<string>();

    public GameTable? Table(string name) => Tables.FirstOrDefault(t => Same(t.Name, name));

    public List<VariableDefinition> Variables { get; }
    public List<GameTable> Tables { get; }
    public List<GameFunction> Functions { get; }
    public List<string> FunctionNames { get; }

    /// <summary>The game's names of several words (players, teams, variables), read as one name in a formula.</summary>
    public IReadOnlyList<string>? KnownNames { get; set; }

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>A variable by name: the game's own first, then Rank, Suit, Color, Name.</summary>
    public VariableDefinition? Variable(string name) => Variables.FirstOrDefault(v => Same(v.Name, name)) ?? _columns.Find(name);

    /// <summary>A variable of a card, a player or a team by name (what comes after that value's dot).</summary>
    public VariableDefinition? Owned(string name, params VariableScopeEnum[] scopes) =>
        Variables.FirstOrDefault(v => scopes.Contains(v.Scope) && Same(v.Name, name))
        ?? (scopes.Contains(VariableScopeEnum.Card) ? _columns.Find(name) : null);

    public GameFunction? Function(string name) => Functions.FirstOrDefault(f => Same(f.Name, name));

    private readonly Dictionary<GameFunction, (FormulaType Gives, bool Chance)> _answers = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<GameFunction> _working = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// What a function answers, worked out from its formula (v0.47: never written). A function that calls itself
    /// takes its type from the branch that doesn't (fib: if(n &lt; 2, n, ...) is a number); every branch calling
    /// itself never ends, which the checker says. Unknown (fits anywhere) when the formula can't be read or its
    /// type can't be told.
    /// </summary>
    public FormulaType AnswerOf(GameFunction function) => Told(function).Gives;

    /// <summary>
    /// v0.61: whether a function asks chance (random(1, 6), list.random), itself or through one it calls: then it may be asked only
    /// where they may.
    /// </summary>
    public bool AsksChance(GameFunction function) => Told(function).Chance;

    /// <summary>What a function answers, and whether it asks chance for it.</summary>
    internal (FormulaType Gives, bool Chance) Told(GameFunction function)
    {
        if (_answers.TryGetValue(function, out var known)) return known;
        if (!_working.Add(function)) return (FormulaType.Calling, false);
        (FormulaType Gives, bool Chance) told;
        try
        {
            told = Expression.AnswerType(function, this);
        }
        finally
        {
            _working.Remove(function);
        }

        if (ReferenceEquals(told.Gives, FormulaType.Calling)) told.Gives = FormulaType.Unknown;
        // Worked out while another function was still open, it may lean on that one's unfinished answer: not kept
        if (_working.Count == 0) _answers[function] = told;
        return told;
    }

    /// <summary>The column a name means ("Seats.Hand", or "Hand" when one table has it); null: none, or two do.</summary>
    public TableColumn? Column(string name)
    {
        name = name.Trim();
        var dot = name.IndexOf('.');
        if (dot > 0 && Tables.FirstOrDefault(t => Same(t.Name, name[..dot])) is { } named) return named.Column(name[(dot + 1)..]);
        var found = Tables.Where(t => t.Column(name) != null).ToList();
        return found.Count == 1 ? found[0].Column(name) : null;
    }

    /// <summary>player.Hand: the column of a table whose rows are found by a player (or a team, a cell).</summary>
    public TableColumn? Keyed(string name, params ColumnTypeEnum[] keys) =>
        Tables.Where(t => t.KeyColumn?.Kind is { } kind && keys.Contains(kind)).Select(t => t.Column(name)).FirstOrDefault(c => c != null);

    /// <summary>What can be asked after the dot of a card, a cell, a player or a team, for messages.</summary>
    public string Has(FormulaKind kind)
    {
        IEnumerable<string> Own(params VariableScopeEnum[] scopes) => Variables.Where(v => scopes.Contains(v.Scope)).Select(v => v.Name.Trim());
        IEnumerable<string> Columns(params ColumnTypeEnum[] keys) =>
            Tables.Where(t => t.KeyColumn?.Kind is { } k && keys.Contains(k)).SelectMany(t => t.Columns.Where(c => c != t.KeyColumn).Select(c => c.Name.Trim()));
        return string.Join(", ", kind switch
        {
            FormulaKind.Card => _columns.All.Select(c => c.Name).Concat(Own(VariableScopeEnum.Card)).Append("cell"),
            FormulaKind.Cell => new[] { "cards", "top", "count" }.Concat(Columns(ColumnTypeEnum.Cell, ColumnTypeEnum.Cells)).Concat(Expression.PlaceWords)
                .Distinct(StringComparer.OrdinalIgnoreCase), // (v0.61: a column of the game's own with such a name comes first)
            FormulaKind.Timer => Card_Game_Engine.Engine.Timers.TimerDefinition.Has.Split(", "), // v0.60
            FormulaKind.Player => new[] { "name", "team", "next", "previous" }.Concat(Timers.Where(t => t.Each).Select(t => t.Name.Trim())).Concat(Own(VariableScopeEnum.Player, VariableScopeEnum.Team)).Concat(Columns(ColumnTypeEnum.Player, ColumnTypeEnum.Players)),
            FormulaKind.Team => new[] { "name", "players" }.Concat(Own(VariableScopeEnum.Team)).Concat(Columns(ColumnTypeEnum.Team)),
            _ => Array.Empty<string>(),
        });
    }
}

public static partial class Expression
{
    /// <summary>
    /// What can't work in a formula because of its types, told without playing (v0.47): a name a card, a list, a
    /// player... doesn't have after its dot, a card where a number is needed, a wrong value or a wrong number of
    /// values for one of the game's own functions. Only what is sure: a part whose type is not known before the
    /// game runs (an old formula part, a bare name) fits anywhere. Empty when the formula can't be read at all
    /// (that is <see cref="Check"/>'s to say).
    /// </summary>
    /// <param name="row">The table whose formula column this is (v0.50: what "row" means); null: "row" means nothing here.</param>
    /// <param name="words">v0.51: the words the rule gives (moved, changed); null: not known, nothing is said of them.</param>
    /// <param name="variableBox">v0.53: the formula is a step's Variable box: it may give a variable itself (lane.Damage).</param>
    public static List<string> TypeProblems(string text, FormulaSchema schema, IReadOnlyList<string>? knownNames = null,
        GameTable? row = null, Card_Game_Engine.Engine.Running.RuleWords? words = null, bool variableBox = false)
    {
        try
        {
            var quoted = QuoteKnownNames(text, knownNames);
            var parser = new Parser(Tokenize(quoted), quoted, null, schema.FunctionNames);
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            var env = new TypeEnv(schema) { RowTable = row, Words = words, VariableBox = variableBox };
            env.Typed(root);
            env.Finish(root);
            return env.Problems.Select(problem => WithCardsFix(problem, text)).Distinct().ToList();
        }
        catch (ExpressionException)
        {
            return new();
        }
    }

    /// <summary>
    /// v0.53: ".count is asked of a number" where the number is cards(...) (how many cards already): the fix, with the
    /// formula's own argument (cards(cell(11)).count = 1: write cards(cell(11)) = 1 or cell(11).count = 1).
    /// </summary>
    private static string WithCardsFix(string problem, string formula)
    {
        var asked = Regex.Match(problem, "^\"\\.(?<name>\\w+)\" is asked of a number");
        if (!asked.Success) return problem;
        var name = asked.Groups["name"].Value;
        var call = Regex.Match(formula, @"\bcards\s*\((?<arg>(?:[^()]|\((?:[^()]|\([^()]*\))*\))*)\)\s*\.\s*" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase);
        if (!call.Success || call.Groups["arg"].Value.Trim() is not { Length: > 0 } arg) return problem;
        return name.Equals("count", StringComparison.OrdinalIgnoreCase)
            ? $"{problem} cards({arg}) already is how many cards: write cards({arg}) = 1 or {arg}.count = 1."
            : $"{problem} cards({arg}) is a number: how many cards. For the cards write {arg}.cards.";
    }

    /// <summary>The type a formula gives, as far as it can be told without playing (Unknown: it can't be read, or not told).</summary>
    /// <param name="locals">v0.50: names the formula reads besides the game's, with their types (a function's inputs).</param>
    public static FormulaType TypeOf(string text, FormulaSchema schema, IReadOnlyList<string>? knownNames = null, GameTable? row = null,
        IReadOnlyDictionary<string, FormulaType>? locals = null, Card_Game_Engine.Engine.Running.RuleWords? words = null, bool variableBox = false)
    {
        try
        {
            var quoted = QuoteKnownNames(text, knownNames);
            var parser = new Parser(Tokenize(quoted), quoted, locals?.Keys, schema.FunctionNames);
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            var env = new TypeEnv(schema) { RowTable = row, Words = words, VariableBox = variableBox };
            foreach (var (name, type) in locals ?? new Dictionary<string, FormulaType>()) env.Add(name, type);
            return env.Typed(root);
        }
        catch (ExpressionException)
        {
            return FormulaType.Unknown;
        }
    }

    /// <summary>Whether a formula is a Cards variable on its own (game.Taken): cards, where a cell may be meant.</summary>
    public static bool IsCardsVariable(string text, FormulaSchema schema)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, @"^\s*game\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*$");
        return m.Success && schema.Variables.Any(v => v.Type == VariableTypeEnum.Cards && string.Equals(v.Name.Trim(), m.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Every name these formulas read of something other than the game (this.Health, me.Score, c.Points in one of the game's own
    /// functions they call), so every card value they may look at.
    /// </summary>
    public static HashSet<string> CardNamesRead(IEnumerable<string?> formulas, IReadOnlyList<string>? knownNames, List<GameFunction>? functions)
    {
        var read = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var called = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var todo = new Queue<string>(formulas.OfType<string>().Where(f => !string.IsNullOrWhiteSpace(f)));
        while (todo.Count > 0)
        {
            var text = todo.Dequeue();
            try
            {
                foreach (var name in NamesIn(text, knownNames))
                    if (name.Kind == NameKindEnum.Member) read.Add(name.Name.Trim());
            }
            catch (ExpressionException)
            {
                continue; // (it can't be worked out either)
            }

            foreach (var function in functions ?? new())
                if (!string.IsNullOrWhiteSpace(function.Name) && !string.IsNullOrWhiteSpace(function.Formula) &&
                    System.Text.RegularExpressions.Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}_]){System.Text.RegularExpressions.Regex.Escape(function.Name.Trim())}\s*\(",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase) && called.Add(function.Name.Trim()))
                {
                    todo.Enqueue(function.Formula);
                    foreach (var part in function.With ?? new()) if (!string.IsNullOrWhiteSpace(part.Formula)) todo.Enqueue(part.Formula); // (v0.61)
                }
        }

        return read;
    }

    /// <summary>
    /// Every name a formula reads after a dot (game.Turn, me.Score, this.Points: Turn, Score, Points), for telling
    /// what a condition depends on. Empty when it can't be read.
    /// </summary>
    public static HashSet<string> NamesRead(string? text, IReadOnlyList<string>? knownNames = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return new(StringComparer.OrdinalIgnoreCase);
        try
        {
            return NamesIn(text, knownNames).Where(n => n.Kind is NameKindEnum.Reference or NameKindEnum.Member)
                .Select(n => n.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (ExpressionException)
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// What is wrong with one of the game's own functions, told without playing: a type that is not one, a formula
    /// that can't be read, wrong types inside it. Each line names the function.
    /// </summary>
    public static List<string> FunctionProblems(GameFunction function, FormulaSchema schema, IReadOnlyList<string>? knownNames = null) =>
        FunctionProblemsAt(function, schema, knownNames).Select(p => p.Text).ToList();

    /// <summary>
    /// <see cref="FunctionProblems"/> with which formula each is in (v0.50, for "Go to"): a part worked out first by
    /// its index in With, the answer -1, null when the function can't be built at all.
    /// </summary>
    public static List<(string Text, int? Piece)> FunctionProblemsAt(GameFunction function, FormulaSchema schema,
        IReadOnlyList<string>? knownNames = null)
    {
        CompiledFunction compiled;
        try
        {
            compiled = Build(function, knownNames, schema.FunctionNames);
        }
        catch (ExpressionException e)
        {
            return new() { (e.Message, null) };
        }

        var env = new TypeEnv(schema) { InFunction = true };
        var found = new List<(string Text, int? Piece)>();
        void Take(int piece, int before)
        {
            foreach (var problem in env.Problems.Skip(before))
            {
                var text = $"Function {function.Signature()}: {problem}";
                if (found.All(f => f.Text != text)) found.Add((text, piece));
            }
        }
        for (var i = 0; i < compiled.Inputs.Length; i++) env.Add(function.Inputs[i].Name.Trim(), compiled.Inputs[i]);
        var k = 0;
        foreach (var (name, node) in compiled.With)
        {
            var before = env.Problems.Count;
            env.Add(name, env.Typed(node));
            env.Finish(node);
            Take(k++, before);
        }
        var start = env.Problems.Count;
        env.Typed(compiled.Body);
        env.Finish(compiled.Body);
        Take(-1, start);
        return found;
    }

    /// <summary>One formula of a function as the builder shows it: what it gives and the first thing wrong in it.</summary>
    public sealed record FunctionPiece(FormulaType Type, string? Problem);

    /// <summary>
    /// What each part worked out first and the answer of a function give, with the first problem of each (v0.47:
    /// the builder's Functions page writes the type at the end of each formula field). An empty formula gives
    /// nothing and has no problem here (the checker says it).
    /// </summary>
    public static (List<FunctionPiece> Parts, FunctionPiece Answer) FunctionPieces(GameFunction function, FormulaSchema schema)
    {
        var (parts, answer, _) = PiecesOf(function, schema);
        return (parts, answer);
    }

    private static (List<FunctionPiece> Parts, FunctionPiece Answer, bool Chance) PiecesOf(GameFunction function, FormulaSchema schema)
    {
        var env = new TypeEnv(schema) { InFunction = true };
        var locals = new List<string>();
        foreach (var input in function.Inputs)
        {
            env.Add(input.Name.Trim(), FormulaType.Parse(input.Type) ?? FormulaType.Unknown);
            locals.Add(input.Name.Trim());
        }

        FunctionPiece Piece(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new(FormulaType.Unknown, null);
            Node node;
            try
            {
                var quoted = QuoteKnownNames(text, schema.KnownNames);
                var parser = new Parser(Tokenize(quoted), quoted, locals, schema.FunctionNames);
                node = parser.ParseExpression();
                parser.ExpectEnd();
            }
            catch (ExpressionException e)
            {
                return new(FormulaType.Unknown, e.Message);
            }

            var before = env.Problems.Count;
            var type = env.Typed(node);
            env.Finish(node);
            return new(ReferenceEquals(type, FormulaType.Calling) ? FormulaType.Unknown : type, env.Problems.Skip(before).FirstOrDefault());
        }

        var parts = new List<FunctionPiece>();
        foreach (var part in function.With ?? new())
        {
            var piece = Piece(part.Formula);
            parts.Add(piece);
            env.Add(part.Name.Trim(), piece.Type);
            locals.Add(part.Name.Trim());
        }

        var answer = Piece(function.Formula);
        return (parts, answer, env.Chance != null);
    }

    /// <summary>The type a function's formula gives, and whether it asks chance (<see cref="FormulaSchema.Told"/>, which keeps it).</summary>
    internal static (FormulaType Gives, bool Chance) AnswerType(GameFunction function, FormulaSchema schema)
    {
        var (_, answer, chance) = PiecesOf(function, schema);
        return (answer.Type, chance);
    }

    /// <summary>What is known while a formula's types are told: the game, the named values in reach, what was found.</summary>
    private sealed partial class TypeEnv
    {
        private readonly List<(string Name, FormulaType Type)> _locals = new();

        public TypeEnv(FormulaSchema schema) => Schema = schema;

        public FormulaSchema Schema { get; }
        public List<string> Problems { get; } = new();
        public bool InFunction { get; init; }

        /// <summary>The table whose formula column is being told (what "row" means); null: none.</summary>
        public GameTable? RowTable { get; init; }

        /// <summary>v0.51: the words the rule the formula is in gives (moved, changed); null: not known here, nothing is said.</summary>
        public Card_Game_Engine.Engine.Running.RuleWords? Words { get; init; }

        /// <summary>v0.53: a step's Variable box: the whole formula may give a variable itself (lane.Damage).</summary>
        public bool VariableBox { get; init; }

        /// <summary>v0.53: the parts that give a player's, side's or card's variable read from a column (name: the column).</summary>
        private readonly Dictionary<Node, (string Name, string? Whose)> _variables = new(ReferenceEqualityComparer.Instance);

        /// <summary>v0.53: those of them followed by .of(...), which says whose value is read.</summary>
        private readonly HashSet<Node> _whoseSaid = new(ReferenceEqualityComparer.Instance);

        private static bool IsVariable(FormulaType type) =>
            type.Kind == FormulaKind.Variable || (type.Kind == FormulaKind.List && type.Item?.Kind == FormulaKind.Variable);

        /// <summary>
        /// v0.53: once a formula's types are told: a player's, side's or card's variable read from a column that no
        /// .of(...) follows is a problem (but in a Variable box, where the whole formula may be the variable).
        /// </summary>
        public void Finish(Node root)
        {
            foreach (var (node, (name, whose)) in _variables)
                if (!_whoseSaid.Contains(node) && !(VariableBox && ReferenceEquals(node, root)))
                    Problems.Add(VariableColumns.SayWhose(name, whose switch
                    {
                        "side" => VariableScopeEnum.Team,
                        "card" => VariableScopeEnum.Card,
                        _ => VariableScopeEnum.Player,
                    }));
            _variables.Clear();
            _whoseSaid.Clear();
        }

        public void Add(string name, FormulaType type) => _locals.Add((name, type));

        public FormulaType Local(string name)
        {
            for (var i = _locals.Count - 1; i >= 0; i--)
                if (string.Equals(_locals[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return _locals[i].Type;
            return FormulaType.Unknown;
        }

        /// <summary>A part's type where a typed value goes (before a dot, as a function's input).</summary>
        public FormulaType Typed(Node node) => node.Infer(this);

        /// <summary>total(c => ..., ...), adds(c => ..., ...): each card named, and what it gives must be a number.</summary>
        public FormulaType EachCard(Lambda each, string by)
        {
            var gives = Each(each, FormulaType.Card);
            if (gives.Kind is FormulaKind.Card or FormulaKind.List or FormulaKind.Team or FormulaKind.Player or FormulaKind.Row)
                Problems.Add($"{by}({each.Item} => ...) needs a number for each card, and it gives {gives.Words}: say what of it, e.g. {each.Item}.Points.");
            return FormulaType.Unknown;
        }

        /// <summary>game.Name (v0.50): one of the game's own variables (a player's, a side's or a card's is told how to write).</summary>
        public FormulaType OfGameVariable(string name)
        {
            if (Schema.Variables.FirstOrDefault(v => string.Equals(v.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) is not { } def)
            {
                if (Card_Game_Engine.Engine.Timers.TimerDefinition.Named(Schema.Timers, name) is { } timer) // v0.60
                {
                    if (timer.Each) Problems.Add(Reference.EachHasOne(timer));
                    return FormulaType.Timer;
                }

                // Not there at all: Check() names it (with "Did you mean"); a column or a card's variable is said here
                if (Schema.Column(name) is { } column && Schema.Tables.FirstOrDefault(t => t.Columns.Contains(column)) is { } table)
                    Problems.Add($"game.{name}: {column.Name.Trim()} is a column of {table.Name.Trim()}: write tables.{table.Name.Trim()}.{column.Name.Trim()} " +
                                 $"(every row), me.{column.Name.Trim()} or row.{column.Name.Trim()}.");
                else if (Schema.Variable(name) is { } card)
                    Problems.Add($"game.{name}: {card.Name.Trim()} belongs to each card: write this.{card.Name.Trim()} or cell(17).top.{card.Name.Trim()}.");
                return FormulaType.Unknown;
            }

            if (def.Scope != VariableScopeEnum.Game) Problems.Add(Reference.NotOfTheGame(def));
            return DefType(def);
        }

        /// <summary>"row": a row of the table whose formula column this is.</summary>
        public FormulaType OfRow()
        {
            if (InFunction) Problems.Add("\"row\" has no meaning inside a function: give the function what it needs of the row as an input.");
            return FormulaType.RowOf(RowTable?.Name);
        }

        /// <summary>tables.Seats: every row of the table.</summary>
        public FormulaType OfTable(string name)
        {
            if (Schema.Table(name) is { } table) return FormulaType.ListOf(FormulaType.RowOf(table.Name));
            Problems.Add($"There is no table named \"{name}\"." +
                         (Schema.Tables.Count > 0 ? $" Tables: {string.Join(", ", Schema.Tables.Select(t => t.Name.Trim()))}." : "") +
                         Names.CloseNames.DidYouMean(name, Schema.Tables.Select(t => t.Name.Trim())));
            return FormulaType.ListOf(FormulaType.RowOf(null));
        }

        /// <summary>What each item gives: the body's type with the item named.</summary>
        public FormulaType Each(Lambda each, FormulaType item)
        {
            _locals.Add((each.Item, item));
            try
            {
                return Typed(each.Body);
            }
            finally
            {
                _locals.RemoveAt(_locals.Count - 1);
            }
        }

        public FormulaType Misplaced(Lambda each)
        {
            Problems.Add(each.Misplaced);
            Each(each, FormulaType.Unknown);
            return FormulaType.Unknown;
        }

        public void NeedsNumber(Node node, string by)
        {
            var type = node.Infer(this);
            if (type.Kind is FormulaKind.Card or FormulaKind.Team or FormulaKind.Row or FormulaKind.Timer || (type.Kind == FormulaKind.List && node is not Reference))
                Problems.Add($"\"{by}\" needs a number, and it is given {type.Words}: say what of it, e.g. " +
                             $"{(type.Kind == FormulaKind.Timer ? "game.Turn_Clock.left" : type.Kind == FormulaKind.List ? "list.count" : type.Kind == FormulaKind.Card ? "card.rank" : type.Kind == FormulaKind.Row ? "row.Score" : "team.Score")}.");
        }

        public void NeedsYesNo(Node node, string by)
        {
            var type = node.Infer(this);
            if (type.Kind is FormulaKind.Card or FormulaKind.Row or FormulaKind.Timer || (type.Kind == FormulaKind.List && node is not Reference))
                Problems.Add($"\"{by}\" needs yes/no, and it is given {type.Words}: ask something of it, e.g. " +
                             $"{(type.Kind == FormulaKind.Timer ? "game.Turn_Clock.running" : type.Kind == FormulaKind.List ? "list.count > 0" : "card.rank = 7")}.");
        }

        /// <summary>One of the game's own functions asked: the right number of values, each of a type its input takes.</summary>
        public FormulaType OfCall(string name, IReadOnlyList<Node> args)
        {
            var given = args.Select(a => a is Lambda each ? Misplaced(each) : Typed(a)).ToList();
            if (Schema.Function(name) is not { } function)
            {
                Problems.Add(UnknownFunction(name, Schema.FunctionNames));
                return FormulaType.Unknown;
            }

            if (given.Count != function.Inputs.Count)
                Problems.Add($"{function.Signature()} takes {function.Inputs.Count} value{(function.Inputs.Count == 1 ? "" : "s")}, and it is given {given.Count}.");
            for (var i = 0; i < Math.Min(given.Count, function.Inputs.Count); i++)
                if (FormulaType.Parse(function.Inputs[i].Type) is { } wanted && !wanted.Takes(given[i]))
                    Problems.Add($"{function.Signature()}: \"{function.Inputs[i].Name.Trim()}\" takes {wanted.Words}, and it is given {given[i].Words}.");
            var (gives, chance) = Schema.Told(function);
            if (chance) Chance ??= $"{function.Name.Trim()}()";
            return gives;
        }

        /// <summary>What is asked after a dot: it must be something that kind of value has.</summary>
        public FormulaType OfMember(Node member, Node on, string name, string key, IReadOnlyList<Node> args)
        {
            var type = OfMemberType(on, name, key, args);
            if (IsVariable(type))
                _variables.TryAdd(member, (name, type.Kind == FormulaKind.List ? type.Item!.Of : type.Of));
            return type;
        }

        private FormulaType OfMemberType(Node on, string name, string key, IReadOnlyList<Node> args)
        {
            // A plain word before a dot is a player's or a side's name (North.Score), else it has nothing after a dot:
            // said where it is written, not found only by a bot game
            if (on is Literal { Value: { Number: null, Bool: null } word } && word.Text is { } text)
            {
                if (Schema.Players.Any(p => Names.OneName.SameWords(p, text))) return OfValue(FormulaType.Player, name, key, args);
                if (Schema.Teams.Any(t => Names.OneName.SameWords(t, text))) return OfValue(FormulaType.Team, name, key, args);
                foreach (var arg in args) Typed(arg);
                var table = Schema.Table(text);
                var variable = Schema.Variables.FirstOrDefault(v => string.Equals(v.Name.Trim(), text.Trim(), StringComparison.OrdinalIgnoreCase));
                Problems.Add($"\"{text}.{name}\": \"{text}\" is not a player's or a side's name, so nothing is asked of it after a dot." +
                             (table != null ? $" For every row of the table write tables.{table.Name.Trim()}.{name}."
                                 : variable != null ? $" For the variable write game.{variable.Name.Trim()}.{name}."
                                 : Schema.Players.Count > 0 ? $" Players: {string.Join(", ", Schema.Players.Select(Names.OneName.AsWritten))}." +
                                                              Names.CloseNames.DidYouMean(text, Schema.Players.Concat(Schema.Teams).Select(Names.OneName.AsWritten))
                                 : ""));
                return FormulaType.Unknown;
            }

            var of = Typed(on);
            if (key == "of" && IsVariable(of)) _whoseSaid.Add(on);
            if (key == "random" && args.Count == 0 && on is Call { Name: "list", Parts.Count: 0 }) Problems.Add(NothingToChoose);
            return OfValue(of, name, key, args);
        }

        /// <summary>What is asked after the dot of a value of a type.</summary>
        private FormulaType OfValue(FormulaType of, string name, string key, IReadOnlyList<Node> args)
        {
            if (of.Kind == FormulaKind.List) return OfList(of.Item ?? FormulaType.Unknown, name, key, args);
            // (v0.51, note 33: a player too, going round the seats: me.next is the other player of two)
            if (of.Kind is FormulaKind.Row or FormulaKind.Player && key is "next" or "previous")
            {
                var what = of.Kind == FormulaKind.Row ? "rows" : "seats";
                if (args.Count > 1) Problems.Add($".{name}() takes one number at most: how many {what} further, e.g. {(of.Kind == FormulaKind.Row ? "row" : "me")}.{key}(2).");
                foreach (var arg in args) NeedsNumber(arg, name);
                return of;
            }

            // v0.53: a player's, side's or card's variable read from a Variable column: .of(whose) gives its value
            if (of.Kind == FormulaKind.Variable) return OfVariable(of, name, key, args);
            if (key == "of" && of.Kind != FormulaKind.Unknown)
            {
                foreach (var arg in args) { if (arg is Lambda each) Misplaced(each); else Typed(arg); }
                Problems.Add($".of() says whose value of a variable is read: it comes after a Variable column holding a player's, side's or card's " +
                             $"variable (lane.Damage.of(lane.Player)), and here it is asked of {of.Words}" +
                             (of.Kind is FormulaKind.Player or FormulaKind.Team or FormulaKind.Card ? "." : " (a game variable has one value: leave .of() out)."));
                return FormulaType.Unknown;
            }

            // v0.61: here.up, here.path(left, until c => ...), here.row (the game's own column of that name comes first)
            if (of.Kind == FormulaKind.Cell && Schema.Keyed(name, ColumnTypeEnum.Cell, ColumnTypeEnum.Cells) == null &&
                Member.InferPlace(this, name, key, args) is { } place)
                return place;

            foreach (var arg in args)
            {
                if (arg is Lambda each) Each(each, FormulaType.Unknown);
                else Typed(arg);
            }

            FormulaType No(string what)
            {
                Problems.Add($"{what} has no \".{name}\"." +
                             (of.Kind == FormulaKind.Card && CardBuiltIns.Find(name) != null ? $" This game switched the card variable {name} off." : "") +
                             $" {what} has: {Schema.Has(of.Kind)}." + Names.CloseNames.DidYouMean(name, Schema.Has(of.Kind).Split(", ")));
                return FormulaType.Unknown;
            }

            FormulaType Column(TableColumn column) => column.IsList ? FormulaType.ListOf(ColumnType(column)) : ColumnType(column);

            switch (of.Kind)
            {
                case FormulaKind.Unknown:
                    // (v0.61: a list, as far as can be told: only a name of the game's own would be something else)
                    if (key == "random" && !Schema.Variables.Any(v => Names.OneName.SameWords(v.Name, name)) && Schema.Tables.All(t => t.Column(name) == null)) Chance ??= ".random";
                    return FormulaType.Unknown;
                case FormulaKind.Card:
                    return Schema.Owned(name, VariableScopeEnum.Card) is { } ofCard ? DefType(ofCard)
                        : key == "cell" ? FormulaType.Cell
                        : No("A card");
                case FormulaKind.Cell:
                    return key == "cards" ? FormulaType.ListOf(FormulaType.Card)
                        : key == "top" ? FormulaType.Card
                        : key == "count" ? FormulaType.Number // v0.51: a pile answers how many (note 32)
                        : Schema.Keyed(name, ColumnTypeEnum.Cell, ColumnTypeEnum.Cells) is { } ofCell ? Column(ofCell)
                        : No("A cell");
                case FormulaKind.Player:
                    return Schema.Owned(name, VariableScopeEnum.Player, VariableScopeEnum.Team) is { } ofPlayer ? DefType(ofPlayer)
                        : key == "name" ? FormulaType.Text
                        : key == "team" ? FormulaType.Team
                        : Schema.Timers.FirstOrDefault(t => t.Each && string.Equals(t.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) != null ? FormulaType.Timer // v0.60
                        : Schema.Keyed(name, ColumnTypeEnum.Player, ColumnTypeEnum.Players) is { } playerColumn ? Column(playerColumn)
                        : No("A player");
                case FormulaKind.Team:
                    return Schema.Owned(name, VariableScopeEnum.Team) is { } ofTeam ? DefType(ofTeam)
                        : key == "name" ? FormulaType.Text
                        : key == "players" ? FormulaType.ListOf(FormulaType.Player)
                        : Schema.Keyed(name, ColumnTypeEnum.Team) is { } teamColumn ? Column(teamColumn)
                        : No("A team");
                case FormulaKind.Timer: // v0.60
                    return key switch { "left" => FormulaType.Number, "running" => FormulaType.YesNo, "player" => FormulaType.Player, _ => No("A timer") };
                case FormulaKind.Row:
                {
                    if (of.Of == null || Schema.Table(of.Of) is not { } table) return FormulaType.Unknown;
                    if (table.Column(name) is { } column) return Column(column);
                    Problems.Add($"A row of {table.Name.Trim()} has no \".{name}\". It has: " +
                                 string.Join(", ", table.Columns.Select(c => c.Name.Trim()).Append("next").Append("previous")) + "." +
                                 Names.CloseNames.DidYouMean(name, table.Columns.Select(c => c.Name.Trim())));
                    return FormulaType.Unknown;
                }
                default:
                    Problems.Add($"\".{name}\" is asked of {of.Words}, and only a list, a card, a cell, a row, a player or a side has something after a dot." +
                                 ((key is "cards" or "top" || Ways.Has(key)) && of.Kind == FormulaKind.Number ? $" For a cell by its number write cell(17).{key}." : ""));
                    return FormulaType.Unknown;
            }
        }

        /// <summary>v0.53: lane.Damage.of(lane.Player): whose value, a player (a side: a side or a player; a card: a card).</summary>
        private FormulaType OfVariable(FormulaType of, string name, string key, IReadOnlyList<Node> args)
        {
            var given = args.Select(a => a is Lambda each ? Misplaced(each) : Typed(a)).ToList();
            if (key != "of") return FormulaType.Unknown; // (said once, when the formula is told: say whose first)
            var whose = of.Of ?? "player";
            if (given.Count != 1)
                Problems.Add($".of() takes one value: whose {whose}'s value to read, e.g. .of({(whose == "card" ? "this" : "me")}).");
            else if (whose == "card" ? !FormulaType.Card.Takes(given[0])
                     : whose == "side" ? !FormulaType.Team.Takes(given[0]) && !FormulaType.Player.Takes(given[0])
                     : !FormulaType.Player.Takes(given[0]))
                Problems.Add($".of() of a {whose}'s variable takes {(whose == "card" ? "a card" : whose == "side" ? "a side or a player" : "a player")}, " +
                             $"and it is given {given[0].Words}.");
            return of.Item ?? FormulaType.Unknown;
        }

        private FormulaType OfList(FormulaType item, string name, string key, IReadOnlyList<Node> args)
        {
            var list = FormulaType.ListOf(item);
            bool Hard(FormulaType type) => type.Kind is FormulaKind.Card or FormulaKind.List or FormulaKind.Team;

            // The named item's answer, or null when there is none ("where(5)")
            FormulaType? Body(FormulaKind? needs = null)
            {
                if (args.Count != 1 || args[0] is not Lambda each)
                {
                    foreach (var arg in args) Typed(arg);
                    Problems.Add($".{name}() names each item and says what to work out for it, e.g. .{name}(c => c.rank{(needs == FormulaKind.YesNo ? " > 5" : "")}).");
                    return null;
                }

                var gives = Each(each, item);
                if (needs != null && (Hard(gives) || (needs == FormulaKind.Number && gives.Kind == FormulaKind.Player)))
                    Problems.Add($".{name}({each.Item} => ...) needs {(needs == FormulaKind.YesNo ? "yes/no" : "a number")} for each item, and it gives {gives.Words}.");
                return gives;
            }

            FormulaType? Value()
            {
                if (args.Count == 1 && args[0] is not Lambda) return Typed(args[0]);
                foreach (var arg in args) { if (arg is Lambda each) Misplaced(each); else Typed(arg); }
                Problems.Add($".{name}() takes one value, e.g. .{name}({(key is "at" or "take" or "skip" ? "2" : "x")}).");
                return null;
            }

            void None()
            {
                if (args.Count == 0) return;
                foreach (var arg in args) { if (arg is Lambda each) Each(each, item); else Typed(arg); }
                Problems.Add($".{name} takes nothing between brackets.");
            }

            void Fits(FormulaType? given)
            {
                if (given != null && !item.Takes(given) && !list.Takes(given))
                    Problems.Add($".{name}() is asked of {list.Words}, and it is given {given.Words}.");
            }

            switch (key)
            {
                case "count":
                    if (args.Count > 0) Body(FormulaKind.YesNo);
                    return FormulaType.Number;
                case "first" or "last":
                    None();
                    return item;
                case "at":
                    if (Value() is { } at && Hard(at)) Problems.Add($".at() takes a number, and it is given {at.Words}.");
                    return item;
                case "has":
                    Fits(Value());
                    return FormulaType.YesNo;
                case "where":
                    Body(FormulaKind.YesNo);
                    return list;
                case "find":
                    Body(FormulaKind.YesNo);
                    return item;
                case "any" or "all":
                    Body(FormulaKind.YesNo);
                    return FormulaType.YesNo;
                case "map":
                    return FormulaType.ListOf(Body() ?? FormulaType.Unknown);
                case "sum" or "max" or "min":
                    if (args.Count > 0) Body(FormulaKind.Number);
                    else if (Hard(item) || item.Kind == FormulaKind.Player)
                        Problems.Add($".{name} needs numbers, and the list holds {(item.Kind == FormulaKind.List ? "lists" : item.Words.Replace("a ", "") + "s")}: say what of each, e.g. .{name}(c => c.rank).");
                    return FormulaType.Number;
                case "sort":
                    if (args.Count > 0) Body(FormulaKind.Number);
                    else if (Hard(item))
                        Problems.Add(".sort needs to know by what, e.g. .sort(c => c.rank).");
                    return list;
                case "distinct":
                    if (args.Count > 0) Body();
                    return list;
                case "reverse":
                    None();
                    return list;
                case "take" or "skip":
                    if (Value() is { } count && Hard(count)) Problems.Add($".{name}() takes a number, and it is given {count.Words}.");
                    return list;
                case "plus" or "without":
                    Fits(Value());
                    return list;
                case "flat":
                    None();
                    return item.Kind == FormulaKind.List ? item : list;
                case "random" when args.Count > 0 || !HoldsOwnRandom(item, name): // v0.61
                    Chance ??= ".random";
                    if (args.Count == 0) return item;
                    if (Value() is { } several && Hard(several)) Problems.Add($".random() takes how many to choose, and it is given {several.Words}.");
                    else if (args.Count == 1 && FixedNumber(args[0]) is { } written && ManyProblem(written) is { } wrong) Problems.Add(wrong);
                    return list;
                case "cards":
                    None();
                    if (item.Kind is not (FormulaKind.Cell or FormulaKind.Number or FormulaKind.Unknown))
                        Problems.Add($".cards is asked of a cell or a list of cells, and this is {list.Words}.");
                    return FormulaType.ListOf(FormulaType.Card);
                default:
                {
                    // v0.50: asked of every item (game.players.Score); the lists each gives are put together
                    var each = OfValue(item, name, key, args);
                    return each.Kind == FormulaKind.Unknown && item.Kind == FormulaKind.Unknown ? FormulaType.Unknown
                        : FormulaType.ListOf(each.Kind == FormulaKind.List ? each.Item ?? FormulaType.Unknown : each);
                }
            }
        }
    }
}

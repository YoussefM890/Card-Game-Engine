using System.Globalization;
using System.Text;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>A piece of code (v0.54) the engine cannot turn into the game: says what to write instead.</summary>
public sealed class CodeException : Exception
{
    public CodeException(string message) : base(message)
    {
    }
}

/// <summary>
/// What the formula converters must know about a game (v0.54, Create with AI writes code): its names with spaces,
/// its cells' names in code, and which bare names code writes differently.
/// </summary>
public sealed class FormulaCode
{
    /// <summary>The game's multi-word names (<see cref="Expression.MultiWordNames"/>).</summary>
    public IReadOnlyList<string>? Names { get; init; }

    /// <summary>Whether game.Name is a Cell variable, so game.Name = 12 names cell 12.</summary>
    public Func<string, bool> HoldsACell { get; init; } = _ => false;

    /// <summary>v0.61: whether a table found by cells has a column of this name (<see cref="FormulaCells.OwnColumn"/>).</summary>
    public Func<string, bool> OwnColumn { get; init; } = _ => false;

    /// <summary>A cell's name in code, by its number; null when it has none (the number stays).</summary>
    public Func<int, string?> CellName { get; init; } = _ => null;

    /// <summary>The number of the cell with this name in code; null when no cell has it.</summary>
    public Func<string, int?> CellNumber { get; init; } = _ => null;

    /// <summary>The identifier code uses for a player or a side ("Seat 1" is Seat_1); null for any other name.</summary>
    public Func<string, string?> Identifier { get; init; } = _ => null;

    /// <summary>The player's or side's name behind an identifier (Seat_1 is "Seat 1"); null for any other word.</summary>
    public Func<string, string?> NameOf { get; init; } = _ => null;

    /// <summary>Whether code writes this bare name in quotes (a choice: game.Phase == "Draw").</summary>
    public Func<string, bool> Quoted { get; init; } = _ => false;
}

public static partial class Expression
{
    /// <summary>Python's own words: a formula word or a game's name that is one gets a _ after it in code.</summary>
    private static readonly HashSet<string> PythonWords = new(StringComparer.Ordinal)
    {
        "None", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else", "except",
        "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "pass", "raise", "return",
        "try", "while", "with", "yield",
    };

    /// <summary>
    /// The formula as a Python expression (v0.54): = becomes ==, &lt;&gt; becomes !=, c =&gt; x becomes lambda c: x,
    /// if(c, a, b) becomes (a if c else b), a cell named by number gets its name in code, a player or side its
    /// identifier, a choice its quotes. Word for word otherwise, so <see cref="FromPython"/> gives the formula back.
    /// Throws ExpressionException when the text is not a formula (the caller keeps it as it is).
    /// </summary>
    /// <param name="isCell">The whole formula stands where a cell goes (a part of a cells setting).</param>
    public static string ToPython(string formula, FormulaCode game, bool isCell = false)
    {
        var cells = new FormulaCells { Names = game.Names, HoldsACell = game.HoldsACell, OwnColumn = game.OwnColumn, NewNumber = n => n, NewText = game.CellName };
        var named = MoveCells(formula, cells, isCell, new List<string>());
        var quoted = QuoteKnownNames(named, game.Names);
        var tokens = Tokenize(quoted);
        var parser = new Parser(tokens, quoted);
        parser.ParseExpression();
        parser.ExpectEnd();

        var locals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i + 1 < tokens.Count; i++)
            if (tokens[i].Kind == TokenKind.Word && tokens[i + 1].Kind == TokenKind.Arrow)
                locals.Add(tokens[i].Text);

        var pieces = new List<(string Text, char Kind)>();
        Write(0, tokens.Count);
        return Join(pieces);

        // Kinds: w word, k keyword, n number, t text, o operator, u unary minus, ( ) , .
        void Write(int from, int to)
        {
            for (var i = from; i < to; i++)
            {
                var token = tokens[i];
                var previous = i > from ? tokens[i - 1] : null;
                var next = i + 1 < to ? tokens[i + 1] : null;
                switch (token.Kind)
                {
                    case TokenKind.Number:
                        pieces.Add((token.Text, 'n'));
                        break;
                    case TokenKind.Text:
                        pieces.Add(game.Identifier(token.Text) is { } id ? (id, 'w') : (InQuotes(token.Text), 't'));
                        break;
                    case TokenKind.LParen:
                        pieces.Add(("(", '('));
                        break;
                    case TokenKind.RParen:
                        pieces.Add((")", ')'));
                        break;
                    case TokenKind.Comma:
                        pieces.Add((",", ','));
                        break;
                    case TokenKind.Dot:
                        pieces.Add((".", '.'));
                        break;
                    case TokenKind.Operator:
                        var unary = token.Text == "-" && (previous == null ||
                                                          previous.Kind is TokenKind.Operator or TokenKind.LParen or TokenKind.Comma or TokenKind.Arrow ||
                                                          previous is { Kind: TokenKind.Word } p && p.Text.ToLowerInvariant() is "and" or "or" or "not");
                        pieces.Add(unary ? ("-", 'u') : (token.Text switch { "=" => "==", "<>" => "!=", var op => op }, 'o'));
                        break;
                    case TokenKind.Word:
                        i = Word(i, to, previous, next);
                        break;
                    case TokenKind.Arrow:
                        throw new ExpressionException($"Unexpected \"=>\" in \"{formula}\".");
                }
            }
        }

        // Writes the word at i (and what belongs to it); gives the place of the last token it used
        int Word(int i, int to, Token? previous, Token? next)
        {
            var word = tokens[i].Text;
            var lower = word.ToLowerInvariant();
            var afterDot = previous?.Kind == TokenKind.Dot;
            var called = next?.Kind == TokenKind.LParen;
            if (next?.Kind == TokenKind.Arrow)
            {
                pieces.Add(($"lambda {Plain(word)}:", 'k'));
                return i + 1;
            }

            // v0.61: until c => ... is until=lambda c: ... (while is Python's own word, so while_=)
            if (!afterDot && lower is "until" or "while" && i + 2 < to && next?.Kind == TokenKind.Word && tokens[i + 2].Kind == TokenKind.Arrow)
            {
                pieces.Add(($"{Plain(lower)}=lambda {Plain(next.Text)}:", 'k'));
                return i + 2;
            }

            if (!afterDot && !called && lower is "and" or "or" or "not")
            {
                pieces.Add((lower, 'k'));
                return i;
            }

            if (!afterDot && called && lower == "if" && Closing(i + 1, to) is { } end && Parts(i + 2, end) is { Count: 3 } parts)
            {
                pieces.Add(("(", '('));
                Write(parts[1].From, parts[1].To);
                pieces.Add(("if", 'k'));
                Write(parts[0].From, parts[0].To);
                pieces.Add(("else", 'k'));
                Write(parts[2].From, parts[2].To);
                pieces.Add((")", ')'));
                return end;
            }

            // cell(Stock).top reads better as Stock.top; cell(Stock) alone stays, so a list of cells stays cells
            if (!afterDot && lower == "cell" && i + 4 < to && tokens[i + 1].Kind == TokenKind.LParen &&
                tokens[i + 2].Kind == TokenKind.Word && game.CellNumber(tokens[i + 2].Text) != null &&
                tokens[i + 3].Kind == TokenKind.RParen && tokens[i + 4].Kind == TokenKind.Dot)
            {
                pieces.Add((tokens[i + 2].Text, 'w'));
                return i + 3;
            }

            if (!afterDot && !called && !locals.Contains(word))
            {
                if (game.Identifier(word) is { } id)
                {
                    pieces.Add((id, 'w'));
                    return i;
                }

                if (next?.Kind != TokenKind.Dot && !IsEngineWord(word) && game.CellNumber(word) == null && game.Quoted(word))
                {
                    pieces.Add((InQuotes(word), 't'));
                    return i;
                }
            }

            pieces.Add((Plain(word), 'w'));
            return i;
        }

        // The place of the ) that closes the ( at open
        int? Closing(int open, int to)
        {
            var depth = 0;
            for (var i = open; i < to; i++)
            {
                if (tokens[i].Kind == TokenKind.LParen) depth++;
                else if (tokens[i].Kind == TokenKind.RParen && --depth == 0) return i;
            }

            return null;
        }

        // The arguments between from and to, split at the commas that are not inside brackets
        List<(int From, int To)> Parts(int from, int to)
        {
            var parts = new List<(int From, int To)>();
            var (depth, start) = (0, from);
            for (var i = from; i < to; i++)
            {
                if (tokens[i].Kind == TokenKind.LParen) depth++;
                else if (tokens[i].Kind == TokenKind.RParen) depth--;
                else if (tokens[i].Kind == TokenKind.Comma && depth == 0)
                {
                    parts.Add((start, i));
                    start = i + 1;
                }
            }

            parts.Add((start, to));
            return parts.Any(p => p.From == p.To) ? new List<(int From, int To)>() : parts;
        }
    }

    private static string Plain(string word) => PythonWords.Contains(word) ? word + "_" : word;

    private static string InQuotes(string text) => text.Contains('"') ? $"'{text}'" : $"\"{text}\"";

    private static string Join(List<(string Text, char Kind)> pieces)
    {
        var result = new StringBuilder();
        for (var i = 0; i < pieces.Count; i++)
        {
            var (text, kind) = pieces[i];
            if (i > 0)
            {
                var before = pieces[i - 1].Kind;
                var space = kind switch
                {
                    ')' or ',' or '.' => false,
                    '(' => before is not ('w' or '(' or '.' or 'u'),
                    _ => before is not ('(' or '.' or 'u'),
                };
                if (space) result.Append(' ');
            }

            result.Append(text);
        }

        return result.ToString();
    }

    /// <summary>
    /// The Python expression as a formula in the builder's language (v0.54): the other way of
    /// <see cref="ToPython"/>, and forgiving about Python habits the language has an equal for: True / False,
    /// len(x), x in [a, b], x in xs, a &lt;= x &lt;= b, a if c else b, any / all / sum / max / min over
    /// "... for c in xs if ...", a list in [ ], xs[0], %. Throws <see cref="CodeException"/>, saying what to write
    /// instead, for what it has none for.
    /// </summary>
    public static string FromPython(string python, FormulaCode game, bool isCell = false)
    {
        var reader = new PythonReader(python, game);
        var result = reader.Whole();
        return isCell && result.Cell is { } cell ? cell.ToString(CultureInfo.InvariantCulture) : result.Text;
    }

    /// <summary>Whether a call's argument at this place is a cell (the one knowledge: <see cref="Call.TakesCellAt"/>).</summary>
    private static bool TakesCellAt(string name, int index, int count)
    {
        var known = name.ToLowerInvariant();
        if (!Call.Known.Contains(known)) return false;
        var nothing = new Literal(ExprValue.Of(0));
        return new Call(known, Enumerable.Repeat<Node>(nothing, count).ToList()).TakesCellAt(index);
    }

    private sealed class PythonReader
    {
        private readonly record struct Tok(char Kind, string Text); // n number, s text, w word, o operator, e end

        /// <summary>A piece read: its formula, and what the piece around it needs to know.</summary>
        public sealed record Piece(string Text)
        {
            /// <summary>It is just a cell's name: a place that takes a cell by number writes this.</summary>
            public int? Cell { get; init; }

            /// <summary>A dot can follow it as it is.</summary>
            public bool Simple { get; init; }

            public bool Lambda { get; init; }
            public List<string>? Items { get; init; }
            public Loop? Loop { get; init; }
        }

        /// <summary>"what for item in list if test".</summary>
        public sealed record Loop(string What, string Item, string List, string? Test)
        {
            public string Kept => Test == null ? List : $"{List}.where({Item} => {Test})";
            public string AsList => What == Item ? Kept : $"{Kept}.map({Item} => {What})";
        }

        private readonly string _source;
        private readonly FormulaCode _game;
        private readonly List<Tok> _tokens = new();
        private readonly List<string> _locals = new();
        private int _pos;

        public PythonReader(string source, FormulaCode game)
        {
            (_source, _game) = (source, game);
            Tokenize();
        }

        private static readonly string[] Operators =
            { "**", "//", "==", "!=", "<=", ">=", "<>", "=>", "+", "-", "*", "/", "%", "(", ")", "[", "]", ",", ".", ":", "<", ">", "=" };

        private void Tokenize()
        {
            var i = 0;
            while (i < _source.Length)
            {
                var c = _source[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                }
                else if (char.IsDigit(c) || (c == '.' && i + 1 < _source.Length && char.IsDigit(_source[i + 1])))
                {
                    var start = i;
                    while (i < _source.Length && (char.IsDigit(_source[i]) || (_source[i] == '.' && i + 1 < _source.Length && char.IsDigit(_source[i + 1])))) i++;
                    _tokens.Add(new('n', _source[start..i]));
                }
                else if (c is '"' or '\'')
                {
                    var end = i + 1;
                    var text = new StringBuilder();
                    while (end < _source.Length && _source[end] != c)
                    {
                        if (_source[end] == '\\' && end + 1 < _source.Length) end++;
                        text.Append(_source[end++]);
                    }

                    if (end >= _source.Length) throw Problem("a text in quotes is missing its closing quote");
                    _tokens.Add(new('s', text.ToString()));
                    i = end + 1;
                }
                else if (char.IsLetter(c) || c == '_')
                {
                    var start = i;
                    while (i < _source.Length && (char.IsLetterOrDigit(_source[i]) || _source[i] == '_')) i++;
                    var word = _source[start..i];
                    if (i < _source.Length && _source[i] is '"' or '\'' && word.ToLowerInvariant() is "f" or "r" or "b" or "rf" or "fr")
                        throw Problem("a formula takes plain text in quotes, not an f-string: join values in a message's { } instead");
                    _tokens.Add(new('w', word));
                }
                else if (Operators.FirstOrDefault(o => string.CompareOrdinal(_source, i, o, 0, o.Length) == 0) is { } op)
                {
                    _tokens.Add(new('o', op));
                    i += op.Length;
                }
                else
                {
                    throw Problem($"\"{c}\" is not something a formula can say");
                }
            }

            _tokens.Add(new('e', ""));
        }

        private CodeException Problem(string what) => new($"In \"{_source}\": {what}.");

        private Tok Peek => _tokens[_pos];
        private bool IsOp(string op) => Peek is { Kind: 'o' } t && t.Text == op;
        private bool IsWord(string word) => Peek is { Kind: 'w' } t && t.Text == word;
        private bool NextIsWord(string word) => _tokens[Math.Min(_pos + 1, _tokens.Count - 1)] is { Kind: 'w' } t && t.Text == word;

        private bool Take(string op)
        {
            if (!IsOp(op)) return false;
            _pos++;
            return true;
        }

        private bool TakeWord(string word)
        {
            if (!IsWord(word)) return false;
            _pos++;
            return true;
        }

        private void Expect(string op, string where)
        {
            if (!Take(op)) throw Problem($"{where} is missing its {op}");
        }

        private string Name(string what)
        {
            if (Peek.Kind != 'w') throw Problem($"{what} needs a name here");
            return _tokens[_pos++].Text;
        }

        /// <summary>A word as the formula writes it: from_ is from.</summary>
        private static string Unsuffixed(string word) =>
            word.Length > 1 && word[^1] == '_' && PythonWords.Contains(word[..^1]) ? word[..^1] : word;

        private static string Dotted(Piece piece) => piece.Simple ? piece.Text : $"({piece.Text})";

        public Piece Whole()
        {
            var piece = Expr();
            if (Peek.Kind != 'e') throw Problem($"\"{Peek.Text}\" was not expected there");
            if (piece.Lambda) throw Problem("a lambda only goes inside a list's brackets, e.g. cards.where(lambda c: c.Rank == Ace)");
            return piece;
        }

        /// <summary>As the formula's own reader: a limit, because a full stack ends the server (v0.54).</summary>
        private const int MostNested = 100;

        private int _nested;

        private Piece Nested(Func<Piece> read)
        {
            if (++_nested > MostNested) throw Problem($"there are more than {MostNested} parts inside each other: write it simpler");
            var piece = read();
            _nested--;
            return piece;
        }

        private Piece Expr() => Nested(OneExpression);

        private Piece OneExpression()
        {
            if (IsWord("lambda") || (Peek.Kind == 'w' && _tokens[_pos + 1] is { Kind: 'o', Text: "=>" }))
            {
                var arrow = !IsWord("lambda");
                if (!arrow) _pos++;
                var item = Name("lambda");
                if (IsOp(",")) throw Problem("a lambda takes one name: lambda c: ...");
                Expect(arrow ? "=>" : ":", "lambda");
                _locals.Add(item);
                try
                {
                    return new Piece($"{item} => {Expr().Text}") { Lambda = true };
                }
                finally
                {
                    _locals.RemoveAt(_locals.Count - 1);
                }
            }

            var value = Or();
            if (!IsWord("if")) return value;
            _pos++;
            var test = Or();
            if (!TakeWord("else")) throw Problem("\"a if test\" needs its else: a if test else b");
            var otherwise = Expr();
            if (otherwise.Lambda) throw Problem("a lambda cannot be the answer of an if");
            return new Piece($"if({test.Text}, {value.Text}, {otherwise.Text})") { Simple = true };
        }

        private Piece Or()
        {
            var left = And();
            while (TakeWord("or")) left = new Piece($"{left.Text} or {And().Text}");
            return left;
        }

        private Piece And()
        {
            var left = Not();
            while (TakeWord("and")) left = new Piece($"{left.Text} and {Not().Text}");
            return left;
        }

        private Piece Not() => IsWord("not") && !NextIsWord("in") && _pos++ >= 0 ? new Piece($"not {Nested(Not).Text}") : Comparison();

        private Piece Comparison()
        {
            var left = Sum();
            var tests = new List<string>();
            while (true)
            {
                string? op = null;
                if (Peek.Kind == 'o' && Peek.Text is "==" or "!=" or "<" or ">" or "<=" or ">=" or "=" or "<>")
                    op = _tokens[_pos++].Text switch { "==" => "=", "!=" => "<>", var same => same };
                else if (IsWord("in") && _pos++ >= 0) op = "in";
                else if (IsWord("not") && NextIsWord("in") && (_pos += 2) >= 0) op = "not in";
                else if (IsWord("is"))
                    throw Problem("there is no \"is\": compare with = (==), and test a list with .count == 0");
                if (op == null) break;

                var right = Sum();
                if (op is "in" or "not in")
                {
                    var found = right.Items != null
                        ? right.Items.Count == 0 ? "No" : "(" + string.Join(" or ", right.Items.Select(item => $"{Number(left)} = {item}")) + ")"
                        : $"{Dotted(right)}.has({left.Text})";
                    tests.Add(op == "in" ? found : $"not {found}");
                }
                else
                {
                    tests.Add($"{Number(left)} {op} {Number(right)}");
                }

                left = right;
            }

            return tests.Count switch
            {
                0 => left,
                1 => new Piece(tests[0]),
                _ => new Piece("(" + string.Join(" and ", tests) + ")") { Simple = true },
            };

            // A cell compared is compared by its number (here = 12)
            static string Number(Piece piece) => piece.Cell is { } cell ? cell.ToString(CultureInfo.InvariantCulture) : piece.Text;
        }

        private Piece Sum()
        {
            var left = Product();
            while (Peek.Kind == 'o' && Peek.Text is "+" or "-")
            {
                var op = _tokens[_pos++].Text;
                left = new Piece($"{left.Text} {op} {Product().Text}");
            }

            return left;
        }

        private Piece Product()
        {
            var left = Unary();
            while (Peek.Kind == 'o' && Peek.Text is "*" or "/" or "%" or "//")
            {
                var op = _tokens[_pos++].Text;
                if (op == "//") throw Problem("there is no //: divide with / (a count of cards is rounded for you)");
                var right = Unary();
                left = op == "%" ? new Piece($"mod({left.Text}, {right.Text})") { Simple = true } : new Piece($"{left.Text} {op} {right.Text}");
            }

            return left;
        }

        private Piece Unary()
        {
            if (Take("-")) return new Piece($"-{Nested(Unary).Text}");
            if (Take("+")) return Nested(Unary);
            var value = Postfix();
            if (IsOp("**")) throw Problem("there is no **: multiply the value by itself");
            return value;
        }

        private Piece Postfix()
        {
            var value = Atom();
            while (true)
            {
                if (Take("."))
                {
                    var name = Unsuffixed(Name("a dot"));
                    value = IsOp("(")
                        ? new Piece($"{Dotted(value)}.{name}({string.Join(", ", Arguments(name, member: true))})") { Simple = true }
                        : new Piece($"{Dotted(value)}.{name}") { Simple = true };
                }
                else if (Take("["))
                {
                    var index = Expr();
                    if (IsOp(":")) throw Problem("there are no slices: use .take(n) and .skip(n)");
                    Expect("]", "[");
                    value = new Piece($"{Dotted(value)}.at({index.Text})") { Simple = true };
                }
                else
                {
                    return value;
                }
            }
        }

        private Piece Atom()
        {
            var token = _tokens[_pos++];
            switch (token.Kind)
            {
                case 'n':
                    return new Piece(token.Text) { Simple = true };
                case 's':
                    // a choice or a seat in quotes is the game's own name: written as the builder writes it, bare
                    return new Piece(IsOwnName(token.Text) ? token.Text : InQuotes(token.Text)) { Simple = true };
                case 'o' when token.Text == "(":
                {
                    var inner = Expr();
                    if (IsWord("for")) throw Problem("\"... for c in list\" goes inside any( ), all( ), sum( ), max( ), min( ) or [ ]");
                    Expect(")", "(");
                    if (inner.Lambda) throw Problem("a lambda only goes inside a list's brackets, e.g. cards.where(lambda c: c.Rank == Ace)");
                    // (a if c else b) is if(c, a, b): the brackets were Python's, the formula has its own
                    return inner.Text.StartsWith("if(", StringComparison.Ordinal) && inner.Simple ? inner : new Piece($"({inner.Text})") { Simple = true };
                }
                case 'o' when token.Text == "[":
                {
                    var items = new List<string>();
                    if (Take("]")) return new Piece("list()") { Simple = true, Items = items };
                    var first = Expr();
                    if (IsWord("for"))
                    {
                        var loop = LoopAfter(first);
                        Expect("]", "[");
                        return new Piece(loop.AsList) { Simple = true };
                    }

                    items.Add(Value(first));
                    while (Take(","))
                    {
                        if (IsOp("]")) break;
                        items.Add(Value(Expr()));
                    }

                    Expect("]", "[");
                    return new Piece($"list({string.Join(", ", items)})") { Simple = true, Items = items };
                }
                case 'w':
                    return Word(token.Text);
                default:
                    throw Problem(token.Kind == 'e' ? "it ends too early" : $"\"{token.Text}\" was not expected there");
            }
        }

        private string Value(Piece piece) =>
            piece.Lambda ? throw Problem("a lambda only goes inside a list's brackets, e.g. cards.where(lambda c: c.Rank == Ace)") : piece.Text;

        private Piece Word(string word)
        {
            if (IsOp("(")) return Called(word);
            if (_locals.Contains(word)) return new Piece(word) { Simple = true };
            switch (word)
            {
                case "True":
                    return new Piece("Yes") { Simple = true };
                case "False":
                    return new Piece("No") { Simple = true };
                case "None":
                    throw Problem("there is no None: an empty list has .count == 0, and a variable is emptied by setting it to nothing");
                case "for" or "while" or "import" or "def" or "class" or "return" or "yield" or "await" or "global":
                    throw Problem($"\"{word}\" is Python, not a formula: a formula is one value worked out from the game");
            }

            if (_game.CellNumber(word) is { } cell)
                return new Piece($"cell({cell.ToString(CultureInfo.InvariantCulture)})") { Simple = true, Cell = cell };
            if (_game.NameOf(word) is { } name)
                return new Piece(IsPlainWord(name) || IsKnownName(name) ? name : InQuotes(name)) { Simple = true };
            return new Piece(Unsuffixed(word)) { Simple = true };
        }

        private bool IsKnownName(string name) => _game.Names?.Contains(name, StringComparer.OrdinalIgnoreCase) == true;

        private bool IsOwnName(string text) =>
            (_game.Quoted(text) || _game.Identifier(text) != null) && (IsPlainWord(text) || IsKnownName(text)) && !IsEngineWord(text);

        private static bool IsPlainWord(string name) => name.Length > 0 && name.All(c => char.IsLetterOrDigit(c) || c == '_') && !char.IsDigit(name[0]);

        private Piece Called(string word)
        {
            var name = Unsuffixed(word);
            if (name is "len" or "any" or "all" or "sum" or "max" or "min" or "list" or "sorted" or "set" or "tuple")
            {
                _pos++; // (
                Piece? first = null;
                if (!IsOp(")"))
                {
                    first = Expr();
                    if (IsWord("for"))
                    {
                        var loop = LoopAfter(first);
                        Expect(")", $"{name}(");
                        return new Piece(name switch
                        {
                            "any" or "all" => $"{loop.Kept}.{name}({loop.Item} => {loop.What})",
                            "max" or "min" => $"{loop.Kept}.{name}({loop.Item} => {loop.What})",
                            "sum" => $"{loop.AsList}.sum",
                            "len" => $"{loop.Kept}.count",
                            "sorted" => $"{loop.AsList}.sort",
                            "set" => $"{loop.AsList}.distinct",
                            _ => loop.AsList,
                        }) { Simple = true };
                    }

                    if (name == "len" && Take(")")) return new Piece($"{Dotted(first)}.count") { Simple = true };
                    if (name is "sorted" && Take(")")) return new Piece($"{Dotted(first)}.sort") { Simple = true };
                    if (name is "set" && Take(")")) return new Piece($"{Dotted(first)}.distinct") { Simple = true };
                    if (name is "tuple" && Take(")")) return first;
                    if (name is "any" or "all" or "len" or "sorted" or "set" or "tuple")
                        throw Problem(name is "any" or "all"
                            ? $"{name}( ) over a list is written list.{name}(lambda c: ...)"
                            : $"{name}( ) takes one list");
                }

                // max(a, b), min(a, b), sum(a, b), list(a, b): the formula's own (going on after the first: reading it
                // twice would double the work with every max( inside another)
                return new Piece($"{name}({string.Join(", ", ArgumentsFrom(name, member: false, first))})") { Simple = true };
            }

            return new Piece($"{name}({string.Join(", ", Arguments(name, member: false))})") { Simple = true };
        }

        /// <summary>A call's arguments, each as the formula writes it; the ( is next.</summary>
        private List<string> Arguments(string name, bool member)
        {
            _pos++; // (
            return ArgumentsFrom(name, member, null);
        }

        /// <summary>The arguments after the (, or after the first one when it was read already.</summary>
        private List<string> ArgumentsFrom(string name, bool member, Piece? first)
        {
            var pieces = new List<Piece>();
            if (first != null) pieces.Add(first);
            var more = (first == null || Take(",")) && !IsOp(")");
            while (more)
            {
                if (Peek.Kind == 'e') throw Problem($"{name}( is missing its )");
                // v0.61: path(up, until=lambda c: c.count > 0), down(while_=lambda c: ...); the = may be left out
                string? stop = null;
                if (Peek is { Kind: 'w', Text: "until" or "while" or "while_" } far &&
                    (_tokens[_pos + 1] is { Kind: 'o', Text: "=" } || _tokens[_pos + 1].Kind == 'w'))
                {
                    stop = Unsuffixed(far.Text);
                    _pos++;
                    Take("=");
                }

                // v0.61: go(up), path(up, left): a direction, also where a cell of the game is called so
                if (stop == null && member && Peek.Kind == 'w' && _tokens[_pos + 1] is { Kind: 'o', Text: "," or ")" } && Direction(name, Peek.Text) is { } direction)
                {
                    _pos++;
                    pieces.Add(new Piece(direction));
                    more = Take(",") && !IsOp(")");
                    continue;
                }

                var piece = Expr();
                if (stop != null && !piece.Lambda) throw Problem($"{stop} takes a question about each cell: {Plain(stop)}=lambda c: c.count > 0");
                if (stop != null) piece = new Piece($"{stop} {piece.Text}");
                if (IsWord("for"))
                    throw Problem("\"... for c in list\" goes inside any( ), all( ), sum( ), max( ), min( ) or [ ]");
                pieces.Add(piece);
                more = Take(",") && !IsOp(")");
            }

            Expect(")", $"{name}(");
            return pieces.Select((piece, i) => !member && piece.Cell is { } cell && TakesCellAt(name, i, pieces.Count)
                ? cell.ToString(CultureInfo.InvariantCulture)
                : piece.Text).ToList();
        }

        /// <summary>The direction (or "edge") a bare word is between the brackets of go(), path(), up()...; null: it is none there.</summary>
        private static string? Direction(string name, string word) =>
            LeadsOverTheBoard(name) && (Ways.AllOf(word).Any() || word.Equals(Ways.Edge, StringComparison.OrdinalIgnoreCase)) ? word.ToLowerInvariant() : null;

        /// <summary>"for item in list if test" after what was read; the "for" is next.</summary>
        private Loop LoopAfter(Piece what)
        {
            _pos++; // for
            var item = Name("for");
            if (IsOp(",")) throw Problem("\"for\" takes one name: for c in list");
            if (!TakeWord("in")) throw Problem("\"for c\" needs its list: for c in list");
            var list = Dotted(Or());
            string? test = null;
            while (TakeWord("if"))
            {
                var one = Or().Text;
                test = test == null ? one : $"{test} and {one}";
            }

            if (IsWord("for")) throw Problem("one \"for\" at a time: use .flat for a list of lists");
            return new Loop(Value(what), item, list, test);
        }
    }
}

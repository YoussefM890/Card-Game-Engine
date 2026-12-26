using System.Globalization;
using System.Text;

namespace Card_Game_Engine.Engine.Code;

/// <summary>A problem with code (v0.54): its line, and what is wrong with what to write instead.</summary>
public sealed record CodeProblem(int Line, string Message)
{
    public override string ToString() => Line > 0 ? $"line {Line}: {Message}" : Message;
}

/// <summary>A refusal while reading code, at a line.</summary>
public sealed class CodeProblemException(int line, string message) : Exception(message)
{
    public int Line { get; } = line;
}

// ---------------------------------------------------------------- tokens

internal enum PyTok
{
    Name,
    Number,
    String,
    Op,
    Newline,
    Indent,
    Dedent,
    End,
}

/// <summary>A token: its kind, its text as written, where it is (line from 1, offsets into the code).</summary>
internal sealed record PyToken(PyTok Kind, string Text, int Line, int Start, int End)
{
    /// <summary>A string's prefix letters (f, r, b...), lower case.</summary>
    public string Prefix { get; init; } = "";

    /// <summary>A string's content as written between its quotes (escapes not worked out).</summary>
    public string Body { get; init; } = "";
}

// ---------------------------------------------------------------- the tree

/// <summary>A piece of an expression, with the tokens it covers (its code without comments: <see cref="PyParser.Source"/>).</summary>
internal abstract record PyNode
{
    public int First { get; init; }
    public int Last { get; init; }
    public int Line { get; init; }
}

internal sealed record PyName(string Id) : PyNode;

internal sealed record PyAttr(PyNode Value, string Name) : PyNode;

internal sealed record PyCall(PyNode Func, List<PyNode> Args, List<(string Name, PyNode Value)> Keywords) : PyNode
{
    /// <summary>The called name when it is a plain name (move_cards), else null.</summary>
    public string? Name => Func is PyName name ? name.Id : null;
}

internal enum PyConstKind
{
    Str,
    Num,
    True,
    False,
    None,
}

/// <summary>A text, a number, True, False or None. A text is already worked out (escapes); an f-string is <see cref="PyFString"/>.</summary>
internal sealed record PyConst(PyConstKind Kind, string Value) : PyNode;

/// <summary>An f-string: its pieces, plain text (escapes worked out) or the code inside { }.</summary>
internal sealed record PyFString(List<(bool IsCode, string Text)> Parts) : PyNode;

internal sealed record PyList(List<PyNode> Items) : PyNode;

internal sealed record PyTuple(List<PyNode> Items) : PyNode;

internal sealed record PyDict(List<(PyNode Key, PyNode Value)> Pairs) : PyNode;

internal sealed record PyLambda(List<string> Params, PyNode Body) : PyNode;

internal sealed record PyUnary(string Op, PyNode Operand) : PyNode;

/// <summary>Any other expression (a comparison, a sum, a comprehension...): only its code is used.</summary>
internal sealed record PyOther(string What) : PyNode;

internal abstract record PyStmt
{
    public int Line { get; init; }
}

internal sealed record PyExprStmt(PyNode Value) : PyStmt;

internal sealed record PyAssign(PyNode Target, string Op, PyNode Value) : PyStmt;

internal sealed record PyDef(string Name, List<(string Name, PyNode? Type)> Params, List<PyNode> Decorators, List<PyStmt> Body) : PyStmt;

internal sealed record PyIf(List<(PyNode? Test, List<PyStmt> Body, int Line)> Branches) : PyStmt;

internal sealed record PyFor(string Target, PyNode Iter, List<PyStmt> Body) : PyStmt;

/// <summary>v0.56: with at_the_same_time(): and its lines.</summary>
internal sealed record PyWith(PyNode What, List<PyStmt> Body) : PyStmt;

internal sealed record PyReturn(PyNode? Value) : PyStmt;

internal sealed record PyPass : PyStmt;

/// <summary>A statement Python has and a game does not (while, import, class...): refused where it is read.</summary>
internal sealed record PyRefused(string Keyword) : PyStmt;

// ---------------------------------------------------------------- reading

/// <summary>
/// v0.54: reads the Python the code form uses (and what a model plausibly writes around it) into a tree with
/// lines. It never runs anything. Problems are thrown as <see cref="CodeProblemException"/> with the line.
/// </summary>
internal sealed class PyParser
{
    private readonly string _code;
    private readonly List<PyToken> _tokens;
    private int _pos;

    public PyParser(string code)
    {
        _code = code.Replace("\r\n", "\n").Replace('\r', '\n');
        _tokens = Tokenize(_code);
    }

    public IReadOnlyList<PyToken> Tokens => _tokens;

    /// <summary>The code of a node as one line: its tokens as written, comments and line breaks left out.</summary>
    public string Source(PyNode node) => Source(node.First, node.Last);

    public string Source(int first, int last)
    {
        var result = new StringBuilder();
        for (var i = first; i <= last && i < _tokens.Count; i++)
        {
            var token = _tokens[i];
            if (token.Kind is PyTok.Newline or PyTok.Indent or PyTok.Dedent or PyTok.End) continue;
            if (result.Length > 0 && i > first && token.Start > _tokens[i - 1].End) result.Append(' ');
            result.Append(_equalsCompare.Contains(i) ? "==" : token.Text);
        }

        return result.ToString();
    }

    // ---------------------------------------------------------------- tokens

    private static readonly string[] Operators =
    {
        "**=", "//=", ">>=", "<<=", "...", "->", "**", "//", "==", "!=", "<=", ">=", "+=", "-=", "*=", "/=", "%=", ":=", "<>", "=>",
        "<<", ">>", "+", "-", "*", "/", "%", "(", ")", "[", "]", "{", "}", ",", ":", ".", ";", "@", "=", "<", ">", "~", "&", "|", "^", "!",
    };

    private static List<PyToken> Tokenize(string code)
    {
        var tokens = new List<PyToken>();
        var indents = new Stack<int>();
        indents.Push(0);
        var depth = 0;
        var line = 1;
        var i = 0;
        var atLineStart = true;

        while (i <= code.Length)
        {
            if (atLineStart && depth == 0)
            {
                // measure the indentation of a line that holds something
                var column = 0;
                var j = i;
                while (j < code.Length && code[j] is ' ' or '\t')
                {
                    column += code[j] == '\t' ? 4 - column % 4 : 1;
                    j++;
                }

                if (j >= code.Length)
                {
                    i = j;
                    break;
                }

                if (code[j] is '\n' or '#')
                {
                    // a blank or comment-only line: no indentation
                    while (j < code.Length && code[j] != '\n') j++;
                    if (j < code.Length) line++;
                    i = j + 1;
                    continue;
                }

                if (column > indents.Peek())
                {
                    indents.Push(column);
                    tokens.Add(new PyToken(PyTok.Indent, "", line, j, j));
                }
                else
                {
                    while (column < indents.Peek())
                    {
                        indents.Pop();
                        tokens.Add(new PyToken(PyTok.Dedent, "", line, j, j));
                    }

                    if (column != indents.Peek())
                        throw new CodeProblemException(line, "this line's indentation matches no line above it: indent a block by 4 spaces");
                }

                i = j;
                atLineStart = false;
            }

            if (i >= code.Length) break;
            var c = code[i];
            if (c is ' ' or '\t')
            {
                i++;
                continue;
            }

            if (c == '#')
            {
                while (i < code.Length && code[i] != '\n') i++;
                continue;
            }

            if (c == '\\' && i + 1 < code.Length && code[i + 1] == '\n')
            {
                i += 2;
                line++;
                continue;
            }

            if (c == '\n')
            {
                if (depth == 0)
                {
                    if (tokens.Count > 0 && tokens[^1].Kind is not (PyTok.Newline or PyTok.Indent or PyTok.Dedent))
                        tokens.Add(new PyToken(PyTok.Newline, "", line, i, i));
                    atLineStart = true;
                }

                line++;
                i++;
                continue;
            }

            // a string, with or without a prefix
            var prefixEnd = i;
            while (prefixEnd < code.Length && prefixEnd - i < 2 && char.IsLetter(code[prefixEnd]) && "rRbBfFuU".Contains(code[prefixEnd])) prefixEnd++;
            if (prefixEnd < code.Length && code[prefixEnd] is '"' or '\'')
            {
                var prefix = code[i..prefixEnd].ToLowerInvariant();
                var quote = code[prefixEnd];
                var triple = prefixEnd + 2 < code.Length && code[prefixEnd + 1] == quote && code[prefixEnd + 2] == quote;
                var open = triple ? 3 : 1;
                var start = prefixEnd + open;
                var j = start;
                var startLine = line;
                while (true)
                {
                    if (j >= code.Length)
                        throw new CodeProblemException(startLine, "a text in quotes has no closing quote");
                    if (code[j] == '\\' && j + 1 < code.Length)
                    {
                        if (code[j + 1] == '\n') line++;
                        j += 2;
                        continue;
                    }

                    if (code[j] == '\n')
                    {
                        if (!triple) throw new CodeProblemException(startLine, "a text in quotes ends at the end of its line: close the quote, or write \\n for a new line");
                        line++;
                    }

                    if (code[j] == quote && (!triple || (j + 2 < code.Length && code[j + 1] == quote && code[j + 2] == quote))) break;
                    j++;
                }

                var end = j + open;
                tokens.Add(new PyToken(PyTok.String, code[i..end], startLine, i, end) { Prefix = prefix, Body = code[start..j] });
                i = end;
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var j = i;
                while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] == '_')) j++;
                tokens.Add(new PyToken(PyTok.Name, code[i..j], line, i, j));
                i = j;
                continue;
            }

            if (char.IsDigit(c) || (c == '.' && i + 1 < code.Length && char.IsDigit(code[i + 1])))
            {
                var j = i;
                while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] is '.' or '_' ||
                                           (code[j] is '+' or '-' && j > i && code[j - 1] is 'e' or 'E' && !code[i..j].StartsWith("0x", StringComparison.OrdinalIgnoreCase))))
                    j++;
                tokens.Add(new PyToken(PyTok.Number, code[i..j], line, i, j));
                i = j;
                continue;
            }

            var op = Operators.FirstOrDefault(o => string.CompareOrdinal(code, i, o, 0, o.Length) == 0);
            if (op == null) throw new CodeProblemException(line, $"\"{c}\" is not something code can say here");
            if (op is "(" or "[" or "{") depth++;
            else if (op is ")" or "]" or "}") depth = Math.Max(0, depth - 1);
            tokens.Add(new PyToken(PyTok.Op, op, line, i, i + op.Length));
            i += op.Length;
        }

        if (tokens.Count > 0 && tokens[^1].Kind is not (PyTok.Newline or PyTok.Dedent))
            tokens.Add(new PyToken(PyTok.Newline, "", line, code.Length, code.Length));
        while (indents.Count > 1)
        {
            indents.Pop();
            tokens.Add(new PyToken(PyTok.Dedent, "", line, code.Length, code.Length));
        }

        tokens.Add(new PyToken(PyTok.End, "", line, code.Length, code.Length));
        return tokens;
    }

    // ---------------------------------------------------------------- statements

    private PyToken Peek => _tokens[_pos];
    private PyToken At(int offset) => _tokens[Math.Min(_pos + offset, _tokens.Count - 1)];
    private bool IsOp(string op) => Peek.Kind == PyTok.Op && Peek.Text == op;
    private bool IsName(string name) => Peek.Kind == PyTok.Name && Peek.Text == name;

    private PyToken Next() => _tokens[_pos++];

    private void Expect(string op, string what)
    {
        if (!IsOp(op)) throw Problem($"{what} needs \"{op}\" here{Found()}");
        _pos++;
    }

    private string Found() => Peek.Kind switch
    {
        PyTok.End => " (the code ends)",
        PyTok.Newline => " (the line ends)",
        PyTok.Indent or PyTok.Dedent => "",
        _ => $", not \"{Peek.Text}\"",
    };

    private CodeProblemException Problem(string message) => new(Peek.Line, message);

    /// <summary>
    /// How many brackets may lie inside each other, and how many dots and calls may follow one value: without a limit,
    /// code nested deep enough ends the whole server, because a full stack can't be caught. Blocks (if, for) have a
    /// smaller one: each is three levels of the game's file, which may be 64 deep.
    /// </summary>
    private const int MostNested = 100, MostAfter = 50, MostBlocks = 12;

    private int _nested, _blocks;

    private T Nested<T>(Func<T> read)
    {
        if (++_nested > MostNested) throw Problem($"there are more than {MostNested} brackets inside each other here: write it simpler");
        var result = read();
        _nested--;
        return result;
    }

    /// <summary>The whole code as statements.</summary>
    public List<PyStmt> Module()
    {
        var body = new List<PyStmt>();
        while (Peek.Kind != PyTok.End)
        {
            if (Peek.Kind is PyTok.Newline)
            {
                _pos++;
                continue;
            }

            if (Peek.Kind == PyTok.Indent) throw Problem("this line is indented, but nothing above it opens a block (def, if, for): start it at the left edge");
            if (Peek.Kind == PyTok.Dedent)
            {
                _pos++;
                continue;
            }

            body.AddRange(Statement());
        }

        return body;
    }

    private static readonly HashSet<string> Refused = new()
    {
        "while", "import", "from", "class", "try", "except", "finally", "with", "global", "nonlocal", "del", "raise", "assert", "break",
        "continue", "async", "await", "yield", "match",
    };

    private List<PyStmt> Statement()
    {
        var line = Peek.Line;
        if (IsOp("@") || IsName("def")) return new List<PyStmt> { Def() };
        if (IsName("if")) return new List<PyStmt> { If() };
        if (IsName("for")) return new List<PyStmt> { For() };
        if (IsName("with") && At(1) is { Kind: PyTok.Name, Text: "at_the_same_time" }) return new List<PyStmt> { With() };
        if (Peek.Kind == PyTok.Name && Refused.Contains(Peek.Text) && !(Peek.Text == "match" && At(1).Kind == PyTok.Op && At(1).Text is "=" or "."))
        {
            var keyword = Peek.Text;
            SkipStatement();
            return new List<PyStmt> { new PyRefused(keyword) { Line = line } };
        }

        if (IsName("elif") || IsName("else")) throw Problem($"\"{Peek.Text}\" needs an \"if\" just above it, at the same indentation");
        var statements = new List<PyStmt> { Simple() };
        while (IsOp(";"))
        {
            _pos++;
            if (Peek.Kind is PyTok.Newline or PyTok.End) break;
            statements.Add(Simple());
        }

        EndOfLine();
        return statements;
    }

    private void SkipStatement()
    {
        // a refused statement: skip its line and any block under it
        while (Peek.Kind is not (PyTok.Newline or PyTok.End)) _pos++;
        if (Peek.Kind == PyTok.Newline) _pos++;
        if (Peek.Kind != PyTok.Indent) return;
        var depth = 0;
        do
        {
            if (Peek.Kind == PyTok.Indent) depth++;
            else if (Peek.Kind == PyTok.Dedent) depth--;
            _pos++;
        } while (depth > 0 && Peek.Kind != PyTok.End);
    }

    private void EndOfLine()
    {
        if (Peek.Kind == PyTok.Newline)
        {
            _pos++;
            return;
        }

        if (Peek.Kind is PyTok.End or PyTok.Dedent) return;
        throw Problem($"the line goes on after a complete statement{Found()}: one statement per line");
    }

    private PyStmt Simple()
    {
        var line = Peek.Line;
        if (IsName("pass"))
        {
            _pos++;
            return new PyPass { Line = line };
        }

        if (IsName("return"))
        {
            _pos++;
            var value = Peek.Kind is PyTok.Newline or PyTok.End || IsOp(";") ? null : ExpressionList();
            return new PyReturn(value) { Line = line };
        }

        var target = ExpressionList();
        if (Peek.Kind == PyTok.Op && Peek.Text is "=" or "+=" or "-=" or "*=" or "/=" or ":")
        {
            var op = Next().Text;
            if (op == ":") // an annotation: x: int = 3
            {
                Expression();
                if (!IsOp("=")) return new PyExprStmt(target) { Line = line };
                _pos++;
                op = "=";
            }

            var value = ExpressionList();
            if (IsOp("=")) throw Problem("one = per line: a = b = c is two lines");
            return new PyAssign(target, op, value) { Line = line };
        }

        return new PyExprStmt(target) { Line = line };
    }

    private List<PyStmt> Block(string what)
    {
        Expect(":", what);
        if (Peek.Kind != PyTok.Newline)
        {
            // one line: if x: y
            var one = new List<PyStmt> { Simple() };
            while (IsOp(";"))
            {
                _pos++;
                if (Peek.Kind is PyTok.Newline or PyTok.End) break;
                one.Add(Simple());
            }

            EndOfLine();
            return one;
        }

        _pos++;
        if (Peek.Kind != PyTok.Indent) throw Problem($"the lines of {what} go under it, indented by 4 spaces");
        if (++_blocks > MostBlocks + 1) // (the rule itself is one)
            throw Problem($"there are more than {MostBlocks} ifs and fors inside each other here: write it simpler, with \"and\" or a rule of its own");
        _pos++;
        var body = new List<PyStmt>();
        while (Peek.Kind is not (PyTok.Dedent or PyTok.End))
        {
            if (Peek.Kind == PyTok.Newline)
            {
                _pos++;
                continue;
            }

            body.AddRange(Statement());
        }

        if (Peek.Kind == PyTok.Dedent) _pos++;
        _blocks--;
        return body;
    }

    private PyStmt Def()
    {
        var decorators = new List<PyNode>();
        while (IsOp("@"))
        {
            _pos++;
            decorators.Add(Expression());
            if (Peek.Kind != PyTok.Newline) throw Problem("a decorator (@when...) is alone on its line");
            _pos++;
            while (Peek.Kind == PyTok.Newline) _pos++;
        }

        var line = Peek.Line;
        if (!IsName("def")) throw Problem("@when(...) and the other decorators go just above a def");
        _pos++;
        if (Peek.Kind != PyTok.Name) throw Problem("def needs a name: def deal():");
        var name = Next().Text;
        Expect("(", "def");
        var parameters = new List<(string, PyNode?)>();
        while (!IsOp(")"))
        {
            if (Peek.Kind != PyTok.Name) throw Problem($"def {name}( takes names{Found()}");
            var parameter = Next().Text;
            PyNode? type = null;
            if (IsOp(":"))
            {
                _pos++;
                type = Expression();
            }

            if (IsOp("=")) throw Problem("a function's inputs have no default values");
            parameters.Add((parameter, type));
            if (!IsOp(",")) break;
            _pos++;
        }

        Expect(")", $"def {name}(");
        if (IsOp("->"))
        {
            _pos++;
            Expression();
        }

        var body = Block($"def {name}()");
        return new PyDef(name, parameters, decorators, body) { Line = line };
    }

    private PyStmt If()
    {
        var branches = new List<(PyNode?, List<PyStmt>, int)>();
        var line = Peek.Line;
        _pos++;
        var test = InCondition(Expression);
        branches.Add((test, Block("if"), line));
        while (IsName("elif") || IsName("else"))
        {
            var branchLine = Peek.Line;
            if (Next().Text == "elif")
            {
                var condition = InCondition(Expression);
                branches.Add((condition, Block("elif"), branchLine));
            }
            else
            {
                branches.Add((null, Block("else"), branchLine));
                break;
            }
        }

        return new PyIf(branches) { Line = line };
    }

    private PyStmt With()
    {
        var line = Peek.Line;
        _pos++;
        var what = Expression();
        return new PyWith(what, Block("with at_the_same_time()")) { Line = line };
    }

    private PyStmt For()
    {
        var line = Peek.Line;
        _pos++;
        if (Peek.Kind != PyTok.Name) throw Problem("for needs one name: for seat in Seats:");
        var target = Next().Text;
        if (IsOp(",")) throw Problem("for takes one name: for seat in Seats:");
        if (!IsName("in")) throw Problem($"for {target} needs \"in\" and a table: for {target} in Seats:");
        _pos++;
        var iter = Expression();
        var body = Block($"for {target} in ...");
        return new PyFor(target, iter, body) { Line = line };
    }

    // ---------------------------------------------------------------- expressions

    /// <summary>An expression, or several with commas between (a tuple).</summary>
    private PyNode ExpressionList()
    {
        var first = _pos;
        var item = Expression();
        if (!IsOp(",")) return item;
        var items = new List<PyNode> { item };
        while (IsOp(","))
        {
            _pos++;
            if (Peek.Kind is PyTok.Newline or PyTok.End || (Peek.Kind == PyTok.Op && Peek.Text is "=" or ")" or "]" or "}")) break;
            items.Add(Expression());
        }

        return new PyTuple(items) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    public PyNode Expression() => Nested(OneExpression);

    private PyNode OneExpression()
    {
        var first = _pos;
        if (IsName("lambda"))
        {
            _pos++;
            var parameters = new List<string>();
            while (!IsOp(":"))
            {
                if (Peek.Kind != PyTok.Name) throw Problem($"lambda takes names{Found()}");
                parameters.Add(Next().Text);
                if (!IsOp(",")) break;
                _pos++;
            }

            Expect(":", "lambda");
            var body = InCondition(Expression);
            return new PyLambda(parameters, body) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
        }

        var value = Or();
        if (IsName("if") && !AtStatementIf())
        {
            _pos++;
            Or();
            if (!IsName("else")) throw Problem("\"a if test\" needs its else: a if test else b");
            _pos++;
            Expression();
            return new PyOther("if") { First = first, Last = _pos - 1, Line = _tokens[first].Line };
        }

        return value;
    }

    // "x for x in y if z": the if of a comprehension is not a conditional expression
    private bool AtStatementIf() => _inComprehension > 0 && _comprehensionIf;

    /// <summary>Where a lone = sits in a condition (if game.X = 1:): read as ==, the meaning is not in doubt.</summary>
    private readonly HashSet<int> _equalsCompare = new();

    private int _conditions;

    private T InCondition<T>(Func<T> read)
    {
        _conditions++;
        try
        {
            return read();
        }
        finally
        {
            _conditions--;
        }
    }

    private int _inComprehension;
    private bool _comprehensionIf;

    private PyNode Or()
    {
        var first = _pos;
        var left = And();
        if (!IsName("or")) return left;
        while (IsName("or"))
        {
            _pos++;
            And();
        }

        return new PyOther("or") { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    private PyNode And()
    {
        var first = _pos;
        var left = Not();
        if (!IsName("and")) return left;
        while (IsName("and"))
        {
            _pos++;
            Not();
        }

        return new PyOther("and") { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    private PyNode Not()
    {
        var first = _pos;
        if (!IsName("not")) return Comparison();
        _pos++;
        var operand = Nested(Not);
        return new PyUnary("not", operand) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    private PyNode Comparison()
    {
        var first = _pos;
        var left = BitOr();
        var compared = false;
        while (true)
        {
            if (Peek.Kind == PyTok.Op && Peek.Text is "==" or "!=" or "<" or ">" or "<=" or ">=" or "<>")
                _pos++;
            else if (_conditions > 0 && IsOp("="))
                _equalsCompare.Add(_pos++);
            else if (IsName("in"))
                _pos++;
            else if (IsName("not") && At(1) is { Kind: PyTok.Name, Text: "in" })
                _pos += 2;
            else if (IsName("is"))
            {
                _pos++;
                if (IsName("not")) _pos++;
            }
            else break;

            compared = true;
            BitOr();
        }

        return compared ? new PyOther("compare") { First = first, Last = _pos - 1, Line = _tokens[first].Line } : left;
    }

    private PyNode BitOr() => Binary(Sum, "|", "&", "^", "<<", ">>");

    private PyNode Sum() => Binary(Product, "+", "-");

    private PyNode Product() => Binary(Unary, "*", "/", "%", "//", "@");

    private PyNode Binary(Func<PyNode> next, params string[] ops)
    {
        var first = _pos;
        var left = next();
        var any = false;
        while (Peek.Kind == PyTok.Op && ops.Contains(Peek.Text))
        {
            _pos++;
            next();
            any = true;
        }

        return any ? new PyOther("operation") { First = first, Last = _pos - 1, Line = _tokens[first].Line } : left;
    }

    private PyNode Unary()
    {
        var first = _pos;
        if (Peek.Kind == PyTok.Op && Peek.Text is "-" or "+" or "~")
        {
            var op = Next().Text;
            var operand = Nested(Unary);
            return new PyUnary(op, operand) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
        }

        var value = Power();
        return value;
    }

    private PyNode Power()
    {
        var first = _pos;
        var value = Postfix();
        if (!IsOp("**")) return value;
        _pos++;
        Nested(Unary);
        return new PyOther("power") { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    private PyNode Postfix()
    {
        var first = _pos;
        var value = Atom();
        for (var after = 0;; after++)
        {
            if (after > MostAfter) throw Problem($"more than {MostAfter} dots and calls follow each other here: write it simpler");
            if (IsOp("."))
            {
                _pos++;
                if (Peek.Kind != PyTok.Name) throw Problem($"a dot needs a name after it{Found()}");
                var name = Next().Text;
                value = new PyAttr(value, name) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
            }
            else if (IsOp("("))
            {
                value = Call(value, first);
            }
            else if (IsOp("["))
            {
                _pos++;
                if (!IsOp("]")) Slice();
                Expect("]", "[");
                value = new PyOther("index") { First = first, Last = _pos - 1, Line = _tokens[first].Line };
            }
            else
            {
                return value;
            }
        }
    }

    private void Slice()
    {
        if (!IsOp(":")) Expression();
        while (IsOp(":"))
        {
            _pos++;
            if (!IsOp("]") && !IsOp(":")) Expression();
        }

        while (IsOp(","))
        {
            _pos++;
            if (!IsOp("]")) Expression();
        }
    }

    /// <summary>A bracket at the current place that is never closed is told at its own line, not where the code ends.</summary>
    private void Closed()
    {
        var open = Peek;
        var depth = 0;
        for (var i = _pos; i < _tokens.Count; i++)
        {
            var token = _tokens[i];
            if (token.Kind != PyTok.Op) continue;
            if (token.Text is "(" or "[" or "{") depth++;
            else if (token.Text is ")" or "]" or "}" && --depth == 0) return;
        }

        var close = open.Text switch { "(" => ")", "[" => "]", _ => "}" };
        throw new CodeProblemException(open.Line, $"this {open.Text} is never closed with {close}");
    }

    private PyNode Call(PyNode func, int first)
    {
        Closed();
        _pos++; // (
        var args = new List<PyNode>();
        var keywords = new List<(string, PyNode)>();
        while (!IsOp(")"))
        {
            if (Peek.Kind == PyTok.End) throw Problem("a ( is never closed with )");
            if (IsOp("*") || IsOp("**")) throw Problem("*args and **kwargs are not part of a game: write each setting");
            if (Peek.Kind == PyTok.Name && At(1) is { Kind: PyTok.Op, Text: "=" })
            {
                var name = Next().Text;
                _pos++;
                keywords.Add((name, Expression()));
            }
            else
            {
                var start = _pos;
                var value = InCondition(Expression);
                if (IsName("for")) value = Comprehension(start, ")");
                if (keywords.Count > 0) throw new CodeProblemException(value.Line, "a value without a name= comes before the ones with a name");
                args.Add(value);
            }

            if (!IsOp(",")) break;
            _pos++;
        }

        Expect(")", "(");
        return new PyCall(func, args, keywords) { First = first, Last = _pos - 1, Line = _tokens[first].Line };
    }

    /// <summary>"x for x in xs if test" after x was read; ends before the closing bracket.</summary>
    private PyNode Comprehension(int start, string close)
    {
        while (IsName("for"))
        {
            _pos++;
            // the names it gives (for c in, for a, b in): not an expression, else "c in xs" is read as a test
            do
            {
                if (IsOp(",")) _pos++;
                if (IsOp("(")) Nested(Atom);
                else if (Peek.Kind == PyTok.Name && !IsName("in")) _pos++;
                else throw Problem("\"for\" needs a name: for c in list");
            } while (IsOp(","));
            if (!IsName("in")) throw Problem("\"for c\" needs its list: for c in list");
            _pos++;
            _inComprehension++;
            _comprehensionIf = true;
            Or();
            while (IsName("if"))
            {
                _pos++;
                Or();
            }

            _inComprehension--;
            _comprehensionIf = _inComprehension > 0;
        }

        return new PyOther("comprehension") { First = start, Last = _pos - 1, Line = _tokens[start].Line };
    }

    private PyNode Atom()
    {
        var first = _pos;
        var token = Peek;
        switch (token.Kind)
        {
            case PyTok.Name:
                _pos++;
                return token.Text switch
                {
                    "True" => new PyConst(PyConstKind.True, "True") { First = first, Last = first, Line = token.Line },
                    "False" => new PyConst(PyConstKind.False, "False") { First = first, Last = first, Line = token.Line },
                    "None" => new PyConst(PyConstKind.None, "None") { First = first, Last = first, Line = token.Line },
                    _ => new PyName(token.Text) { First = first, Last = first, Line = token.Line },
                };
            case PyTok.Number:
                _pos++;
                return new PyConst(PyConstKind.Num, token.Text.Replace("_", "")) { First = first, Last = first, Line = token.Line };
            case PyTok.String:
                return Strings();
            case PyTok.Op when token.Text == "(":
            {
                Closed();
                _pos++;
                if (IsOp(")"))
                {
                    _pos++;
                    return new PyTuple(new()) { First = first, Last = _pos - 1, Line = token.Line };
                }

                var start = _pos;
                var inner = Expression();
                if (IsName("for"))
                {
                    Comprehension(start, ")");
                    Expect(")", "(");
                    return new PyOther("generator") { First = first, Last = _pos - 1, Line = token.Line };
                }

                if (IsOp(","))
                {
                    var items = new List<PyNode> { inner };
                    while (IsOp(","))
                    {
                        _pos++;
                        if (IsOp(")")) break;
                        items.Add(Expression());
                    }

                    Expect(")", "(");
                    return new PyTuple(items) { First = first, Last = _pos - 1, Line = token.Line };
                }

                Expect(")", "(");
                return new PyOther("brackets") { First = first, Last = _pos - 1, Line = token.Line, };
            }
            case PyTok.Op when token.Text == "[":
            {
                Closed();
                _pos++;
                var items = new List<PyNode>();
                if (IsOp("]"))
                {
                    _pos++;
                    return new PyList(items) { First = first, Last = _pos - 1, Line = token.Line };
                }

                var start = _pos;
                var item = Expression();
                if (IsName("for"))
                {
                    Comprehension(start, "]");
                    Expect("]", "[");
                    return new PyOther("list comprehension") { First = first, Last = _pos - 1, Line = token.Line };
                }

                items.Add(item);
                while (IsOp(","))
                {
                    _pos++;
                    while (Peek.Kind == PyTok.Newline) _pos++;
                    if (IsOp("]")) break;
                    items.Add(Expression());
                }

                Expect("]", "a list's [");
                return new PyList(items) { First = first, Last = _pos - 1, Line = token.Line };
            }
            case PyTok.Op when token.Text == "{":
            {
                Closed();
                _pos++;
                var pairs = new List<(PyNode, PyNode)>();
                while (!IsOp("}"))
                {
                    if (Peek.Kind == PyTok.End) throw Problem("a { is never closed with }");
                    var key = Expression();
                    if (!IsOp(":")) throw new CodeProblemException(key.Line, "a { } holds pairs key: value");
                    _pos++;
                    pairs.Add((key, Expression()));
                    if (!IsOp(",")) break;
                    _pos++;
                }

                Expect("}", "{");
                return new PyDict(pairs) { First = first, Last = _pos - 1, Line = token.Line };
            }
            case PyTok.Op when token.Text == "...":
                _pos++;
                return new PyOther("...") { First = first, Last = first, Line = token.Line };
            default:
                throw Problem(token.Kind switch
                {
                    PyTok.Newline or PyTok.End => "the line ends before the value it needs",
                    PyTok.Indent or PyTok.Dedent => "the indentation is not where a value is",
                    _ => $"\"{token.Text}\" was not expected here",
                });
        }
    }

    /// <summary>One or more strings next to each other (Python joins them), plain or f-strings.</summary>
    private PyNode Strings()
    {
        var first = _pos;
        var parts = new List<(bool IsCode, string Text)>();
        var anyF = false;
        while (Peek.Kind == PyTok.String)
        {
            var token = Next();
            if (token.Prefix.Contains('b')) throw new CodeProblemException(token.Line, "bytes (b\"...\") are not text: write \"...\"");
            var raw = token.Prefix.Contains('r');
            if (token.Prefix.Contains('f'))
            {
                anyF = true;
                parts.AddRange(FParts(token, raw));
            }
            else
            {
                parts.Add((false, raw ? token.Body : Unescape(token.Body, token.Line)));
            }
        }

        var line = _tokens[first].Line;
        if (!anyF)
            return new PyConst(PyConstKind.Str, string.Concat(parts.Select(p => p.Text))) { First = first, Last = _pos - 1, Line = line };
        return new PyFString(parts) { First = first, Last = _pos - 1, Line = line };
    }

    private static List<(bool, string)> FParts(PyToken token, bool raw)
    {
        var body = token.Body;
        var parts = new List<(bool, string)>();
        var text = new StringBuilder();
        for (var i = 0; i < body.Length; i++)
        {
            var c = body[i];
            if (c == '{' && i + 1 < body.Length && body[i + 1] == '{')
            {
                text.Append('{');
                i++;
            }
            else if (c == '}' && i + 1 < body.Length && body[i + 1] == '}')
            {
                text.Append('}');
                i++;
            }
            else if (c == '{')
            {
                var depth = 1;
                var j = i + 1;
                char? quote = null;
                while (j < body.Length && depth > 0)
                {
                    var d = body[j];
                    if (quote != null)
                    {
                        if (d == quote) quote = null;
                    }
                    else if (d is '"' or '\'') quote = d;
                    else if (d is '{' or '[' or '(') depth++;
                    else if (d is '}' or ']' or ')') depth--;
                    if (depth > 0) j++;
                }

                if (depth > 0) throw new CodeProblemException(token.Line, "an f-string's { is never closed with }");
                if (text.Length > 0) parts.Add((false, raw ? text.ToString() : Unescape(text.ToString(), token.Line)));
                text.Clear();
                var code = body[(i + 1)..j];
                var bang = TopLevel(code, '!');
                var colon = TopLevel(code, ':');
                if (bang >= 0 || colon >= 0)
                    throw new CodeProblemException(token.Line, "{...} in a message holds a formula only, not a format (:2f) or a !r");
                parts.Add((true, code.Trim()));
                i = j;
            }
            else if (c == '}')
            {
                throw new CodeProblemException(token.Line, "a single } in an f-string: write }} for the sign itself");
            }
            else
            {
                text.Append(c);
            }
        }

        if (text.Length > 0) parts.Add((false, raw ? text.ToString() : Unescape(text.ToString(), token.Line)));
        return parts;
    }

    // the place of a sign outside brackets and quotes, -1 when none (a lambda's : is inside one, a != is no !)
    private static int TopLevel(string code, char sign)
    {
        var depth = 0;
        char? quote = null;
        for (var i = 0; i < code.Length; i++)
        {
            var c = code[i];
            if (quote != null)
            {
                if (c == quote) quote = null;
                continue;
            }

            if (c is '"' or '\'') quote = c;
            else if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == sign && depth == 0)
            {
                if (sign == '!' && i + 1 < code.Length && code[i + 1] == '=') continue;
                if (sign == ':' && code[..i].Contains("lambda", StringComparison.Ordinal)) continue;
                return i;
            }
        }

        return -1;
    }

    /// <summary>The sign a \x or \u number stands for.</summary>
    private static char Sign(string digits, string how, int line) =>
        int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var number)
            ? (char)number
            : throw new CodeProblemException(line, $"a sign by its number is {how} digits (\"\\u2660\" is a spade), not \"{how[..2]}{digits}\": or write the sign itself");

    internal static string Unescape(string text, int line)
    {
        if (!text.Contains('\\')) return text;
        var result = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '\\' || i + 1 >= text.Length)
            {
                result.Append(c);
                continue;
            }

            var e = text[++i];
            switch (e)
            {
                case '\n': break;
                case '\\': result.Append('\\'); break;
                case '\'': result.Append('\''); break;
                case '"': result.Append('"'); break;
                case 'n': result.Append('\n'); break;
                case 'r': result.Append('\r'); break;
                case 't': result.Append('\t'); break;
                case '0': result.Append('\0'); break;
                case 'x' when i + 2 < text.Length:
                    result.Append(Sign(text.Substring(i + 1, 2), "\\x and two", line));
                    i += 2;
                    break;
                case 'u' when i + 4 < text.Length:
                    result.Append(Sign(text.Substring(i + 1, 4), "\\u and four", line));
                    i += 4;
                    break;
                default:
                    result.Append('\\').Append(e);
                    break;
            }
        }

        return result.ToString();
    }
}

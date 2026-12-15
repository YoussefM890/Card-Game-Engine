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
    public int? CurrentPlayer { get; }

    /// <summary>The team whose value is being computed (per-team actions and triggers).</summary>
    public int? CurrentTeam { get; }

    /// <summary>
    /// The card unqualified card references mean: the card whose value is being worked out (card variable
    /// formulas), or each card in turn inside total().
    /// </summary>
    public Card? Card { get; }

    /// <summary>The cell a move permission is being decided for: what "here" means in its condition.</summary>
    public int? Cell { get; }

    /// <summary>
    /// The card a player is taking, while a take-from permission is decided: card references to "here" read this
    /// card ([Suit:here]). For a cell where any card may be taken it is the card picked; elsewhere the top card.
    /// </summary>
    public Card? Taking { get; }

    /// <summary>
    /// The picks of a player action (v0.38): while they are in play, reading a pick's variable gives the pick. A
    /// draft's picks while a player is picking, else those of the action whose event is running; null outside both.
    /// </summary>
    public PickSet? Picks { get; }

    /// <summary>A pick is being decided (its condition): adds() leaves the cards already picked out.</summary>
    public bool Picking { get; }

    /// <summary>
    /// The row of a table whose formula column is being worked out (v0.45): the table's column names mean this
    /// row's cells there. Null everywhere else.
    /// </summary>
    public Tables.TableRowRef? Row { get; }

    /// <summary>The same context inside one row of a table.</summary>
    public ExpressionContext WithRow(Tables.TableRowRef row) =>
        new(Room, State, Me, CurrentPlayer, CurrentTeam, Card, Cell, Taking, Picks, Picking, row);

    /// <summary>The same context for one owner of a variable (its player or team).</summary>
    public ExpressionContext ForOwner(VariableDefinition def, int owner) => def.Scope switch
    {
        VariableScopeEnum.Player => new ExpressionContext(Room, State, Me, owner, Room.GetTeamOf(owner), Card, Cell, Taking, Picks, Picking, Row),
        VariableScopeEnum.Team => new ExpressionContext(Room, State, Me, null, owner, Card, Cell, Taking, Picks, Picking, Row),
        _ => this,
    };

    /// <summary>The same context about one card.</summary>
    public ExpressionContext WithCard(Card card) =>
        new(Room, State, Me, CurrentPlayer, CurrentTeam, card, Cell, Taking, Picks, Picking, Row);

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
    /// The cards a cell number names: a cell of the board, or the cards of a Cards variable ([Taken]) wherever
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

    public static ExprValue Of(double n) => new() { Number = n };
    public static ExprValue Of(bool b) => new() { Bool = b };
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
    /// numbers this way (Ace 1, Jack 11, King 13), which is what [Rank] + 1 and min([Rank], 10) need.
    /// </summary>
    public double AsNumber() =>
        Number ?? (Bool is { } b ? (b ? 1 : 0)
            : Def is { Type: VariableTypeEnum.Enum } choice &&
              choice.Options.FirstOrDefault(o => o.Id.ToString() == Text)?.Number is { } numbered ? numbered
            : double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n
            : throw new ExpressionException($"\"{ToString()}\" is not a number."));

    public bool AsBool() =>
        Bool ?? (Number is { } n ? n != 0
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
        Number is { } n ? Math.Round(n).ToString(CultureInfo.InvariantCulture)
        : Bool is { } b ? (b ? "true" : "false")
        : Def is { Type: VariableTypeEnum.Enum } choice && Text != null
            ? choice.Options.FirstOrDefault(o => o.Id.ToString() == Text)?.Name ?? Text
            : Text ?? "";

    /// <summary>
    /// The value as text for storing into a variable: a number variable takes the value's number (so [Rank] gives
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
/// <item>References: [Round], [Score:Alice], [Score:me], [Score:Current player] (owner by player, team,
/// or a Player variable). Unqualified player/team references mean the current owner, else "me".</item>
/// <item>Operators: + - * /, = &lt;&gt; &lt; &gt; &lt;= &gt;=, and, or, not, parentheses.</item>
/// <item>Functions: max, min, sum, avg, count over [Variable] (all owners), cards(position, ...).</item>
/// <item>Card variables: [Points] (the card being worked out), [Points:17] (the top card at cell 17),
/// total(formula, cells...) (the formula added up over every card at those cells),
/// adds(formula, number, cells...) (can some of those cards add up to the number: capture games).</item>
/// </list>
/// </summary>
public static partial class Expression
{
    /// <summary>Whether a rule value should be read as a formula rather than a plain value.</summary>
    public static bool LooksLikeFormula(string? text) =>
        text != null && (text.Contains('[') || text.Contains('(') ||
                         text.IndexOfAny(new[] { '+', '*', '/', '<', '>', '=' }) >= 0 ||
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"\S\s*-\s*\S") ||
                         System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(and|or|not|me)\b",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    /// <summary>
    /// Checks a formula's syntax and returns the variable names it refers to (throws ExpressionException
    /// on a syntax error). Used to check games without running them.
    /// </summary>
    public static List<string> Check(string text, IReadOnlyList<string>? knownNames = null)
    {
        text = QuoteKnownNames(text, knownNames);
        var parser = new Parser(Tokenize(text), text);
        parser.ParseExpression();
        parser.ExpectEnd();
        var names = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in
                 System.Text.RegularExpressions.Regex.Matches(text, @"\[([^\]:]+)(?::([^\]]+))?\]"))
        {
            names.Add(m.Groups[1].Value.Trim());
        }

        return names;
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
    public static bool DecidedPerCard(string? text) =>
        UsesHere(text) || System.Text.RegularExpressions.Regex.IsMatch(
            System.Text.RegularExpressions.Regex.Replace(text ?? "", "\"[^\"]*\"", ""), @"\badds\s*\(",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static ExprValue Evaluate(string text, ExpressionContext context) =>
        Parsed(text, context.Room.FormulaNames).Evaluate(context);

    /// <summary>
    /// A formula where a list goes (a rule's cells, a function's cells): a table's column gives every row's value
    /// ([Hand]), anything else its one value.
    /// </summary>
    public static List<ExprValue> EvaluateMany(string text, ExpressionContext context) =>
        Spread(Parsed(text, context.Room.FormulaNames), context).ToList();

    private static IEnumerable<ExprValue> Spread(Node node, ExpressionContext context) =>
        node is Reference reference && reference.Column(context) is { } column
            ? context.Room.Tables.Many(column.Table, column.Column, reference.Owner, context)
            : new[] { node.Evaluate(context) };

    /// <summary>Whether a name, as written inside [ ], is a column of one of the game's tables ("Hand", "Seats.Hand:me").</summary>
    public static bool NamesColumn(string reference, ExpressionContext context) =>
        context.Room.Tables.All.Count > 0 && Reference.Parse(reference).Column(context) != null;

    // Parsed formulas, per list of known names (a game's; a new list when a game is loaded, and the old list's
    // formulas go with it). A parsed formula keeps no state, so rooms and threads share it. Bots and the board
    // work out the same formulas over and over (a pick's condition for every card), so each is parsed once.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,
        System.Collections.Concurrent.ConcurrentDictionary<string, Node>> ParsedByNames = new();

    private static readonly object NoNames = new();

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
    /// Puts quotes around known multi-word names written without them, so [Phase] = Round over reads as
    /// [Phase] = "Round over". Text already in quotes or inside [ ] (variable references) is left alone, and a name
    /// only matches whole words.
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
            // Copy quoted text and [references] as they are
            if (c is '"' or '[')
            {
                var close = text.IndexOf(c == '"' ? '"' : ']', i + 1);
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
        Reference,
        Operator,
        LParen,
        RParen,
        Comma,
    }

    /// <summary>Start and End: where the token stands in the text (End is one past its last character).</summary>
    private record Token(TokenKind Kind, string Text, int Start = 0, int End = 0);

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
                while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) i++;
                tokens.Add(new(TokenKind.Number, text[start..i], start, i));
            }
            else if (c == '[')
            {
                var end = text.IndexOf(']', i);
                if (end < 0) throw new ExpressionException("A [reference] is missing its closing ].");
                tokens.Add(new(TokenKind.Reference, text[(i + 1)..end].Trim(), i, end + 1));
                i = end + 1;
            }
            else if (c == '"' || c == '\'')
            {
                var end = text.IndexOf(c, i + 1);
                if (end < 0) throw new ExpressionException("A quoted name is missing its closing quote.");
                tokens.Add(new(TokenKind.Text, text[(i + 1)..end], i, end + 1));
                i = end + 1;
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
            else
            {
                var two = i + 1 < text.Length ? text.Substring(i, 2) : "";
                if (two is "<=" or ">=" or "<>" or "!=" or "==")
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

        public Parser(List<Token> tokens, string source)
        {
            _tokens = tokens;
            _source = source;
        }

        private Token? Peek => _pos < _tokens.Count ? _tokens[_pos] : null;

        private bool IsWord(string word) =>
            Peek is { Kind: TokenKind.Word } t && string.Equals(t.Text, word, StringComparison.OrdinalIgnoreCase);

        private bool IsOp(params string[] ops) => Peek is { Kind: TokenKind.Operator } t && ops.Contains(t.Text);

        public void ExpectEnd()
        {
            if (Peek != null) throw new ExpressionException($"Unexpected \"{Peek.Text}\" in \"{_source}\".");
        }

        public Node ParseExpression() => ParseOr();

        private Node ParseOr()
        {
            var left = ParseAnd();
            while (IsWord("or"))
            {
                _pos++;
                left = new Logic("or", left, ParseAnd());
            }

            return left;
        }

        private Node ParseAnd()
        {
            var left = ParseNot();
            while (IsWord("and"))
            {
                _pos++;
                left = new Logic("and", left, ParseNot());
            }

            return left;
        }

        private Node ParseNot()
        {
            if (IsWord("not"))
            {
                _pos++;
                return new Not(ParseNot());
            }

            return ParseComparison();
        }

        private Node ParseComparison()
        {
            var left = ParseAdditive();
            if (IsOp("=", "<>", "<", ">", "<=", ">="))
            {
                var op = _tokens[_pos++].Text;
                return new Comparison(op, left, ParseAdditive());
            }

            return left;
        }

        private Node ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (IsOp("+", "-"))
            {
                var op = _tokens[_pos++].Text;
                left = new Arithmetic(op, left, ParseMultiplicative());
            }

            return left;
        }

        private Node ParseMultiplicative()
        {
            var left = ParseUnary();
            while (IsOp("*", "/"))
            {
                var op = _tokens[_pos++].Text;
                left = new Arithmetic(op, left, ParseUnary());
            }

            return left;
        }

        private Node ParseUnary()
        {
            if (IsOp("-"))
            {
                _pos++;
                return new Arithmetic("-", new Literal(ExprValue.Of(0)), ParseUnary());
            }

            return ParsePrimary();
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
                    return new Literal(ExprValue.OfText(token.Text));
                case TokenKind.Reference:
                    return Reference.Parse(token.Text, token);
                case TokenKind.LParen:
                    var inner = ParseExpression();
                    if (Peek?.Kind != TokenKind.RParen) throw new ExpressionException("A ( is missing its ).");
                    _pos++;
                    return inner;
                case TokenKind.Word:
                    if (Peek?.Kind == TokenKind.LParen) return ParseCall(token.Text);
                    return token.Text.ToLowerInvariant() switch
                    {
                        "true" or "yes" => new Literal(ExprValue.Of(true)),
                        "false" or "no" => new Literal(ExprValue.Of(false)),
                        "me" => new Me(),
                        "here" => new Here(),
                        _ => new Literal(ExprValue.OfText(token.Text)),
                    };
                default:
                    throw new ExpressionException($"Unexpected \"{token.Text}\" in \"{_source}\".");
            }
        }

        private Node ParseCall(string name)
        {
            _pos++; // (
            var args = new List<Node>();
            if (Peek?.Kind != TokenKind.RParen)
            {
                args.Add(ParseExpression());
                while (Peek?.Kind == TokenKind.Comma)
                {
                    _pos++;
                    args.Add(ParseExpression());
                }
            }

            if (Peek?.Kind != TokenKind.RParen) throw new ExpressionException($"{name}( is missing its ).");
            _pos++;
            // Said when the formula is read, so the checker catches it and not the first game that gets there
            var known = name.ToLowerInvariant();
            if (!Call.Known.Contains(known))
                throw new ExpressionException($"Unknown function {name}(). Known: {string.Join(", ", Call.Known)}.");
            if (known is "players" or "teams" && args.Count != 0)
                throw new ExpressionException($"{known}() takes nothing: it is how many {(known == "players" ? "players" : "sides")} play, e.g. 100 / {known}().");
            return new Call(known, args);
        }
    }

    // ---------------------------------------------------------------- nodes

    private abstract class Node
    {
        public abstract ExprValue Evaluate(ExpressionContext context);

        /// <summary>The parts this one is made of, for code that reads a formula without working it out.</summary>
        public virtual IReadOnlyList<Node> Parts => Array.Empty<Node>();
    }

    private class Literal : Node
    {
        private readonly ExprValue _value;
        public Literal(ExprValue value) => _value = value;

        /// <summary>The number as written, when it was written as one (null: a word, a quoted text, a worked-in 0).</summary>
        public Token? Source { get; init; }

        public ExprValue Value => _value;
        public override ExprValue Evaluate(ExpressionContext context) => _value;
    }

    /// <summary>"me": the player who acted or is looking, as a player value.</summary>
    private class Me : Node
    {
        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Me is { } me
                ? ExprValue.OfText(me.ToString())
                : throw new ExpressionException("\"me\" has no meaning here (nobody acted).");
    }

    /// <summary>"here": in a move permission's condition, the number of the cell being decided.</summary>
    private class Here : Node
    {
        public override ExprValue Evaluate(ExpressionContext context) =>
            context.Cell is { } cell
                ? ExprValue.Of(cell)
                : throw new ExpressionException("\"here\" only has a meaning in a move permission's condition (the cell being checked).");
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
    }

    private class Not : Node
    {
        private readonly Node _inner;
        public Not(Node inner) => _inner = inner;
        public override IReadOnlyList<Node> Parts => new[] { _inner };
        public override ExprValue Evaluate(ExpressionContext context) => ExprValue.Of(!_inner.Evaluate(context).AsBool());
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
    }

    private class Comparison : Node
    {
        private readonly string _op;
        private readonly Node _left, _right;

        public Comparison(string op, Node left, Node right) => (_op, _left, _right) = (op, left, right);
        public override IReadOnlyList<Node> Parts => new[] { _left, _right };
        public string Op => _op;

        public override ExprValue Evaluate(ExpressionContext context)
        {
            var a = _left.Evaluate(context);
            var b = _right.Evaluate(context);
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
        private static (int? Order, bool Same) Order(ExprValue a, ExprValue b, ExpressionContext context)
        {
            var def = a.Def?.Type is VariableTypeEnum.Enum or VariableTypeEnum.Player or VariableTypeEnum.PlayerList
                ? a.Def
                : b.Def?.Type is VariableTypeEnum.Enum or VariableTypeEnum.Player or VariableTypeEnum.PlayerList
                    ? b.Def
                    : null;
            // A numbered choice against a number is compared as numbers: [Rank:here] >= 10 is true for a Jack that
            // counts 10, and [Rank:here] = 14 finds the Ace of a game where Ace is 14. The number may be written
            // out, worked out or held by a number variable ([Rank:here] = [Card Played]).
            var plain = ReferenceEquals(def, a.Def) ? b : a;
            if (def is { Type: VariableTypeEnum.Enum } && def.Options.Any(o => o.Number != null) &&
                plain is { Number: not null, Def: null or { Type: VariableTypeEnum.Number } })
            {
                var byNumber = a.AsNumber().CompareTo(b.AsNumber());
                return (byNumber, byNumber == 0);
            }

            if (def != null)
            {
                try
                {
                    var left = VariableValues.Parse(def, a.ToString(), context.Room.Players);
                    var right = VariableValues.Parse(def, b.ToString(), context.Room.Players);
                    return (VariableValues.Compare(def, left, right), VariableValues.Same(def, left, right));
                }
                catch (ArgumentException e)
                {
                    throw new ExpressionException(e.Message);
                }
            }

            int? order;
            if (a.Bool != null || b.Bool != null) order = a.AsBool() == b.AsBool() ? 0 : null;
            else if (a.Number != null || b.Number != null) order = a.AsNumber().CompareTo(b.AsNumber());
            else order = string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase) ? 0 : null;
            return (order, order == 0);
        }
    }

    /// <summary>[Variable] or [Variable:owner].</summary>
    private class Reference : Node
    {
        public string Name { get; private init; } = "";
        public string? Owner { get; private init; }

        /// <summary>Where it stands in the formula, brackets included (null: made by the engine, not written).</summary>
        public Token? Source { get; private init; }

        public static Reference Parse(string text, Token? source = null)
        {
            var colon = text.IndexOf(':');
            return colon < 0
                ? new Reference { Name = text.Trim(), Source = source }
                : new Reference { Name = text[..colon].Trim(), Owner = text[(colon + 1)..].Trim(), Source = source };
        }

        private VariableDefinition? Variable(ExpressionContext context) =>
            context.Room.Variables.FirstOrDefault(v => string.Equals(v.Name, Name, StringComparison.OrdinalIgnoreCase))
            ?? context.Room.Columns.Find(Name);

        public VariableDefinition Definition(ExpressionContext context) =>
            Variable(context)
            ?? throw new ExpressionException(CardBuiltIns.Find(Name) != null
                ? $"This game switched the card variable [{Name}] off."
                : $"There is no variable named \"{Name}\".");

        /// <summary>The table column this names (v0.45); null: a variable, or nothing. A variable's name wins.</summary>
        public (Tables.GameTable Table, Tables.TableColumn Column)? Column(ExpressionContext context) =>
            context.Room.Tables.All.Count == 0 || Variable(context) != null
                ? null
                : context.Room.Tables.Find(Name, context.Row?.Table);

        /// <summary>
        /// A column named after a colon ([Strength:Spot], [Score:Seats.Player:#2], [Strength:Spot:me]): its one
        /// value. Null: the owner is not a column.
        /// </summary>
        private static ExprValue? ColumnValue(string owner, ExpressionContext context)
        {
            if (context.Room.Tables.All.Count == 0) return null;
            var named = Parse(owner);
            return named.Column(context) is { } column
                ? context.Room.Tables.Single(column.Table, column.Column, named.Owner, context)
                : null;
        }

        public override ExprValue Evaluate(ExpressionContext context)
        {
            if (Variable(context) is not { } def)
            {
                if (Column(context) is { } column)
                    return context.Room.Tables.Single(column.Table, column.Column, Owner, context);
                def = Definition(context);
            }

            if (def.Scope == VariableScopeEnum.Card) return EvaluateCard(def, context);
            // Cards and Cell variables stand where a cell number goes: cards([Taken]), [Rank:Played], Move Cards to [Pile]
            if (def.Type == VariableTypeEnum.Cards) return ExprValue.Of(CardLists.NumberOf(context.Room, def));
            if (def.Type == VariableTypeEnum.Cell)
                return ExprValue.Of(context.CellIn(def) ?? throw new NothingYetException($"[{Name}] holds no cell yet."));
            var owner = ResolveOwner(def, context);
            var stored = context.State.Variables.Get(def.Id, owner)
                         ?? throw new ExpressionException($"[{Name}] has no value for that owner.");
            return ExprValue.OfVariable(def, stored);
        }

        /// <summary>
        /// A card variable of one card: the context card when unqualified, else the top card of the cell named by
        /// number ([Points:17]). An empty cell gives no card: 0, No, or no choice (equal to nothing).
        /// </summary>
        /// <summary>
        /// The cell a card reference names: a number, "here" in a condition about a cell, or a Cards or Cell
        /// variable by its name ([Rank:Played]: the first card of Played), as [Score:Leader] names a Player variable.
        /// </summary>
        private int? CellOf(string owner, ExpressionContext context)
        {
            if (int.TryParse(owner, out var cell)) return cell;
            if (context.Room.Variables.FirstOrDefault(v => v.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell &&
                    string.Equals(v.Name, owner, StringComparison.OrdinalIgnoreCase)) is { } variable)
                return (int)new Reference { Name = variable.Name }.Evaluate(context).AsNumber();
            if (ColumnValue(owner, context) is { } column) return (int)Math.Round(column.AsNumber());
            if (!string.Equals(owner, "here", StringComparison.OrdinalIgnoreCase)) return null;
            return context.Cell ?? throw new ExpressionException(
                $"[{Name}:here]: \"here\" only has a meaning in a move permission's condition.");
        }

        private ExprValue EvaluateCard(VariableDefinition def, ExpressionContext context)
        {
            Card? card;
            if (Owner == null)
            {
                card = context.Card ?? throw new ExpressionException(
                    $"[{Name}] belongs to each card: say which, e.g. [{Name}:17] for the top card at cell 17.");
            }
            else if (context.Taking != null && string.Equals(Owner, "here", StringComparison.OrdinalIgnoreCase))
            {
                card = context.Taking; // the card being taken (take-from permissions)
            }
            else if (CellOf(Owner, context) is { } cell)
            {
                card = context.CardsAt(cell, $"[{Name}:{Owner}]").FirstOrDefault();
            }
            else
            {
                throw new ExpressionException($"[{Name}:{Owner}]: a card variable takes a cell number or a Cards variable, " +
                                              $"e.g. [{Name}:17].");
            }

            if (card == null)
            {
                return def.Type switch
                {
                    VariableTypeEnum.Number => ExprValue.Of(0),
                    VariableTypeEnum.Boolean => ExprValue.Of(false),
                    _ => ExprValue.OfText(""),
                };
            }

            if (def.Id == CardBuiltIns.NameId) return ExprValue.OfText(card.Name);
            var stored = CardBuiltIns.IsBuiltIn(def)
                ? context.Room.Columns.Stored(def, card, context.Room)
                : context.Room.CardValues.Get(card, def);
            return ExprValue.OfVariable(def, stored);
        }

        /// <summary>All owners' values, for max/min/sum/avg/count over an unqualified reference.</summary>
        public List<ExprValue> EvaluateAll(ExpressionContext context)
        {
            var def = Definition(context);
            return VariableStore.OwnersOf(def, context.Room.Players, context.Room.Teams)
                .Select(owner => context.State.Variables.Get(def.Id, owner))
                .Where(v => v != null)
                .Select(v => ExprValue.OfVariable(def, v!))
                .ToList();
        }

        private int ResolveOwner(VariableDefinition def, ExpressionContext context)
        {
            if (def.Scope == VariableScopeEnum.Game) return VariableStore.GameOwner;

            int? player = null, team = null;
            if (Owner == null)
            {
                player = context.CurrentPlayer ?? context.Me;
                team = context.CurrentTeam ?? (player is { } p ? context.Room.GetTeamOf(p) : null);
            }
            else if (string.Equals(Owner, "me", StringComparison.OrdinalIgnoreCase))
            {
                player = context.Me ?? throw new ExpressionException($"[{Name}:me]: nobody acted here.");
                team = context.Room.GetTeamOf(player.Value);
            }
            else if (context.Room.Players.FirstOrDefault(pl =>
                         string.Equals(pl.Role, Owner, StringComparison.OrdinalIgnoreCase)) is { } named)
            {
                player = named.Id;
                team = named.TeamId;
            }
            else if (int.TryParse(Owner, out var ownerId) &&
                     context.Room.Players.FirstOrDefault(pl => pl.Id == ownerId) is { } byId)
            {
                // A player's id, the value a Player variable holds: [Bid:-1] is the first player's Bid
                player = byId.Id;
                team = byId.TeamId;
            }
            else if (context.Room.Teams.FirstOrDefault(t =>
                         !t.Solo && string.Equals(t.Name, Owner, StringComparison.OrdinalIgnoreCase)) is { } namedTeam)
            {
                team = namedTeam.Id;
            }
            else if (context.Room.Variables.FirstOrDefault(v => v.Type == VariableTypeEnum.Player &&
                         string.Equals(v.Name, Owner, StringComparison.OrdinalIgnoreCase)) is { } playerVar)
            {
                var value = new Reference { Name = playerVar.Name }.Evaluate(context).ToString();
                if (!int.TryParse(value, out var id))
                    throw new NothingYetException($"[{Owner}] holds no player.");
                player = id;
                team = context.Room.GetTeamOf(id);
            }
            else if (ColumnValue(Owner, context) is { } column)
            {
                // A column of a table: its player, or its team by name
                var text = column.ToString();
                if (Tables.TableCells.PlayerOf(text, context.Room.Players) is { } columnPlayer)
                {
                    player = columnPlayer.Id;
                    team = columnPlayer.TeamId;
                }
                else if (Tables.TableCells.TeamOf(text, context.Room.Teams.Where(t => !t.Solo)) is { } columnTeam)
                {
                    team = columnTeam.Id;
                }
                else
                {
                    throw new ExpressionException($"[{Name}:{Owner}]: \"{text}\" is not a player or a team.");
                }
            }
            else
            {
                throw new ExpressionException($"\"{Owner}\" is not a player, team or Player variable.");
            }

            var result = def.Scope == VariableScopeEnum.Player ? player : team;
            return result ?? throw new ExpressionException(
                $"[{Name}] belongs to each {(def.Scope == VariableScopeEnum.Player ? "player" : "team")}: " +
                $"say whose, e.g. [{Name}:me].");
        }
    }

    private class Call : Node
    {
        private readonly string _name;
        private readonly List<Node> _args;

        /// <summary>Every function a formula may call. Keep in step with Evaluate below.</summary>
        public static readonly string[] Known =
        {
            "max", "min", "sum", "avg", "count", "cards", "rank", "suit", "abs", "total", "adds", "odd", "even", "mod",
            "from", "players", "teams",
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
            "cards" or "from" => true,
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
                    var values = Collect(context).Select(v => v.AsNumber()).ToList();
                    if (_name == "count") return ExprValue.Of(values.Count);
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
                    // from([Played]): the cell the first card of a Cards variable was taken from (a cell: that cell)
                    if (_args.Count != 1)
                        throw new ExpressionException("from() takes one Cards variable, e.g. from([Played]): the cell its card was picked from.");
                    var number = (int)_args[0].Evaluate(context).AsNumber();
                    if (CardLists.VariableOf(context.Room, number) is not { } cards) return ExprValue.Of(number);
                    return ExprValue.Of((context.Named(cards).FirstOrDefault()
                                         ?? throw new NothingYetException($"from([{cards.Name}]): it holds no card yet.")).From);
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
                    // odd([Round]): whole numbers only; 0 and negatives work too (-3 is odd)
                    var n = (long)Math.Round(Single(context).AsNumber());
                    return ExprValue.Of(_name == "odd" ? n % 2 != 0 : n % 2 == 0);
                }
                case "mod":
                {
                    // mod(a, b): what's left after taking b away as often as possible; never negative (mod(-1, 4) = 3)
                    if (_args.Count != 2) throw new ExpressionException("mod(a, b) takes two numbers, e.g. mod([Turn Count], 4).");
                    var a = _args[0].Evaluate(context).AsNumber();
                    var b = _args[1].Evaluate(context).AsNumber();
                    if (b == 0) throw new ExpressionException("mod(a, 0): can't divide by zero.");
                    var r = a % b;
                    return ExprValue.Of(r < 0 ? r + Math.Abs(b) : r);
                }
                case "total":
                    // total([Points], 9, 10, 11): the first argument worked out for every card at those cells,
                    // added up. Any formula about a card works: total([Suit] = Hearts, 13) counts the hearts.
                    if (_args.Count < 2)
                        throw new ExpressionException("total(value, cell, ...) needs a card value and at least one " +
                                                      "cell, e.g. total([Points], 9, 10).");
                    double total = 0;
                    foreach (var cell in _args.Skip(1).SelectMany(a => CellsOf(a, context)).ToList())
                    {
                        foreach (var card in context.CardsAt(cell, "total()"))
                            total += _args[0].Evaluate(context.WithCard(card)).AsNumber();
                    }

                    return ExprValue.Of(total);
                case "adds":
                {
                    // adds([Value], 7, 14): can some of the cards at cell 14 add up to exactly 7? The first
                    // argument is worked out for every card, as in total(); cards worth 0 or less are left out.
                    // In a take-from permission for one of those cells the question is about the card being
                    // taken: can it be part of such a group? (So only those cards can be picked.)
                    if (_args.Count < 3)
                        throw new ExpressionException("adds(value, number, cell, ...) needs a card value, the number " +
                                                      "to reach and at least one cell, e.g. adds([Value], 7, 14).");
                    var target = _args[1].Evaluate(context).AsNumber();
                    var worth = new List<double>();
                    double? taken = null;
                    foreach (var cell in _args.Skip(2).SelectMany(a => CellsOf(a, context)).ToList())
                    {
                        foreach (var card in context.CardsAt(cell, "adds()"))
                        {
                            var value = _args[0].Evaluate(context.WithCard(card)).AsNumber();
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
                            _name == "rank" ? card.FaceValue == match : card.Suit == match)));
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

        /// <summary>The cells an argument names: one, or every row's when it is a table's column (cards([Hand])).</summary>
        private static IEnumerable<int> CellsOf(Node arg, ExpressionContext context) =>
            Spread(arg, context).Select(v => (int)v.AsNumber());

        private ExprValue Single(ExpressionContext context) =>
            _args.Count == 1 ? _args[0].Evaluate(context) : throw new ExpressionException($"{_name}() takes one value.");

        /// <summary>An unqualified [Variable] argument means every owner's value; other arguments count once.</summary>
        private IEnumerable<ExprValue> Collect(ExpressionContext context) =>
            _args.SelectMany(a => a is Reference r && r.Column(context) != null
                ? Spread(a, context)
                : a is Reference { Owner: null } all &&
                  all.Definition(context).Scope is VariableScopeEnum.Player or VariableScopeEnum.Team
                    ? all.EvaluateAll(context)
                    : new List<ExprValue> { a.Evaluate(context) });
    }
}

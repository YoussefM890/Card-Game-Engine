using System.Text;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>What a name written in a formula is, by where it stands (v0.48, for "used in" and rename).</summary>
public enum NameKindEnum
{
    /// <summary>After game.: one of the game's variables (game.Round, game.Taken).</summary>
    Reference,

    /// <summary>After tables.: a table's name (tables.Seats).</summary>
    Table,

    /// <summary>After any other dot, not called: me.Score, this.Point_Value, row.Hand (a variable of that value, a column, a built-in).</summary>
    Member,

    /// <summary>A word before ( that is not after a dot: one of the game's functions (or a built-in one).</summary>
    Call,

    /// <summary>A word on its own (Hearts, North): a choice, a player's or a side's name, or plain text.</summary>
    Word,

    /// <summary>Quoted text, or a multi-word name written without quotes ("Round over", Seat 1).</summary>
    Text,
}

/// <summary>A name in a formula and where it stands in the text as written (End is one past its last character).</summary>
/// <param name="About">
/// For a word or a quoted text compared with a named value (game.Lead = None, Jack &lt; this.Rank): the last name of
/// that value ("Lead", "Rank"), so the word is known to be one of its choices. Null: compared with nothing named.
/// </param>
/// <param name="Subject">For a name after a dot: the first word of its chain, lower case (game, me, this, row, tables, cell...).</param>
/// <param name="Column">
/// For a name after a dot that can only be a table's column: "row" (row.X, row.next.X) or the table's name
/// (tables.Seats.X, tables.Seats.at(0).X). Null: it may be a variable too (me.X, this.X) or nothing tells.
/// </param>
public sealed record NameAt(NameKindEnum Kind, string Name, int Start, int End, string? About = null, string? Subject = null,
    string? Column = null);

public static partial class Expression
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
        { "and", "or", "not", "true", "false", "yes", "no", "me", "here", "this", "game", "tables", "row", "owner", "moved", "changed" }; // (see LanguageWords)

    /// <summary>
    /// Every name a formula writes, with its place in the text (read from the formula's words, never by searching
    /// its text, so game.Bid is not found in game.Bidder nor in quoted text that merely says Bid). Names it reads as
    /// they are (a function's inputs, the item of where(c =&gt; ...)) are left out. Throws ExpressionException when
    /// the text is not made of a formula's words.
    /// </summary>
    /// <param name="names">The game's multi-word names (<see cref="MultiWordNames"/>).</param>
    /// <param name="locals">A function's inputs and names.</param>
    public static List<NameAt> NamesIn(string text, IReadOnlyList<string>? names, IEnumerable<string>? locals = null)
    {
        var (localNames, rows) = RowLocals(locals);
        var added = new List<int>();
        var quoted = QuoteKnownNames(text, names, added);
        var found = new List<NameAt>();
        Find(quoted, localNames, rows, found);
        // Back to the text as it was written: every quote put in before a place shifts it by one
        return found.Select(n => n with
        {
            Start = n.Start - added.Count(a => a < n.Start),
            End = n.End - added.Count(a => a < n.End),
        }).ToList();
    }

    /// <summary>
    /// v0.52: a part's named row ("as": "lane") is given with the locals as "lane:Lanes" (its name and its table):
    /// the names, and the named rows with their tables.
    /// </summary>
    public static (List<string> Names, Dictionary<string, string> Rows) RowLocals(IEnumerable<string>? locals)
    {
        var names = new List<string>();
        var rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var local in locals ?? Enumerable.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(local)) continue;
            var colon = local.IndexOf(':');
            var name = (colon < 0 ? local : local[..colon]).Trim();
            if (name.Length == 0) continue;
            names.Add(name);
            if (colon >= 0 && local[(colon + 1)..].Trim() is { Length: > 0 } table) rows[name] = table;
        }

        return (names, rows);
    }

    private static void Find(string text, List<string> locals, Dictionary<string, string> rows, List<NameAt> found)
    {
        var tokens = Tokenize(text);
        var items = tokens.Where((t, i) => t.Kind == TokenKind.Word && i + 1 < tokens.Count && tokens[i + 1].Kind == TokenKind.Arrow)
            .Select(t => t.Text).ToList();
        bool IsLocal(string word) => locals.Contains(word, StringComparer.OrdinalIgnoreCase) || items.Contains(word, StringComparer.OrdinalIgnoreCase);
        Token? At(int k) => k >= 0 && k < tokens.Count ? tokens[k] : null;
        // A word of the language (game, tables) where it stands on its own, not after a dot nor a named value
        bool Starts(int k, string word) => At(k) is { Kind: TokenKind.Word } t && string.Equals(t.Text, word, StringComparison.OrdinalIgnoreCase) &&
                                           At(k - 1)?.Kind != TokenKind.Dot && !IsLocal(t.Text);

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            var next = At(i + 1);
            var afterDot = At(i - 1)?.Kind == TokenKind.Dot;
            switch (token.Kind)
            {
                case TokenKind.Word when afterDot && Starts(i - 2, "game"):
                    if (token.Text.ToLowerInvariant() is not ("players" or "teams")) found.Add(new(NameKindEnum.Reference, token.Text, token.Start, token.End));
                    break;
                case TokenKind.Word when afterDot && Starts(i - 2, "tables"):
                    found.Add(new(NameKindEnum.Table, token.Text, token.Start, token.End));
                    break;
                case TokenKind.Word when afterDot:
                    if (next?.Kind != TokenKind.LParen)
                    {
                        var chain = ChainBefore(i);
                        found.Add(new(NameKindEnum.Member, token.Text, token.Start, token.End, null, chain.FirstOrDefault()?.ToLowerInvariant(),
                            ColumnOf(chain)));
                    }
                    break;
                case TokenKind.Word when next?.Kind == TokenKind.LParen:
                    found.Add(new(NameKindEnum.Call, token.Text, token.Start, token.End));
                    break;
                // v0.52: find(Player = me), where(Lane = 2): the name before "=" is the item's own (a table's column)
                case TokenKind.Word when ByValuesCall(i) is { } call:
                {
                    var chain = ChainBefore(call);
                    found.Add(new(NameKindEnum.Member, token.Text, token.Start, token.End, null, chain.FirstOrDefault()?.ToLowerInvariant(),
                        ColumnOf(chain)));
                    break;
                }
                // v0.61: here.path(up, until c => ...): the directions and until, while, edge are the way's own words
                case TokenKind.Word when WayWord(i):
                    break;
                case TokenKind.Word when next?.Kind == TokenKind.Arrow || Keywords.Contains(token.Text) || IsLocal(token.Text):
                    break;
                // A word with a dot after it is what the name after the dot belongs to (NS.Score): compared with nothing
                case TokenKind.Word:
                    found.Add(new(NameKindEnum.Word, token.Text, token.Start, token.End, next?.Kind == TokenKind.Dot ? null : ComparedWith(i)));
                    break;
                case TokenKind.Text:
                    found.Add(new(NameKindEnum.Text, token.Text, token.Start + 1, token.End - 1, next?.Kind == TokenKind.Dot ? null : ComparedWith(i)));
                    break;
            }
        }

        // A direction, edge, or until / while before its item, straight in the brackets of a cell's up(), go(), path()...
        bool WayWord(int at)
        {
            var word = tokens[at].Text;
            var stops = word.ToLowerInvariant() is "until" or "while" && At(at + 1)?.Kind == TokenKind.Word && At(at + 2)?.Kind == TokenKind.Arrow;
            if (!stops && (At(at + 1)?.Kind is not (TokenKind.Comma or TokenKind.RParen) || At(at - 1)?.Kind is not (TokenKind.LParen or TokenKind.Comma) ||
                           !Ways.AllOf(word).Any() && !string.Equals(word, Ways.Edge, StringComparison.OrdinalIgnoreCase))) return false;
            var depth = 0;
            for (var k = at - 1; k >= 0; k--)
            {
                if (tokens[k].Kind == TokenKind.RParen) depth++;
                else if (tokens[k].Kind == TokenKind.LParen && depth-- == 0)
                    return At(k - 1) is { Kind: TokenKind.Word } w && At(k - 2)?.Kind == TokenKind.Dot && (stops || Ways.Has(w.Text));
            }

            return false;
        }

        // The place of "find" or "where" when the word at is a name its brackets give a value: .find(Name = ...)
        int? ByValuesCall(int at)
        {
            if (At(at - 1)?.Kind is not (TokenKind.LParen or TokenKind.Comma) || At(at + 1) is not { Kind: TokenKind.Operator, Text: "=" }) return null;
            var depth = 0;
            for (var k = at - 1; k >= 0; k--)
            {
                if (tokens[k].Kind == TokenKind.RParen) depth++;
                else if (tokens[k].Kind == TokenKind.LParen && depth-- == 0)
                    return At(k - 1) is { Kind: TokenKind.Word } w && w.Text.ToLowerInvariant() is "find" or "where" && At(k - 2)?.Kind == TokenKind.Dot
                        ? k - 1
                        : null;
            }

            return null;
        }

        // The words of the chain before a name after a dot, first to last (a call counts by its name):
        // tables.Seats.at(0).Hand gives tables, Seats, at
        List<string> ChainBefore(int at)
        {
            var words = new List<string>();
            var k = at - 1; // the dot
            while (At(k)?.Kind == TokenKind.Dot)
            {
                k--;
                if (At(k)?.Kind == TokenKind.RParen)
                {
                    var depth = 0;
                    for (; k >= 0; k--)
                    {
                        if (tokens[k].Kind == TokenKind.RParen) depth++;
                        else if (tokens[k].Kind == TokenKind.LParen && --depth == 0) break;
                    }

                    k--;
                }

                if (At(k) is not { Kind: TokenKind.Word } word) break;
                words.Insert(0, word.Text);
                k--;
            }

            return words;
        }

        // What a chain says the name is a column of: row.X, row.next.X ("row"); tables.T.X, tables.T.at(0).X (T);
        // v0.52: lane.X, lane.next.X for a named row of Lanes (Lanes)
        string? ColumnOf(List<string> chain)
        {
            if (chain.Count == 0) return null;
            var first = chain[0].ToLowerInvariant();
            var last = chain[^1].ToLowerInvariant();
            var rowOnly = chain.Skip(1).All(w => w.ToLowerInvariant() is "next" or "previous");
            if (rows.TryGetValue(chain[0], out var named) && rowOnly) return named;
            if (first == "row" && rowOnly) return "row";
            if (first == "tables" && chain.Count >= 2 && (chain.Count == 2 || (chain.Count == 3 && last == "at"))) return chain[1];
            return null;
        }

        // The named value a word is compared with, right before or after it: game.Lead = None, None <> this.Suit
        string? ComparedWith(int at)
        {
            static bool Compares(Token? t) => t is { Kind: TokenKind.Operator, Text: "=" or "<>" or "<" or ">" or "<=" or ">=" };
            if (Compares(At(at - 1)) && At(at - 2) is { Kind: TokenKind.Word } left && At(at - 3)?.Kind == TokenKind.Dot) return left.Text;
            if (!Compares(At(at + 1))) return null;
            var end = at + 2;
            while (At(end + 1)?.Kind == TokenKind.Dot && At(end + 2)?.Kind == TokenKind.Word) end += 2;
            return end > at + 2 && At(end + 1)?.Kind != TokenKind.LParen ? At(end)!.Text : null;
        }
    }

    /// <summary>What "row" written where it has no meaning is told.</summary>
    public static string NoRow => RowNode.NoRow;

    /// <summary>Whether a formula says "row" (v0.50), outside quotes and not as a named value or after a dot.</summary>
    public static bool UsesRow(string? text, IEnumerable<string>? locals = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            var tokens = Tokenize(text);
            var named = (locals ?? Array.Empty<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Kind == TokenKind.Word && i + 1 < tokens.Count && tokens[i + 1].Kind == TokenKind.Arrow) named.Add(tokens[i].Text);
            }

            return tokens.Where((t, i) => t.Kind == TokenKind.Word && string.Equals(t.Text, "row", StringComparison.OrdinalIgnoreCase) &&
                                          (i == 0 || tokens[i - 1].Kind != TokenKind.Dot) && !named.Contains(t.Text)).Any();
        }
        catch (ExpressionException)
        {
            return false;
        }
    }

    /// <summary>The text with each (Start, End) range replaced, as written in <see cref="NameAt"/> places.</summary>
    public static string ReplaceAt(string text, IEnumerable<(int Start, int End, string Text)> edits)
    {
        var result = new StringBuilder(text);
        foreach (var (start, end, replacement) in edits.OrderByDescending(e => e.Start))
            result.Remove(start, end - start).Insert(start, replacement);
        return result.ToString();
    }

    /// <summary>
    /// What every value has after a dot (v0.49, for telling a missing name from an engine word): a list's (from
    /// <see cref="Member.ListHas"/>, so the two stay in step), a card's cell, a player's name and team, a team's
    /// name and players, a cell's cards. A game's own variables and columns come on top of these.
    /// </summary>
    public static readonly IReadOnlySet<string> BuiltInMembers = Member.ListHas.Split(',')
        .Select(m => m.Trim().Split('(')[0].Trim())
        .Concat(new[] { "cell", "name", "team", "players", "cards", "of" }).Concat(PlaceWords) // (v0.53: lane.Damage.of(me))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The words a formula reads as the engine's own (me, here, this, game, row, and, or, not, yes...): never a game's name.</summary>
    public static bool IsEngineWord(string word) => Keywords.Contains(word.Trim());

    /// <summary>Whether a name can stand on its own in a formula: a word, or words with spaces between.</summary>
    public static bool IsPlainName(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^[\p{L}_][\p{L}\p{N}_]*( [\p{L}\p{N}_]+)*$");

    /// <summary>
    /// Whether a name can be written after a dot (v0.50): one word of letters, digits and _ (Lead_Suit), not
    /// starting with a digit. A variable, a column, a table and a function are named this way.
    /// </summary>
    public static bool IsDotName(string name) => System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^[\p{L}_][\p{L}\p{N}_]*$");

    /// <summary>The words formulas themselves use (v0.50): no variable, column, table or function may be called so.</summary>
    /// <summary>v0.50: the words read after a dot whatever the game holds (see <see cref="NameProblem"/>).</summary>
    public static readonly IReadOnlySet<string> DotWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "players", "teams", "name", "next", "previous" };

    public static readonly IReadOnlySet<string> LanguageWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "game", "row", "tables", "owner", "me", "this", "here", "and", "or", "not", "true", "false", "yes", "no", "top", "moved", "changed" };

    /// <summary>
    /// Why a name can't be a variable's, column's, table's or function's (v0.50), or null when it can: one word of
    /// letters, digits and _, not a word formulas use, and (for what is read after a list) not a list's own word.
    /// </summary>
    public static string? NameProblem(string name, bool readFromLists = true)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) return "A name can't be empty.";
        if (!IsDotName(trimmed))
        {
            var suggested = System.Text.RegularExpressions.Regex.Replace(trimmed, @"[^\p{L}\p{N}_]+", "_").Trim('_');
            if (suggested.Length == 0 || char.IsDigit(suggested[0])) suggested = "Lead_Suit";
            return $"\"{trimmed}\" can't be a name: a name is one word of letters, digits and _, not starting with a digit ({suggested}), so a formula can write it after a dot.";
        }

        if (LanguageWords.Contains(trimmed))
            return $"\"{trimmed}\" is a word formulas use ({trimmed.ToLowerInvariant()}.), so it can't be a name.";
        // v0.50: words formulas read after a dot whatever the game holds (game.players, game.teams, me.name,
        // row.next, row.previous): a name of the game's own there would never be read
        if (DotWords.Contains(trimmed))
            return $"\"{trimmed}\" is a word formulas already read after a dot (game.players, game.teams, me.name, row.next, row.previous), so it can't be a name.";
        // (v0.61: random came later, and a game may have such a name already: there its own is read)
        if (readFromLists && Member.ListOwn.Contains(trimmed) && !trimmed.Equals("random", StringComparison.OrdinalIgnoreCase))
            return $"\"{trimmed}\" is a word every list has ({trimmed.ToLowerInvariant()}), so game.players.{trimmed} would not read it: choose another name.";
        return null;
    }
}

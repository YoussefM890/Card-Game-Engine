using System.Text;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>What a name written in a formula is, by where it stands (v0.48, for "used in" and rename).</summary>
public enum NameKindEnum
{
    /// <summary>Inside [ ], before any colon: a variable, a table's column ("Hand", "Seats.Hand"), a card variable.</summary>
    Reference,

    /// <summary>Inside [ ], after a colon: a player or side's name, a Cards or Cell variable, a column, a number, "me".</summary>
    Owner,

    /// <summary>After a dot, not called: player.Score, card.[Point Value] (a variable of that owner, or a built-in).</summary>
    Member,

    /// <summary>A word before ( that is not after a dot: one of the game's functions (or a built-in one).</summary>
    Call,

    /// <summary>A word on its own (Hearts, North): a choice, a player's or a side's name, or plain text.</summary>
    Word,

    /// <summary>Quoted text, or a multi-word name written without quotes ("Round over").</summary>
    Text,
}

/// <summary>A name in a formula and where it stands in the text as written (End is one past its last character).</summary>
/// <param name="About">
/// For a word or a quoted text compared with a [reference] ([Lead] = None, Jack &lt; [Rank:here]): that reference's
/// name ("Lead", "Rank"), so the word is known to be one of its choices. Null: compared with nothing named.
/// </param>
public sealed record NameAt(NameKindEnum Kind, string Name, int Start, int End, string? About = null);

public static partial class Expression
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
        { "and", "or", "not", "true", "false", "yes", "no", "me", "here", "this" };

    /// <summary>
    /// Every name a formula writes, with its place in the text (read from the formula's words, never by searching
    /// its text, so [Bid] is not found in [Bidder] nor in quoted text that merely says Bid). Names it reads as they
    /// are (a function's inputs, the item of where(c =&gt; ...)) are left out. Throws ExpressionException when the
    /// text is not made of a formula's words.
    /// </summary>
    /// <param name="names">The game's multi-word names (<see cref="MultiWordNames"/>).</param>
    /// <param name="locals">A function's inputs and names.</param>
    public static List<NameAt> NamesIn(string text, IReadOnlyList<string>? names, IEnumerable<string>? locals = null)
    {
        var added = new List<int>();
        var quoted = QuoteKnownNames(text, names, added);
        var found = new List<NameAt>();
        Find(quoted, 0, locals?.ToList() ?? new List<string>(), found);
        // Back to the text as it was written: every quote put in before a place shifts it by one
        return found.Select(n => n with
        {
            Start = n.Start - added.Count(a => a < n.Start),
            End = n.End - added.Count(a => a < n.End),
        }).ToList();
    }

    private static void Find(string text, int offset, List<string> locals, List<NameAt> found)
    {
        var tokens = Tokenize(text);
        var items = tokens.Where((t, i) => t.Kind == TokenKind.Word && i + 1 < tokens.Count && tokens[i + 1].Kind == TokenKind.Arrow)
            .Select(t => t.Text).ToList();
        bool IsLocal(string word) => locals.Contains(word, StringComparer.OrdinalIgnoreCase) || items.Contains(word, StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            var before = i > 0 ? tokens[i - 1] : null;
            var next = i + 1 < tokens.Count ? tokens[i + 1] : null;
            var afterDot = before?.Kind == TokenKind.Dot;
            switch (token.Kind)
            {
                case TokenKind.Reference when afterDot:
                    Inside(token, (name, start, end) => found.Add(new(NameKindEnum.Member, name, start, end)), whole: true);
                    break;
                case TokenKind.Reference when before is { Kind: TokenKind.Reference or TokenKind.RParen } ||
                                              before is { Kind: TokenKind.Word } w && !Keywords.Contains(w.Text):
                    // A place in a list right after it ([Hand][0], [Hand][[Pick]]): a formula of its own
                    var inner = text[(token.Start + 1)..(token.End - 1)];
                    try
                    {
                        Find(inner, offset + token.Start + 1, locals, found);
                    }
                    catch (ExpressionException)
                    {
                        // not a formula's words: the checker says so
                    }

                    break;
                case TokenKind.Reference:
                    var first = true;
                    Inside(token, (name, start, end) =>
                    {
                        var kind = first ? NameKindEnum.Reference : NameKindEnum.Owner;
                        first = false;
                        // v0.49: an owner that is a function's input or a list's item ([Rank:c]) is read as it is, like the item
                        if (kind == NameKindEnum.Owner && IsLocal(name)) return;
                        found.Add(new(kind, name, start, end));
                    }, whole: false);
                    break;
                case TokenKind.Word when afterDot:
                    if (next?.Kind != TokenKind.LParen) found.Add(new(NameKindEnum.Member, token.Text, offset + token.Start, offset + token.End));
                    break;
                case TokenKind.Word when next?.Kind == TokenKind.LParen:
                    found.Add(new(NameKindEnum.Call, token.Text, offset + token.Start, offset + token.End));
                    break;
                case TokenKind.Word when next?.Kind == TokenKind.Arrow || Keywords.Contains(token.Text) || IsLocal(token.Text):
                    break;
                case TokenKind.Word:
                    found.Add(new(NameKindEnum.Word, token.Text, offset + token.Start, offset + token.End, ComparedWith(i)));
                    break;
                case TokenKind.Text:
                    found.Add(new(NameKindEnum.Text, token.Text, offset + token.Start + 1, offset + token.End - 1, ComparedWith(i)));
                    break;
            }
        }

        // The [reference] a word is compared with, right before or after it: [Lead] = None, None <> [Lead:me]
        string? ComparedWith(int at)
        {
            static bool Compares(Token? t) => t is { Kind: TokenKind.Operator, Text: "=" or "<>" or "<" or ">" or "<=" or ">=" };
            Token? At(int k) => k >= 0 && k < tokens.Count ? tokens[k] : null;
            Token? reference = null;
            if (Compares(At(at - 1)) && At(at - 2) is { Kind: TokenKind.Reference } left && At(at - 3)?.Kind != TokenKind.Dot) reference = left;
            else if (Compares(At(at + 1)) && At(at + 2) is { Kind: TokenKind.Reference } right &&
                     At(at + 3)?.Kind is not (TokenKind.Dot or TokenKind.Reference)) reference = right;
            if (reference == null) return null;
            var name = reference.Text.Split(':')[0].Trim();
            return name.Length > 0 ? name : null;
        }

        // The names inside [ ], split at the colons, each trimmed, with their places
        void Inside(Token token, Action<string, int, int> add, bool whole)
        {
            var from = token.Start + 1;
            var inner = text[from..(token.End - 1)];
            var parts = whole ? new[] { inner } : inner.Split(':');
            var at = 0;
            foreach (var part in parts)
            {
                var trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    var start = from + at + part.IndexOf(trimmed, StringComparison.Ordinal);
                    add(trimmed, offset + start, offset + start + trimmed.Length);
                }

                at += part.Length + 1;
            }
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
        .Concat(new[] { "cell", "name", "team", "players", "cards" })
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The words a formula reads as the engine's own (me, here, this, and, or, not, yes, no...): never a game's name.</summary>
    public static bool IsEngineWord(string word) => Keywords.Contains(word.Trim());

    /// <summary>Whether a name can stand on its own in a formula: a word, or words with spaces between.</summary>
    public static bool IsPlainName(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^[\p{L}_][\p{L}\p{N}_]*( [\p{L}\p{N}_]+)*$");
}

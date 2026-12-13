using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>What the code that moves cells must know about a game to read its formulas (see Engine/Cells/CellMoves).</summary>
public sealed class FormulaCells
{
    /// <summary>The game's multi-word names (<see cref="Expression.MultiWordNames"/>).</summary>
    public IReadOnlyList<string>? Names { get; init; }

    /// <summary>Whether [Name:12] reads a card at cell 12 (false: the name is a game, player or team variable).</summary>
    public required Func<string, bool> ReadsACard { get; init; }

    /// <summary>Whether [Name] is a Cell variable, so [Name] = 12 names cell 12.</summary>
    public required Func<string, bool> HoldsACell { get; init; }

    /// <summary>The cell's new number.</summary>
    public required Func<int, int> NewNumber { get; init; }
}

public static partial class Expression
{
    /// <summary>
    /// The formula with every cell it names by number given its new number: [Rank:16], the cells of cards(),
    /// total(), adds(), rank(), suit() and from(), and a cell compared with a number (here = 12, [Spot] = 12).
    /// Everything else stays as written, spaces included. A cell that is worked out (10 + [Seat]) or compared
    /// by order (here &lt; 12) can't be given a new number: <paramref name="unsure"/> gets a line about each.
    /// Throws ExpressionException when the text is not a formula.
    /// </summary>
    /// <param name="isCell">The whole formula stands where a cell goes (a part of a cells setting).</param>
    public static string MoveCells(string text, FormulaCells game, bool isCell, List<string> unsure)
    {
        var added = new List<int>();
        var quoted = QuoteKnownNames(text, game.Names, added);
        var parser = new Parser(Tokenize(quoted), quoted);
        var root = parser.ParseExpression();
        parser.ExpectEnd();

        var edits = new List<(int Start, int End, string Text)>();
        Visit(root, isCell);
        if (edits.Count == 0) return text;

        // Back to the text as it was written: every quote put in before a place shifts it by one
        var result = new StringBuilder(text);
        foreach (var (start, end, replacement) in edits.OrderByDescending(e => e.Start))
        {
            var shift = added.Count(a => a < start);
            result.Remove(start - shift, end - start).Insert(start - shift, replacement);
        }

        return result.ToString();

        string Written(Node node) => node switch
        {
            Literal { Source: { } t } => quoted[t.Start..t.End],
            Reference { Source: { } t } => quoted[t.Start..t.End],
            _ => text,
        };

        // A whole number written out, zero or more: the only thing that can be a cell number
        int? Number(Node node) =>
            node is Literal { Source: { } t } && int.TryParse(t.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                ? n
                : null;

        bool GivesACell(Node node) => node is Here || node is Call { Name: "from" } ||
                                      node is Reference { Owner: null } r && game.HoldsACell(r.Name);

        void Visit(Node node, bool cell)
        {
            if (cell)
            {
                if (Number(node) is { } number)
                {
                    var token = ((Literal)node).Source!;
                    edits.Add((token.Start, token.End, game.NewNumber(number).ToString(CultureInfo.InvariantCulture)));
                    return;
                }

                // A Cards or Cell variable, "here", from(...) and a player's or a Cards variable's own number name
                // no cell by number; anything else works a cell out
                if (node is not (Reference or Here or Call { Name: "from" } or Arithmetic { IsNegativeNumber: true }))
                    unsure.Add($"\"{text}\" works a cell number out, so it could not be given its new number");
            }

            switch (node)
            {
                case Reference { Source: { } token, Owner: { } owner } reference
                    when int.TryParse(owner, NumberStyles.None, CultureInfo.InvariantCulture, out var at) &&
                         game.ReadsACard(reference.Name):
                    var written = quoted[token.Start..token.End];
                    var moved = Regex.Replace(written, @":(\s*)\d+(\s*)\]$",
                        m => $":{m.Groups[1].Value}{game.NewNumber(at).ToString(CultureInfo.InvariantCulture)}{m.Groups[2].Value}]");
                    edits.Add((token.Start, token.End, moved));
                    break;
                case Call call:
                    for (var i = 0; i < call.Parts.Count; i++) Visit(call.Parts[i], call.TakesCellAt(i));
                    break;
                case Comparison comparison:
                    var (left, right) = (comparison.Parts[0], comparison.Parts[1]);
                    var leftIsNumber = GivesACell(right) && Number(left) != null;
                    var rightIsNumber = GivesACell(left) && Number(right) != null;
                    if ((leftIsNumber || rightIsNumber) && comparison.Op is not ("=" or "<>"))
                    {
                        unsure.Add($"\"{text}\" compares cells by their order ({Written(leftIsNumber ? left : right)}), " +
                                   "which a move can change");
                        leftIsNumber = rightIsNumber = false;
                    }

                    Visit(left, leftIsNumber);
                    Visit(right, rightIsNumber);
                    break;
                default:
                    foreach (var part in node.Parts) Visit(part, false);
                    break;
            }
        }
    }
}

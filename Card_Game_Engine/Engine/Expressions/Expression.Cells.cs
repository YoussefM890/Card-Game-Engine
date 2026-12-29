using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>What the code that moves cells must know about a game to read its formulas (see Engine/Cells/CellMoves).</summary>
public sealed class FormulaCells
{
    /// <summary>The game's multi-word names (<see cref="Expression.MultiWordNames"/>).</summary>
    public IReadOnlyList<string>? Names { get; init; }

    /// <summary>Whether game.Name is a Cell variable, so game.Name = 12 names cell 12.</summary>
    public required Func<string, bool> HoldsACell { get; init; }

    /// <summary>v0.61: whether a table found by cells has a column of this name, so .Up is that and leads to no cell.</summary>
    public Func<string, bool> OwnColumn { get; init; } = _ => false;

    /// <summary>The cell's new number.</summary>
    public required Func<int, int> NewNumber { get; init; }

    /// <summary>v0.54: what to write in place of a cell's number instead (its name in code); null = its new number.</summary>
    public Func<int, string?>? NewText { get; init; }
}

public static partial class Expression
{
    /// <summary>
    /// The formula with every cell it names by number given its new number: cell(16), the cells of cards(),
    /// total(), adds(), rank(), suit() and from(), and a cell compared with a number (here = 12, game.Spot = 12).
    /// Everything else stays as written, spaces included. A cell that is worked out (10 + game.Seat) or compared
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
        var cellItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // (v0.61: c in until c => c = 12)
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
                                      node is Reference { Owner: null } r && game.HoldsACell(r.Name) ||
                                      // v0.61: a cell reached from another (here.up = 12), one of a way's, each of them
                                      node is LocalRef item && cellItems.Contains(item.Name) ||
                                      node is Member m && !game.OwnColumn(m.Name) && (m.LeadsToACell || m.KeepsItems(one: true) && GivesCells(m.On));

        // v0.61: a way's cells, or some of them
        bool GivesCells(Node node) => node is Member m && !game.OwnColumn(m.Name) && (m.IsAPath || m.KeepsItems(one: false) && GivesCells(m.On));

        // The question about each cell of a way: its item is a cell inside
        void Each(Lambda each)
        {
            var added = cellItems.Add(each.Item);
            Visit(each.Body, false);
            if (added) cellItems.Remove(each.Item);
        }

        void Visit(Node node, bool cell)
        {
            if (cell)
            {
                if (Number(node) is { } number)
                {
                    var token = ((Literal)node).Source!;
                    edits.Add((token.Start, token.End, game.NewText?.Invoke(number) ?? game.NewNumber(number).ToString(CultureInfo.InvariantCulture)));
                    return;
                }

                // A Cards or Cell variable, "here", from(...), a column (me.Spot) and a player's or a Cards
                // variable's own number name no cell by number; nor does a word (a function's input: suit(hand, Hearts))
                // or the item of a list. Anything else works a cell out
                if (node is not (Reference or Member or Here or Literal or LocalRef or Call { Name: "from" } or Arithmetic { IsNegativeNumber: true }))
                    unsure.Add($"\"{text}\" works a cell number out, so it could not be given its new number");
            }

            switch (node)
            {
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
                case Stop stop:
                    Each(stop.Each);
                    break;
                case Member member when GivesCells(member.On):
                    Visit(member.On, false);
                    foreach (var arg in member.Args)
                        if (arg is Lambda each) Each(each);
                        else Visit(arg, false);
                    break;
                default:
                    foreach (var part in node.Parts) Visit(part, false);
                    break;
            }
        }
    }
}

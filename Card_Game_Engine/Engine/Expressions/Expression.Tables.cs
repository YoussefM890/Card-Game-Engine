namespace Card_Game_Engine.Engine.Expressions;

/// <summary>One [reference] of a formula and how it is read.</summary>
/// <param name="Name">What is before the colon.</param>
/// <param name="Owner">What is after it (null: nothing).</param>
/// <param name="ListPlace">It stands where a list goes: cards([Hand]), max([Power]), a rule's cells.</param>
public sealed record FormulaReference(string Name, string? Owner, bool ListPlace);

public static partial class Expression
{
    /// <summary>
    /// Every [reference] of a formula with how it is read, without working anything out: for checking a game's
    /// tables (a column read as one value must say which row). Throws ExpressionException when the text is not
    /// a formula.
    /// </summary>
    /// <param name="listPlace">The whole formula stands where a list goes (a part of a cells setting).</param>
    public static List<FormulaReference> References(string text, IReadOnlyList<string>? knownNames, bool listPlace = false)
    {
        var quoted = QuoteKnownNames(text, knownNames);
        var parser = new Parser(Tokenize(quoted), quoted);
        var root = parser.ParseExpression();
        parser.ExpectEnd();

        var found = new List<FormulaReference>();
        Visit(root, listPlace);
        return found;

        void Visit(Node node, bool list)
        {
            if (node is Reference reference) found.Add(new(reference.Name, reference.Owner, list));
            else if (node is Call call)
                for (var i = 0; i < call.Parts.Count; i++)
                    Visit(call.Parts[i], call.SpreadsAt(i));
            else
                foreach (var part in node.Parts)
                    Visit(part, false);
        }
    }

    /// <summary>
    /// The number a formula of only written numbers gives ("40 + 3"); null when it reads anything (a variable, a
    /// function, a name). Such a formula is as fixed as a number, so the checker can say when it is out of range.
    /// </summary>
    public static double? FixedNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var parser = new Parser(Tokenize(text), text);
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            return OnlyNumbers(root) ? root.Evaluate(null!).AsNumber() : null;
        }
        catch (Exception e) when (e is ExpressionException or NullReferenceException)
        {
            return null;
        }

        static bool OnlyNumbers(Node node) => node switch
        {
            Literal { Source: not null } => true,
            Arithmetic arithmetic => arithmetic.IsNegativeNumber || arithmetic.Parts.All(OnlyNumbers),
            // (functions that only reckon: max(2, 100 / 4))
            Call { Name: "max" or "min" or "sum" or "avg" or "count" or "abs" or "mod" } call => call.Parts.All(OnlyNumbers),
            _ => false,
        };
    }
}

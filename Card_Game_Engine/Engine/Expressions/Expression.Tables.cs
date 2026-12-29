namespace Card_Game_Engine.Engine.Expressions;

public static partial class Expression
{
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
            return FixedNumber(root);
        }
        catch (Exception e) when (e is ExpressionException or NullReferenceException)
        {
            return null;
        }
    }

    /// <summary>The same for a part of a formula.</summary>
    private static double? FixedNumber(Node part)
    {
        try
        {
            return OnlyNumbers(part) ? part.Evaluate(null!).AsNumber() : null;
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

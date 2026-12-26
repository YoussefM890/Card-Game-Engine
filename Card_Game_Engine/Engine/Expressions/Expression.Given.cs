using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Expressions;

public static partial class Expression
{
    /// <summary>
    /// v0.57: the names a formula may give where one of a list goes (a sound, an icon), as far as that can be told without
    /// playing: the words of every branch of an if(), and the choices of a choice variable. Empty when it can't be read.
    /// </summary>
    public static List<string> NamesGiven(string text, FormulaSchema schema, IReadOnlyList<string>? knownNames = null, GameTable? row = null,
        Card_Game_Engine.Engine.Running.RuleWords? words = null)
    {
        var given = new List<string>();
        try
        {
            var quoted = QuoteKnownNames(text, knownNames);
            var parser = new Parser(Tokenize(quoted), quoted, null, schema.FunctionNames);
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            var env = new TypeEnv(schema) { RowTable = row, Words = words };
            Walk(root);

            void Walk(Node node)
            {
                if (node is Call { Name: "if" } && node.Parts.Count == 3)
                {
                    Walk(node.Parts[1]);
                    Walk(node.Parts[2]);
                }
                else if (node is Literal literal)
                {
                    if ((literal.Word ?? literal.Quoted) is { } written) given.Add(written.Text);
                }
                else if (env.Typed(node) is { Kind: FormulaKind.Choice, Of: { } of } &&
                         schema.Variables.FirstOrDefault(v => v.Type == VariableTypeEnum.Enum && string.Equals(v.Name.Trim(), of, StringComparison.OrdinalIgnoreCase)) is { } variable)
                {
                    given.AddRange(variable.Options.Select(o => o.Name.Trim()));
                }
            }
        }
        catch (ExpressionException)
        {
            // Can't be read: the checker says so
        }

        return given.Where(g => g.Length > 0).Distinct().ToList();
    }
}

using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>
/// v0.61: a formula asked chance for something chance can't give right now: a highest number below the lowest, half a card. Only
/// the values of the moment make it so, so a function tried with sample values is not told off for it.
/// </summary>
public class ChanceException : ExpressionException
{
    public ChanceException(string message) : base(message)
    {
    }
}

/// <summary>
/// Chance in formulas (v0.61): random(1, 6) is a whole number from 1 to 6, .random one item of a list, .random(3) three
/// different ones. It may be asked only where a formula is worked out once (<see cref="ExpressionContext.MayDraw"/>): a step's
/// boxes, a start value, a timer's time. The chance itself is the room's (<see cref="Card_Game_Engine.Engine.Running.Chance"/>).
/// </summary>
public static partial class Expression
{
    /// <summary>The highest and the lowest number random() takes (a number variable holds no more than about twice that).</summary>
    private const double MostRandom = 1_000_000_000;

    private const string NothingToChoose =
        ".random: the list is empty, so there is nothing to choose from. Ask first whether something is there, e.g. with .count > 0.";

    /// <summary>What is said where chance can't be asked, with what to do instead.</summary>
    /// <param name="what">The word that asks it: "random()", ".random", or one of the game's own functions, "roll()".</param>
    public static string NoChance(string what) =>
        $"{what} gives something else each time it is worked out, and what stands here is worked out again and again. Let a step keep it " +
        "in a variable first (Set Variable), then ask for that variable here.";

    /// <summary>
    /// The word by which a formula asks chance ("random()", ".random", or a function of the game that does, "roll()"); null: it
    /// doesn't, or it can't be read.
    /// </summary>
    /// <param name="locals">Names the formula reads besides the game's, with their types (a function's inputs).</param>
    public static string? ChanceIn(string? text, FormulaSchema schema, IReadOnlyList<string>? knownNames = null, GameTable? row = null,
        IReadOnlyDictionary<string, FormulaType>? locals = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var quoted = QuoteKnownNames(text, knownNames);
            var parser = new Parser(Tokenize(quoted), quoted, locals?.Keys, schema.FunctionNames);
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            var env = new TypeEnv(schema) { RowTable = row };
            foreach (var (name, type) in locals ?? new Dictionary<string, FormulaType>()) env.Add(name, type);
            env.Typed(root);
            return env.Chance;
        }
        catch (ExpressionException)
        {
            return null;
        }
    }

    /// <summary>Chance, once: a number from 0 up to (never) 1.</summary>
    private static double Draw(ExpressionContext context, string by)
    {
        MustDraw(context, by);
        Step().Draws++;
        return context.Room.Chance.Next();
    }

    private static void MustDraw(ExpressionContext context, string by)
    {
        if (!context.MayDraw) throw new ExpressionException(NoChance(by));
    }

    private static ExprValue RandomNumber(IReadOnlyList<Node> args, ExpressionContext context)
    {
        MustDraw(context, "random()");
        if (args.Count != 2) throw new ExpressionException(TwoNumbers);
        var (from, to) = (args[0].Evaluate(context).AsNumber(), args[1].Evaluate(context).AsNumber());
        if (RangeProblem(from, to) is { } wrong) throw new ChanceException(wrong);
        var (first, count) = (Math.Round(from), Math.Round(to) - Math.Round(from) + 1);
        return ExprValue.Of(first + Math.Min(count - 1, Math.Floor(Draw(context, "random()") * count)));
    }

    private const string TwoNumbers = "random(from, to) takes two numbers, the lowest and the highest that can come, e.g. random(1, 6).";

    /// <summary>Why no number can come from one to the other (null: one can). Told without the numbers: they may come from a card nobody sees.</summary>
    private static string? RangeProblem(double from, double to) =>
        !Whole(from) || !Whole(to) ? "random(from, to) takes whole numbers, e.g. random(1, 6), and it was given one that isn't whole."
        : Math.Abs(from) > MostRandom || Math.Abs(to) > MostRandom ? $"random(from, to) takes numbers up to {MostRandom:N0}."
        : from > to ? "random(from, to): the lowest number that can come goes first and the highest second, e.g. random(1, 6), and here the first is higher than the second."
        : null;

    private static string? ManyProblem(double count) =>
        !Whole(count) ? ".random(n) chooses so many different ones, e.g. .random(3), and it was given a number that isn't whole."
        : count < 0 ? ".random(n) chooses so many different ones, e.g. .random(3), and it was given a number below 0."
        : null;

    private static bool Whole(double number) => Math.Abs(number - Math.Round(number)) < 1e-9;

    private static ExprValue RandomItem(IReadOnlyList<ExprValue> items, ExpressionContext context)
    {
        MustDraw(context, ".random");
        if (items.Count == 0) throw new NothingYetException(NothingToChoose);
        return items[Place(items.Count, context)];
    }

    /// <summary>So many different ones (all of them when there aren't more), in the order chance gave them.</summary>
    private static List<ExprValue> RandomItems(IReadOnlyList<ExprValue> items, ExprValue howMany, ExpressionContext context)
    {
        MustDraw(context, ".random");
        var count = howMany.AsNumber();
        if (ManyProblem(count) is { } wrong) throw new ChanceException(wrong);
        var left = items.ToList();
        var chosen = new List<ExprValue>();
        while (chosen.Count < count && left.Count > 0)
        {
            var at = Place(left.Count, context);
            chosen.Add(left[at]);
            (left[at], left[^1]) = (left[^1], left[at]);
            left.RemoveAt(left.Count - 1);
        }

        return chosen;
    }

    private static int Place(int count, ExpressionContext context) => Math.Min(count - 1, (int)(Draw(context, ".random") * count));

    private sealed partial class TypeEnv
    {
        /// <summary>The first word met that asks chance ("random()", ".random", a function of the game's own that does); null: none did.</summary>
        public string? Chance { get; private set; }

        /// <summary>random(from, to): two whole numbers, the lowest first (told of written ones).</summary>
        public FormulaType OfRandom(IReadOnlyList<Node> args)
        {
            Chance ??= "random()";
            if (args.Count != 2)
            {
                foreach (var arg in args) { if (arg is Lambda each) Misplaced(each); else Typed(arg); }
                Problems.Add(TwoNumbers);
                return FormulaType.Number;
            }

            foreach (var arg in args) { if (arg is Lambda each) Misplaced(each); else NeedsNumber(arg, "random()"); }
            var (from, to) = (FixedNumber(args[0]), FixedNumber(args[1]));
            // (one written number can be told on its own: it is compared with itself)
            if ((from ?? to) is { } some && RangeProblem(from ?? some, to ?? some) is { } wrong) Problems.Add(wrong);
            return FormulaType.Number;
        }

        /// <summary>A game from before .random may have a value of its own called so: that one is read of every item.</summary>
        private bool HoldsOwnRandom(FormulaType item, string name)
        {
            return item.Kind switch
            {
                FormulaKind.Row => item.Of != null && Schema.Table(item.Of)?.Column(name) != null,
                FormulaKind.Card => Schema.Owned(name, VariableScopeEnum.Card) != null,
                FormulaKind.Player => Schema.Owned(name, VariableScopeEnum.Player, VariableScopeEnum.Team) != null || Schema.Keyed(name, ColumnTypeEnum.Player, ColumnTypeEnum.Players) != null
                                      || Schema.Timers.Any(t => t.Each && string.Equals(t.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)),
                FormulaKind.Team => Schema.Owned(name, VariableScopeEnum.Team) != null || Schema.Keyed(name, ColumnTypeEnum.Team) != null,
                FormulaKind.Cell => Schema.Keyed(name, ColumnTypeEnum.Cell, ColumnTypeEnum.Cells) != null,
                _ => false,
            };
        }
    }
}

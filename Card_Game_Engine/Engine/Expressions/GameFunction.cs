namespace Card_Game_Engine.Engine.Expressions;

/// <summary>One input of a game's own function: the name its formula reads it by, and its type.</summary>
public class FunctionInput
{
    public string Name { get; set; } = "";

    /// <summary>number, yesNo, text, player, team, cell, card, "choice of Suit", "list of card" (<see cref="FormulaType"/>).</summary>
    public string Type { get; set; } = "number";
}

/// <summary>A value a function works out once under a name, for its formula (and the names after it) to read.</summary>
public class FunctionName
{
    public string Name { get; set; } = "";
    public string Formula { get; set; } = "";
}

/// <summary>
/// A function of the game's own (v0.47, <c>functions</c> in the game file): a question written once and asked
/// anywhere a formula goes, e.g. isSet([Meld:me].cards). It takes typed inputs, gives one answer (its type worked out from
/// the formula, <see cref="FormulaSchema.AnswerOf"/>) and never
/// changes the game. It reads its inputs and the game (variables, tables, cells), not "here", the current card or
/// the current player of the place that asks: those are passed in as inputs. It may call other functions and
/// itself (up to <see cref="Expression.DeepestCalls"/> deep).
/// </summary>
public class GameFunction
{
    /// <summary>A number of its own among the game's functions, for a variant to say which one it changes.</summary>
    public int? Id { get; set; }

    /// <summary>One word (letters, digits, _): what formulas call it by.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    /// <summary>What it answers, in plain words (for people and the AI; the engine ignores it).</summary>
    public string? Description { get; set; }

    public List<FunctionInput> Inputs { get; set; } = new();

    /// <summary>
    /// Optional values worked out under a name before the answer, each reading the inputs and the names above it.
    /// A name is only worked out when something reads it.
    /// </summary>
    public List<FunctionName>? With { get; set; }

    /// <summary>The answer.</summary>
    public string Formula { get; set; } = "";

    /// <summary>"isSet(cards)": how it is shown in messages.</summary>
    public string Signature() => $"{Name.Trim()}({string.Join(", ", Inputs.Select(i => i.Name.Trim()))})";
}

/// <summary>A loaded game's own functions, by name.</summary>
public sealed class GameFunctions
{
    private readonly Dictionary<string, GameFunction> _byName = new(StringComparer.OrdinalIgnoreCase);

    public GameFunctions(List<GameFunction>? functions)
    {
        All = functions ?? new();
        foreach (var function in All)
            if (!string.IsNullOrWhiteSpace(function.Name))
                _byName.TryAdd(function.Name.Trim(), function);
    }

    public List<GameFunction> All { get; }

    public GameFunction? Find(string name) => _byName.GetValueOrDefault(name.Trim());
}

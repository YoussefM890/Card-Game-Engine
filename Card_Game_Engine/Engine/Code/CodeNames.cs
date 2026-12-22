using System.Text;
using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Code;

/// <summary>
/// v0.54 (Create with AI writes code): the names code uses for the engine's own things, by one rule, so a new
/// action, setting, choice or property gets its code form without anyone writing it:
/// <list type="bullet">
/// <item>an action, trigger or setting: its Key in snake_case (moveCard is move_card), or its Code where that
/// reads badly (move_cards);</item>
/// <item>a choice of a setting: its Display in snake_case ("Big, in the middle" is big_in_the_middle), or its Key;</item>
/// <item>a property of the game file: its name in snake_case (availableWhen is available_when);</item>
/// <item>an enum's member: its name in snake_case (DoubleClick is double_click).</item>
/// </list>
/// The reader also takes the other spellings a model plausibly writes (the Key's or the Display's snake_case).
/// </summary>
public static partial class CodeNames
{
    /// <summary>Python's own words: no code name is one (a game's name that is one gets a _ after it).</summary>
    public static readonly HashSet<string> PythonWords = new(StringComparer.Ordinal)
    {
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del",
        "elif", "else", "except", "finally", "for", "from", "global", "if", "import", "in", "is", "lambda",
        "nonlocal", "not", "or", "pass", "raise", "return", "try", "while", "with", "yield",
    };

    /// <summary>camelCase or PascalCase to snake_case: availableWhen is available_when, DoubleClick double_click.</summary>
    public static string Snake(string name)
    {
        var result = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                var afterLower = i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]));
                var beforeLower = i > 0 && i + 1 < name.Length && char.IsUpper(name[i - 1]) && char.IsLower(name[i + 1]);
                if (result.Length > 0 && result[^1] != '_' && (afterLower || beforeLower)) result.Append('_');
                result.Append(char.ToLowerInvariant(c));
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    /// <summary>snake_case to camelCase: available_when is availableWhen (a trailing _ of a Python word goes).</summary>
    public static string Camel(string snake)
    {
        var name = snake.EndsWith('_') && snake.Length > 1 ? snake[..^1] : snake;
        var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return name;
        return parts[0] + string.Concat(parts.Skip(1).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    }

    /// <summary>Words as one snake_case name: "Big, in the middle" is big_in_the_middle, "Mover's team" movers_team.</summary>
    public static string Words(string text)
    {
        var plain = text.Replace("'", "").Replace("\u2019", "");
        var name = Regex.Replace(plain.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "_").Trim('_');
        if (name.Length == 0) return "_";
        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    /// <summary>A name code may use as it is: a Python identifier that is not one of Python's words.</summary>
    public static bool IsIdentifier(string name) =>
        name.Length > 0 && (char.IsLetter(name[0]) || name[0] == '_') && name.All(c => char.IsLetterOrDigit(c) || c == '_') &&
        name.All(c => c < 128) && !PythonWords.Contains(name);

    /// <summary>The name with a _ after it when it is one of Python's words (from is from_).</summary>
    public static string Safe(string name) => PythonWords.Contains(name) ? name + "_" : name;

    // ---------------------------------------------------------------- the catalog

    /// <summary>An action's or trigger's name in code.</summary>
    public static string Of(ElementDefinition element) => element.Code ?? Safe(Snake(element.Key));

    /// <summary>A setting's name in code.</summary>
    public static string Of(ParameterDefinition parameter) => parameter.Code ?? Safe(Snake(parameter.Key));

    /// <summary>A setting's choice's name in code.</summary>
    public static string Of(OptionDefinition option) => option.Key ?? Safe(Words(option.Display));

    /// <summary>An enum member's name in code (GridItemVisibility.Hidden is hidden).</summary>
    public static string Of(Enum value) => Safe(Snake(value.ToString()));

    /// <summary>Every spelling the reader takes for an action or trigger: its code name, its Key's and its Display's.</summary>
    public static IEnumerable<string> Spellings(ElementDefinition element) =>
        new[] { Of(element), Safe(Snake(element.Key)), Safe(Words(element.Display)) }.Distinct();

    /// <summary>Every spelling the reader takes for a setting.</summary>
    public static IEnumerable<string> Spellings(ParameterDefinition parameter) =>
        new[] { Of(parameter), Safe(Snake(parameter.Key)), parameter.Key }.Distinct();

    /// <summary>Every spelling the reader takes for a choice of a setting: its code name and its Display's words.</summary>
    public static IEnumerable<string> Spellings(OptionDefinition option) =>
        new[] { Of(option), Safe(Words(option.Display)) }.Distinct();

    /// <summary>The action whose code name (or other spelling) this is; null when none.</summary>
    public static ActionDefinition? Action(string name) =>
        EngineRegistry.Catalog.Actions.FirstOrDefault(a => a.Key != null && Spellings(a).Contains(name));

    /// <summary>The trigger whose code name (or other spelling) this is; null when none.</summary>
    public static TriggerDefinition? Trigger(string name) =>
        EngineRegistry.Catalog.Triggers.FirstOrDefault(t => Spellings(t).Contains(name));

    /// <summary>
    /// The order a step's or trigger's settings may be given in without their names: one from each required group
    /// (its first), then every setting that is in no required group, in the catalog's order. A required setting's
    /// alternatives (from_positions for from_position) are always named.
    /// </summary>
    public static List<ParameterDefinition> InOrder(ElementDefinition element)
    {
        var groups = element.Required.Where(g => g.Length > 0).ToList();
        var inGroups = groups.SelectMany(g => g).ToHashSet();
        return groups.Select(g => element.Parameters.First(p => p.Id == g[0]))
            .Concat(element.Parameters.Where(p => !inGroups.Contains(p.Id))).ToList();
    }

    /// <summary>
    /// The settings the writer gives without their names: the required ones, and for a step with none required
    /// its first setting (a message's text, a pause's seconds, an ending's text).
    /// </summary>
    public static int Unnamed(ElementDefinition element) =>
        element.Required.Count(g => g.Length > 0) is var required and > 0 ? required
        : element is ActionDefinition && element.Parameters.Count > 0 ? 1 : 0;

    /// <summary>The setting of an action or trigger with this name in code; null when none.</summary>
    public static ParameterDefinition? Parameter(ElementDefinition element, string name) =>
        element.Parameters.FirstOrDefault(p => Spellings(p).Contains(name));

    /// <summary>The choice of a setting with this name in code; null when none.</summary>
    public static OptionDefinition? Option(ParameterDefinition parameter, string name) =>
        parameter.Options.FirstOrDefault(o => Spellings(o).Contains(name));

    /// <summary>The enum member with this name in code (or its own name); null when none.</summary>
    public static T? Member<T>(string name) where T : struct, Enum =>
        Enum.GetValues<T>().Cast<T?>().FirstOrDefault(v => Of(v!.Value) == name || v!.Value.ToString() == name);

    public static object? Member(Type type, string name) =>
        Enum.GetValues(type).Cast<Enum>().FirstOrDefault(v => Of(v) == name || v.ToString() == name);
}

using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>One value a player can choose: the stored value and what players read.</summary>
public sealed record AskChoice(string Value, string Label);

/// <summary>
/// What a player is shown to choose one variable's value (v0.41): an option in the lobby or a question asked by
/// the Ask action. Kind "choice" is a list (Choice variables, numbers with a list, players), "number" a field
/// (with Min and Max when set), "yesno" a toggle. Value is the value picked now (stored form).
/// </summary>
public sealed class AskField
{
    public int VariableId { get; init; }
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "choice";
    public List<AskChoice> Choices { get; init; } = new();
    public int? Min { get; init; }
    public int? Max { get; init; }
    public string Value { get; init; } = "";
}

/// <summary>
/// Players choosing a variable's value (v0.41): options asked at the start and the Ask action. One judge of what
/// may be asked, what the widget shows and which values are allowed, used by the lobby, the question on the
/// table, bots, Simulate and the checker, so they always agree.
/// </summary>
public static class Asking
{
    /// <summary>A Player option set to this picks a random seat when the game starts.</summary>
    public const string RandomSeat = "random";

    /// <summary>The types a player can choose a value of (Cards, Cell and player lists are picked otherwise).</summary>
    public static bool CanAsk(VariableDefinition def) =>
        def.Type is VariableTypeEnum.Number or VariableTypeEnum.Boolean or VariableTypeEnum.Enum or VariableTypeEnum.Player;

    /// <summary>A variable the host chooses in the lobby: marked, a game variable, of a type that can be asked.</summary>
    public static bool IsOption(VariableDefinition def) =>
        def.AskAtStart && def.Scope == VariableScopeEnum.Game && CanAsk(def);

    /// <summary>The widget for a variable, with <paramref name="value"/> picked.</summary>
    public static AskField Field(VariableDefinition def, string value, IReadOnlyList<Player> players,
        bool withRandomSeat = false)
    {
        var choices = new List<AskChoice>();
        var kind = "choice";
        switch (def.Type)
        {
            case VariableTypeEnum.Boolean:
                kind = "yesno";
                choices.Add(new AskChoice("true", "Yes"));
                choices.Add(new AskChoice("false", "No"));
                break;
            case VariableTypeEnum.Enum:
                choices.AddRange(def.Options.Select(o => new AskChoice(o.Id.ToString(), o.Name)));
                break;
            case VariableTypeEnum.Player:
                choices.AddRange(players.Select(p => new AskChoice(p.Id.ToString(), p.Role)));
                if (withRandomSeat) choices.Add(new AskChoice(RandomSeat, "Random"));
                break;
            case VariableTypeEnum.Number when def.Choices is { Count: > 0 } list:
                choices.AddRange(list.Distinct().Select(n => new AskChoice(n.ToString(), n.ToString())));
                break;
            default:
                kind = "number";
                break;
        }

        return new AskField
        {
            VariableId = def.Id, Name = def.Shown, Kind = kind, Choices = choices,
            Min = kind == "number" ? def.Min : null, Max = kind == "number" ? def.Max : null, Value = value,
        };
    }

    /// <summary>
    /// The stored value for what a player chose, or throws ArgumentException saying why it isn't allowed: a choice
    /// of the variable, a number of its list or inside its range, yes or no, one of the game's seats
    /// (or <see cref="RandomSeat"/> where allowed).
    /// </summary>
    public static string Check(VariableDefinition def, string? text, IReadOnlyList<Player> players,
        bool allowRandomSeat = false)
    {
        if (!CanAsk(def)) throw new ArgumentException($"{def.Shown} can't be chosen by players.");
        var input = (text ?? "").Trim();
        if (input.Length == 0) throw new ArgumentException($"Choose a value for {def.Shown}.");
        if (def.Type == VariableTypeEnum.Player && allowRandomSeat &&
            string.Equals(input, RandomSeat, StringComparison.OrdinalIgnoreCase))
            return RandomSeat;

        var value = VariableValues.Parse(def, input, players);
        if (def.Type != VariableTypeEnum.Number) return value;

        var n = int.Parse(value);
        if (def.Choices is { Count: > 0 } list)
            return list.Contains(n)
                ? value
                : throw new ArgumentException($"{def.Shown} can be {string.Join(", ", list)}, not {n}.");
        if (def.Min is { } min && n < min) throw new ArgumentException($"{def.Shown} can't be less than {min}.");
        if (def.Max is { } max && n > max) throw new ArgumentException($"{def.Shown} can't be more than {max}.");
        return value;
    }

    /// <summary>Whether a stored value may be chosen (see <see cref="Check"/>).</summary>
    public static bool Allowed(VariableDefinition def, string? value, IReadOnlyList<Player> players,
        bool allowRandomSeat = false)
    {
        try
        {
            Check(def, value, players, allowRandomSeat);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// The value to show picked: <paramref name="wanted"/> when allowed, else the first allowed value (a free
    /// number field: the nearest number in its range).
    /// </summary>
    public static string Nearest(VariableDefinition def, string? wanted, IReadOnlyList<Player> players)
    {
        if (Allowed(def, wanted, players)) return VariableValues.Parse(def, wanted, players);
        if (def.Type == VariableTypeEnum.Number && def.Choices is not { Count: > 0 })
        {
            var n = int.TryParse(wanted, out var parsed) ? parsed : 0;
            if (def.Min is { } min && n < min) n = min;
            if (def.Max is { } max && n > max) n = max;
            return n.ToString();
        }

        return Field(def, "", players).Choices.FirstOrDefault()?.Value ?? "";
    }

    /// <summary>
    /// A random allowed value (Simulate's Vary the options, bots answering at random there). Null for a number
    /// field with no list and no range: a random number from nowhere means nothing, so it keeps its default.
    /// </summary>
    public static string? RandomValue(VariableDefinition def, IReadOnlyList<Player> players, Random random)
    {
        if (def.Type == VariableTypeEnum.Number && def.Choices is not { Count: > 0 })
        {
            if (def.Min is not { } min || def.Max is not { } max || max < min) return null;
            return random.Next(min, max + 1).ToString();
        }

        var choices = Field(def, "", players).Choices;
        return choices.Count == 0 ? null : choices[random.Next(choices.Count)].Value;
    }

    /// <summary>The value as players read it, "Random" included.</summary>
    public static string Display(VariableDefinition def, string value, IReadOnlyList<Player> players) =>
        value == RandomSeat ? "Random" : VariableValues.Display(def, value, players);
}

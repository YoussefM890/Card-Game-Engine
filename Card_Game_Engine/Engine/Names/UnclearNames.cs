using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>A formula that writes a shared name without saying whose it is: [Side] for a card's Side or a column Side.</summary>
/// <param name="Name">The name as written.</param>
/// <param name="Where">The place in words ("Rule 3 (Deal): Move Cards, Which Cards").</param>
/// <param name="Pointer">The place in the game file (a JSON pointer), for a "Go to".</param>
/// <param name="Variable">The variable that has the name.</param>
/// <param name="Column">The column that has it too.</param>
public sealed record UnclearUse(string Name, string Where, string Pointer, NameHolder Variable, NameHolder Column);

/// <summary>
/// v0.49 (PO, 2026-12-17): a card, player or side variable may share its name with a table column, because each is
/// written in a way that says whose it is: the card's this.Side (or [Side:cell]), a player's [Side:me], a side's
/// [Side:Red]; the column's [Seats.Side:me], or [Seats.Side] in a rule for each row of Seats. Only [Side] alone is unclear, so the game refuses it (the
/// checker names every place, a room and Simulate won't start the game, a formula that still meets it stops).
/// A game variable has no other way to be written, so it never shares its name with a column (<see cref="OneName"/>).
/// </summary>
public sealed class UnclearNames : GameWalker
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, (NameHolder Variable, NameHolder Column)> _shared;
    private readonly List<UnclearUse> _found = new();

    private UnclearNames(JsonObject game, Dictionary<string, (NameHolder, NameHolder)> shared) : base(game)
    {
        _shared = shared;
    }

    /// <summary>The names a variable and a column share (by <see cref="OneName.Key"/>): the variable, and the first such column.</summary>
    public static Dictionary<string, (NameHolder Variable, NameHolder Column)> Shared(IReadOnlyList<NameHolder> holders)
    {
        var shared = new Dictionary<string, (NameHolder, NameHolder)>();
        foreach (var variable in holders.Where(h => h.Kind == NameKinds.Variable && h.Scoped))
            if (holders.FirstOrDefault(h => h.Kind == NameKinds.Column && OneName.Same(h.Name, variable.Name)) is { } column)
                shared.TryAdd(OneName.Key(variable.Name), (variable, column));
        return shared;
    }

    /// <summary>Every place a game file writes a shared name alone.</summary>
    public static List<UnclearUse> In(JsonObject game)
    {
        var shared = Shared(OneName.Of(game).Holders.Concat(OneName.CardReadNames(game)).ToList());
        if (shared.Count == 0) return new();
        var walker = new UnclearNames(game, shared);
        walker.Walk();
        return walker._found;
    }

    /// <summary>Every place a game (as the checker and the server hold it) writes a shared name alone.</summary>
    public static List<UnclearUse> In(CreateGame game)
    {
        if (Shared(OneName.Of(game).Holders.Concat(OneName.CardReadNames(game)).ToList()).Count == 0) return new();
        try
        {
            return In(JsonSerializer.SerializeToNode(game, FileJson) as JsonObject ?? new JsonObject());
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return new();
        }
    }

    /// <summary>What to write instead, for each of the two: "this.Side for the card's, [Seats.Side] for the column's".</summary>
    public static string HowToWrite(UnclearUse use)
    {
        var name = use.Variable.Name;
        var variable = use.Variable.Called.Contains("card", StringComparison.Ordinal) ? $"this.{Dotted(name)}"
            : use.Variable.Called.Contains("player", StringComparison.Ordinal) ? $"[{name}:me] (or another player)"
            : $"[{name}:a side's name]";
        // A column is read for one row: a player's ([Seats.Side:me]), or the row a rule for each row is at ([Seats.Side])
        return $"write {variable} for {use.Variable.Called}; for {use.Column.Called}, [{use.Column.Of}.{use.Column.Name}:me], or [{use.Column.Of}.{use.Column.Name}] in a rule for each row of {use.Column.Of}";
    }

    /// <summary>The whole message: "[Side] could be the card variable Side or the column Side of Seats: write ...".</summary>
    public static string Message(UnclearUse use) =>
        $"[{use.Name}] could be {use.Variable.Called} or {use.Column.Called}: {HowToWrite(use)}.";

    private static string Dotted(string name) => Expression.IsPlainName(name) ? name : $"[{name}]";

    // ---- the kinds of value that hold formulas (as NameUses reads them)

    protected override void Formula(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { } text && Expression.LooksLikeFormula(text)) InFormula(text);
    }

    protected override void Cells(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        foreach (var (part, _) in Parts(text))
            if (!int.TryParse(part.Trim(), out _))
                InFormula(part);
    }

    protected override void Numbers(JsonObject holder, string key)
    {
        if (holder[key] is JsonArray list)
            foreach (var item in list)
                if (Text(item) is { } text && !int.TryParse(text.Trim(), out _))
                    InFormula(text);
    }

    protected override void Message(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { } text) MapMessage(text, part => { InFormula(part); return part; });
    }

    private void InFormula(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        List<NameAt> names;
        try
        {
            names = Expression.NamesIn(text, FormulaNames, Locals);
        }
        catch (ExpressionException)
        {
            return; // not a formula the engine can read: the checker says so
        }

        foreach (var name in names.Where(n => n.Kind == NameKindEnum.Reference && !n.Name.Contains('.')))
        {
            if (!_shared.TryGetValue(OneName.Key(name.Name), out var pair) || HasOwner(text, name.End)) continue;
            _found.Add(new(name.Name.Trim(), Where, Pointer, pair.Variable, pair.Column));
        }
    }

    /// <summary>Whether the bracket goes on with an owner after the name: [Side:me], [Side : Played].</summary>
    private static bool HasOwner(string text, int end)
    {
        for (var i = end; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]) || text[i] == '"') continue;
            return text[i] == ':';
        }

        return false;
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>
/// Where each formula of a game is written (v0.49), so a checker finding about a formula can say where to go
/// (<see cref="Checks.GameCheck.At"/>). The checker reads the game as objects and names places in words; this walks
/// the file once (<see cref="GameWalker"/>, so every place a formula can be is known here the day the walker knows
/// it) and finds a formula's field by its text: a whole field, else one part of it (a cell list's "me.Hand", a
/// message's {...}), else the first field that holds it.
/// </summary>
public sealed class FormulaPlaces : GameWalker
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, string> _exact = new();
    private readonly List<(string Text, string Pointer)> _all = new();

    private FormulaPlaces(JsonObject game) : base(game)
    {
    }

    /// <summary>The places of a game file.</summary>
    public static FormulaPlaces Of(JsonObject game)
    {
        var places = new FormulaPlaces(game);
        places.Walk();
        return places;
    }

    /// <summary>The places of a game read as objects (the checker's): written as its file would be.</summary>
    public static FormulaPlaces Of(CreateGame game)
    {
        try
        {
            return Of(JsonSerializer.SerializeToNode(game, FileJson) as JsonObject ?? new JsonObject());
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return Of(new JsonObject()); // no places: findings simply have no "Go to"
        }
    }

    /// <summary>v0.52: every formula written in the game (whole fields and their parts), with its place.</summary>
    public IEnumerable<(string Text, string Pointer)> All => _exact.Select(e => (e.Key, e.Value));

    /// <summary>The pointer of the field that holds this formula (null: none does, as written).</summary>
    public string? Of(string formula)
    {
        var text = formula.Trim();
        if (text.Length == 0) return null;
        return _exact.GetValueOrDefault(text) ?? _all.FirstOrDefault(p => p.Text.Contains(text, StringComparison.Ordinal)).Pointer;
    }

    private void Add(string text, bool whole)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return;
        _exact.TryAdd(trimmed, Pointer);
        if (whole) _all.Add((trimmed, Pointer));
    }

    private void WithParts(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        Add(text, whole: true);
        foreach (var (part, _) in Parts(text)) Add(part, whole: false);
    }

    protected override void Formula(JsonObject holder, string key)
    {
        if (Text(holder[key]) is { } text) Add(text, whole: true);
    }

    protected override void Cells(JsonObject holder, string key) => WithParts(holder, key);

    protected override void Players(JsonObject holder, string key) => List(holder, key);

    protected override void Teams(JsonObject holder, string key) => List(holder, key);

    protected override void Choices(JsonObject holder, string key) => List(holder, key);

    protected override void Numbers(JsonObject holder, string key) => List(holder, key);

    /// <summary>A list written as a list (["me.Hand", 43]) or as one text with commas.</summary>
    private void List(JsonObject holder, string key)
    {
        if (holder[key] is not JsonArray list)
        {
            WithParts(holder, key);
            return;
        }

        foreach (var item in list)
            if (Text(item) is { } text)
                Add(text, whole: true);
    }

    protected override void Message(JsonObject holder, string key)
    {
        if (Text(holder[key]) is not { } text) return;
        Add(text, whole: true);
        MapMessage(text, part =>
        {
            Add(part, whole: false);
            return part;
        });
    }
}

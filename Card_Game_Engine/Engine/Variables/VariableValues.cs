using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// Reading, writing, comparing and showing variable values. Values are stored as canonical text:
/// Number "3", Boolean "true"/"false", Enum the option id, Player the player id, PlayerList "id,id,id"
/// ("" = no player / empty list), Cards "cardId@cell,cardId@cell" (see <see cref="CardLists"/>), Cell its number. Input is forgiving: names (option names, player roles, yes/no) work too.
/// </summary>
public static class VariableValues
{
    /// <summary>The canonical value for some input text, or throws ArgumentException with a readable message.</summary>
    public static string Parse(VariableDefinition def, string? input, IReadOnlyList<Player> players)
    {
        var text = (input ?? "").Trim();
        switch (def.Type)
        {
            case VariableTypeEnum.Number:
                if (text == "") return "0";
                if (int.TryParse(text, out var n)) return n.ToString();
                throw new ArgumentException($"\"{text}\" is not a whole number (variable {def.Name}).");

            case VariableTypeEnum.Boolean:
                return text.ToLowerInvariant() switch
                {
                    "" or "false" or "no" or "0" or "off" => "false",
                    "true" or "yes" or "1" or "on" => "true",
                    _ => throw new ArgumentException($"\"{text}\" is not yes/no (variable {def.Name})."),
                };

            case VariableTypeEnum.Enum:
                if (text == "") return def.Options.FirstOrDefault()?.Id.ToString() ?? "";
                // A name first: values from formulas and players are names, and a choice may be named like
                // another option's id (a rank choice "10" whose id is 11). Then a stored id.
                return VariableLookup.Of(def).IdOf(text)
                       ?? throw new ArgumentException($"\"{text}\" is not a choice of variable {def.Name}.");

            case VariableTypeEnum.Player:
                return text == "" ? "" : ParsePlayer(def, text, players).ToString();

            case VariableTypeEnum.PlayerList:
                return string.Join(",", text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(p => ParsePlayer(def, p, players)));

            case VariableTypeEnum.Cards:
                // Rules fill it from cells or other Cards variables (Set Variable); only its own stored text reads back
                if (text == "" || CardLists.IsStored(text)) return text;
                throw new ArgumentException($"{def.Name} holds cards: it is filled by a pick or by Set Variable " +
                                            "with cells or another Cards variable, not by \"" + text + "\".");

            case VariableTypeEnum.Cell:
                if (text == "") return "";
                if (int.TryParse(text, out var cell) && cell >= 0) return cell.ToString();
                throw new ArgumentException($"\"{text}\" is not a cell number (variable {def.Name}).");

            default:
                throw new ArgumentException($"Unknown variable type {def.Type}.");
        }
    }

    /// <summary>What <see cref="VariableDefinition.InitialValue"/> says, or throws as <see cref="Parse"/> does. The builder keeps
    /// a choice's start as its number, so the number goes first here: a bid of the choices ?, Nil, 1, 2 that starts at "?"
    /// is kept as "1" and must not start at the bid 1.</summary>
    public static string Start(VariableDefinition def, IReadOnlyList<Player> players) =>
        def.Type == VariableTypeEnum.Enum && def.Scope != VariableScopeEnum.Card && def.InitialValue?.Trim() is { Length: > 0 } id
        && VariableLookup.Of(def).IndexOf(id) >= 0 ? id : Parse(def, def.InitialValue, players);

    /// <summary>The value a variable starts with (its initial value, or its type's default).</summary>
    public static string Initial(VariableDefinition def, IReadOnlyList<Player> players)
    {
        try
        {
            return Start(def, players);
        }
        catch (ArgumentException e)
        {
            // (v0.61: a formula is worked out when the game starts, see StartValues)
            if (!StartValues.IsFormula(def, players)) Console.WriteLine($"Invalid starting value, using the default instead: {e.Message}");
            return Parse(def, null, players);
        }
    }

    /// <summary>
    /// Orders two canonical values: numbers by value, Enum choices by their number (their position when the
    /// choices carry none), everything else only level (0) or not (null). Level is not the same as equal: two
    /// choices may share a number (Jack and Queen both 10), so "is it the same value" is <see cref="Same"/>.
    /// </summary>
    public static int? Compare(VariableDefinition def, string a, string b)
    {
        switch (def.Type)
        {
            case VariableTypeEnum.Number:
                return int.Parse(a).CompareTo(int.Parse(b));
            case VariableTypeEnum.Enum:
                return def.Options.All(o => o.Number == null)
                    ? OptionIndex(def, a).CompareTo(OptionIndex(def, b))
                    : OptionNumber(def, a).CompareTo(OptionNumber(def, b));
            default:
                return a == b ? 0 : null;
        }
    }

    /// <summary>Two canonical values are the same value (= and &lt;&gt;): the same number, the same choice.</summary>
    public static bool Same(VariableDefinition def, string a, string b) =>
        def.Type == VariableTypeEnum.Number ? int.Parse(a) == int.Parse(b) : a == b;

    /// <summary>The value as players read it: option names, player roles, Yes/No.</summary>
    public static string Display(VariableDefinition def, string value, IReadOnlyList<Player> players)
    {
        string Role(string id) => players.FirstOrDefault(p => p.Id.ToString() == id)?.Role ?? id;
        return def.Type switch
        {
            // Written words too ("Yes", "on", "1"), as the game log shows what a rule sets (v0.46: "Set Ready to
            // Yes" was logged as "No")
            VariableTypeEnum.Boolean => IsYes(value) ? "Yes" : "No",
            VariableTypeEnum.Enum => def.Options.FirstOrDefault(o => o.Id.ToString() == value)?.Name ?? value,
            VariableTypeEnum.Player => value == "" ? "-" : Role(value),
            VariableTypeEnum.PlayerList => value == "" ? "-" : string.Join(", ", value.Split(',').Select(Role)),
            // How many, never which: the cards may be face down for whoever reads this
            VariableTypeEnum.Cards => CardLists.Read(value).Count switch { 0 => "-", 1 => "1 card", var n => $"{n} cards" },
            VariableTypeEnum.Cell => value == "" ? "-" : $"Cell {value}",
            _ => value,
        };
    }

    /// <summary>
    /// The same for a value as it was written or as a formula gave it: a choice by its name first, as Parse reads it (a
    /// rank "9" may be the choice with the number 10, and 9 another one's).
    /// </summary>
    public static string DisplayWritten(VariableDefinition def, string value, IReadOnlyList<Player> players) =>
        Display(def, def.Type == VariableTypeEnum.Enum ? VariableLookup.Of(def).IdOf(value) ?? value : value, players);

    private static bool IsYes(string value) =>
        (value ?? "").Trim().ToLowerInvariant() is "true" or "yes" or "1" or "on";

    private static int OptionIndex(VariableDefinition def, string value) =>
        VariableLookup.Of(def).IndexOf(value);

    /// <summary>A choice as a number: its own number, else its place in the list (first = 1); no such choice = 0.</summary>
    public static int OptionNumber(VariableDefinition def, string value)
    {
        var index = OptionIndex(def, value);
        return index < 0 ? 0 : def.Options[index].Number ?? index + 1;
    }

    private static int ParsePlayer(VariableDefinition def, string text, IReadOnlyList<Player> players)
    {
        var player = players.FirstOrDefault(p => p.Id.ToString() == text)
                     ?? players.FirstOrDefault(p => Names.OneName.SameWords(p.Role, text));
        return player?.Id ?? throw new ArgumentException($"\"{text}\" is not a player (variable {def.Name}).");
    }
}

/// <summary>
/// Turns the players/teams a rule names into the owners of a variable's values. Players and teams work
/// for both scopes: picking a player for a team variable means that player's team (on their own or not),
/// and picking a team for a player variable means its members. Nothing picked means every owner.
/// </summary>
public static class VariableOwners
{
    public static List<int> Resolve(VariableDefinition def, Room room, IEnumerable<int>? players,
        IEnumerable<int>? teams)
    {
        var all = VariableStore.OwnersOf(def, room.Players, room.Teams);
        if (def.Scope == VariableScopeEnum.Game || (players == null && teams == null)) return all;

        var chosen = new HashSet<int>();
        foreach (var playerId in players ?? Enumerable.Empty<int>())
        {
            if (def.Scope == VariableScopeEnum.Player) chosen.Add(playerId);
            else if (room.GetTeamOf(playerId) is { } teamId) chosen.Add(teamId);
        }

        foreach (var teamId in teams ?? Enumerable.Empty<int>())
        {
            if (def.Scope == VariableScopeEnum.Team) chosen.Add(teamId);
            else chosen.UnionWith(room.Players.Where(p => p.TeamId == teamId).Select(p => p.Id));
        }

        return all.Where(chosen.Contains).ToList();
    }
}

/// <summary>
/// The current values of all variables of a game: one per (variable, owner). The owner is 0 for game
/// variables, a player id for player variables and a team id for team variables. A card variable has a value here
/// only for the cards a rule changed it on, with the card's id as owner (v0.51); the others are worked out by
/// <see cref="CardValueTable"/>.
/// </summary>
public class VariableStore
{
    public const int GameOwner = 0;

    private readonly Dictionary<(int Variable, int Owner), string> _values;

    public VariableStore() : this(new Dictionary<(int, int), string>())
    {
    }

    private VariableStore(Dictionary<(int, int), string> values)
    {
        _values = values;
    }

    public string? Get(int variableId, int owner)
    {
        Running.SecretWatch.Now?.Variable(variableId, owner);
        return Peek(variableId, owner);
    }

    /// <summary>The same for the watch itself.</summary>
    internal string? Peek(int variableId, int owner) => _values.GetValueOrDefault((variableId, owner));

    public void Set(int variableId, int owner, string value)
    {
        Running.SecretWatch.Now?.Written(variableId, owner);
        _frozen = null;
        _values[(variableId, owner)] = value;
    }

    /// <summary>Takes a value away (a card variable a rule set goes back to the card's own value).</summary>
    public void Remove(int variableId, int owner)
    {
        _frozen = null;
        _values.Remove((variableId, owner));
    }

    public VariableStore DeepCopy() => new(new Dictionary<(int, int), string>(_values));

    private VariableStore? _frozen;

    /// <summary>v0.58: a copy to look back at and never to change: the same one until a value is set.</summary>
    public VariableStore Frozen() => _frozen ??= DeepCopy();

    /// <summary>Which values are not what they were in <paramref name="before"/>.</summary>
    public IEnumerable<(int Variable, int Owner)> ChangedSince(VariableStore before) => ReferenceEquals(this, before) ? Array.Empty<(int, int)>()
        : _values.Keys.Union(before._values.Keys).Where(at => _values.GetValueOrDefault(at) != before._values.GetValueOrDefault(at));

    /// <summary>The owners a variable has a value for: the game, each player, or each team.</summary>
    public static List<int> OwnersOf(VariableDefinition def, IReadOnlyList<Player> players, IReadOnlyList<Team> teams) =>
        def.Scope switch
        {
            VariableScopeEnum.Player => players.Select(p => p.Id).ToList(),
            VariableScopeEnum.Team => teams.Select(t => t.Id).ToList(),
            VariableScopeEnum.Card => new List<int>(), // only the values rules set are here (see CardValueTable)
            _ => new List<int> { GameOwner },
        };

    /// <summary>A store with every variable at its starting value.</summary>
    public static VariableStore Initial(IEnumerable<VariableDefinition> defs, IReadOnlyList<Player> players,
        IReadOnlyList<Team> teams)
    {
        var store = new VariableStore();
        foreach (var def in defs.Where(d => d.Scope != VariableScopeEnum.Card))
        {
            var initial = VariableValues.Initial(def, players);
            foreach (var owner in OwnersOf(def, players, teams))
                store.Set(def.Id, owner, initial);
        }

        return store;
    }
}

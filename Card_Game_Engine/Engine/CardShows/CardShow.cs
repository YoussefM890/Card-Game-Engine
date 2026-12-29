using Card_Game_Engine.Engine.Expressions;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.CardShows;

/// <summary>
/// v0.55: a value drawn on the cards (<c>cardShows</c> in the game JSON): its health in a heart at the bottom right, its
/// attack on a shield. On every card, or on the ones it names (<see cref="Cards"/>, v0.61). What it shows, how it looks, where it sits and how a change is seen are separate settings; each one
/// left out is what the look comes with. The server works out the numbers (<see cref="CardShowValues"/>); the look, the
/// place and the change belong to the browser (ClientApp/src/app/shared/card-values); <see cref="CardShowNames"/> has their names.
/// Looks only: rules never read any of it.
/// </summary>
public partial class CardShow
{
    /// <summary>More than this on one card can't be read on a phone.</summary>
    public const int Most = 4;

    /// <summary>v0.59: and this many states (frozen, poisoned): they lie around the card and are never all there together.</summary>
    public const int MostStates = 6;

    public int Id { get; set; }

    /// <summary>A formula about the card: "this.Health", "this.Attack + drummers(this)".</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? Value { get; set; }

    /// <summary>What players read for it. Empty: the card variable's own name.</summary>
    public string? Name { get; set; }

    /// <summary>What it normally is (above it: raised, below: lowered). Empty: the value the card started with.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? Normal { get; set; }

    /// <summary>What a full bar or heart stands for. Empty: the variable's Max, else Normal.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? Full { get; set; }

    /// <summary>What an empty bar stands for (a temperature that starts at -10). Left out: the variable's Min, else 0.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Card_Game_Engine.Utils.Global.FlexibleStringConverter))]
    public string? Empty { get; set; }

    /// <summary>When it is drawn. Empty: always; <see cref="WhenNotNormal"/>; or a condition about the card.</summary>
    public string? When { get; set; }

    public const string WhenNotNormal = "not normal";

    /// <summary>
    /// v0.61: the cards it is drawn on, by their names (every copy of a card has its name). Left out: every card. An empty list:
    /// none, somebody still has to pick them. For what is so from the start of the game; what changes while playing is <see cref="When"/>.
    /// </summary>
    public List<string>? Cards { get; set; }

    /// <summary>Whether a card with this name is one of its cards.</summary>
    public bool IsOn(string card) => Cards == null || Cards.Exists(name => string.Equals(name?.Trim(), card.Trim(), StringComparison.OrdinalIgnoreCase));

    // ---- how it looks and changes: kept and passed on, read by the browser

    public string? Look { get; set; }
    public string? At { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public double? Size { get; set; }

    /// <summary>The number's own size (left out: as big as the rest), and where it sits: "on" the shape, in its "corner", "beside" it.</summary>
    public double? NumberSize { get; set; }
    public string? NumberAt { get; set; }

    public double? Strength { get; set; }
    public List<string>? Colors { get; set; }
    public string? ColorMode { get; set; }
    public string? Shape { get; set; }
    public string? Icon { get; set; }

    /// <summary>What the look "word" says: above full, full, half, low and empty.</summary>
    public List<string>? Words { get; set; }

    public bool? Number { get; set; }
    public bool? Mark { get; set; }
    public bool? Blink { get; set; }

    /// <summary>"good" (default), "bad" (a cost: more is worse) or "neither": the colors of a change.</summary>
    public string? Higher { get; set; }

    public string? Travel { get; set; }
    public List<string>? Down { get; set; }
    public List<string>? Up { get; set; }

    /// <summary>How long a change takes to be seen, in milliseconds. The rules' next step waits for it on the board.</summary>
    public int? Duration { get; set; }

    public double? Force { get; set; }

    /// <summary>A change is seen in this time unless the value says otherwise (the browser's default is the same).</summary>
    public const int UsualDuration = 700;

    /// <summary>
    /// v0.59: its look is a state (Frozen, Lies sideways): it shows no amount, it is there while <see cref="When"/> is true. Value may
    /// stay empty; one that is written counts too: while it is yes, or above 0.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsState => CardShowNames.Look(Look).Group == CardLookGroupEnum.State;

    /// <summary>How long a state takes to come or go.</summary>
    public const int StateMs = 400;

    /// <summary>It says what it shows (a state: while what is true).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsComplete => !string.IsNullOrWhiteSpace(Value) || IsState && !string.IsNullOrWhiteSpace(When);

    /// <summary>v0.61: it says itself how a change of it is seen, so the game's animation for a number that changes is not its.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasOwnChange => Travel != null || Down != null || Up != null || Duration != null;

    /// <summary>Those this card has room for: the first values, and the first states, of the ones drawn on it.</summary>
    public static IEnumerable<CardShow> KeptOn(string card, IEnumerable<CardShow?>? shows)
    {
        var (values, states) = (0, 0);
        foreach (var show in shows ?? Array.Empty<CardShow?>())
        {
            if (show == null || !show.IsComplete || !show.IsOn(card)) continue;
            if (show.IsState ? states++ < MostStates : values++ < Most) yield return show;
        }
    }

    /// <summary>Those a game's cards have room for: at least one of its cards does, or none was picked for it yet.</summary>
    /// <param name="cards">The names of the game's cards.</param>
    public static HashSet<CardShow> Kept(IReadOnlyCollection<CardShow?>? shows, IEnumerable<string> cards)
    {
        var names = cards.Distinct(StringComparer.OrdinalIgnoreCase).DefaultIfEmpty("").ToList(); // (a game without cards: as one of them would be)
        var kept = names.SelectMany(name => KeptOn(name, shows)).ToHashSet();
        kept.UnionWith((shows ?? Array.Empty<CardShow?>()).OfType<CardShow>().Where(show => show.IsComplete && !names.Exists(show.IsOn)));
        return kept;
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public int DurationMs => Math.Clamp(Duration ?? UsualDuration, 0, 3000);

    [GeneratedRegex(@"^\s*this\s*\.\s*(?:""([^""]+)""|([^\s.()+\-*/<>=,""]+))\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyAVariable();

    /// <summary>The card variable this shows as it is ("this.Health"), or null for a formula that works something out.</summary>
    public VariableDefinition? Variable(IEnumerable<VariableDefinition> cardVariables)
    {
        var match = OnlyAVariable().Match(Value ?? "");
        if (!match.Success) return null;
        var name = (match.Groups[1].Success ? match.Groups[1] : match.Groups[2]).Value.Trim();
        return cardVariables.FirstOrDefault(v => string.Equals(v.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>A value of the game's cards as the room reads it: the setting with what it stands for looked up once.</summary>
/// <param name="Variable">The card variable it shows as it is, or null for a formula.</param>
/// <param name="Animation">v0.61: how the game shows a change of it (<see cref="Appearance.AnimationCatalog.Value"/>); null: as the value itself says.</param>
public sealed record RoomCardShow(CardShow Show, VariableDefinition? Variable, string? Animation = null)
{
    /// <summary>What players read for it.</summary>
    public string Name => !string.IsNullOrWhiteSpace(Show.Name) ? Show.Name.Trim() : Variable?.Shown ?? (Show.IsState ? CardShowNames.Look(Show.Look).Name : $"Value {Show.Id}");

    /// <summary>
    /// The values a room's cards show. One that is a card variable players may not see is left out (the checker says so):
    /// the variable's own "Players can see it" decides, wherever it would be read.
    /// </summary>
    /// <param name="cards">The names of the room's cards.</param>
    public static List<RoomCardShow> Of(List<CardShow>? shows, IEnumerable<string> cards, CardColumns columns, List<VariableDefinition> variables,
        IReadOnlyList<string>? names, List<GameFunction>? functions, string? animation = null)
    {
        if (shows is not { Count: > 0 }) return new();
        var cardVariables = variables.Where(v => v.Scope == VariableScopeEnum.Card).Concat(columns.All).ToList();
        var kept = CardShow.Kept(shows, cards);
        return shows.Where(kept.Contains)
            .Select(s => new RoomCardShow(s, s.Variable(cardVariables), s.HasOwnChange ? null : animation))
            .Where(s => HiddenIn(s.Show, cardVariables, columns, names, functions) == null).ToList();
    }

    /// <summary>
    /// The card variable that keeps this off the cards, because players may not see it: the one shown, and for a state (its
    /// being there tells the value) every one its formulas read. Null: none does.
    /// </summary>
    public static VariableDefinition? HiddenIn(CardShow show, List<VariableDefinition> cardVariables, CardColumns columns,
        IReadOnlyList<string>? names, List<GameFunction>? functions)
    {
        if (show.Variable(cardVariables) is { } shown && !PlayersSee(shown, columns)) return shown;
        if (!show.IsState || cardVariables.All(v => PlayersSee(v, columns))) return null;
        var read = Expression.CardNamesRead(new[] { show.Value, show.When }, names, functions);
        return cardVariables.FirstOrDefault(v => read.Contains(v.Name.Trim()) && !PlayersSee(v, columns));
    }

    public static bool PlayersSee(VariableDefinition variable, CardColumns columns) => CardBuiltIns.IsBuiltIn(variable)
        ? variable.Id == CardBuiltIns.NameId || columns.ShownToPlayers(variable)
        : variable.Visibility.Audiences.Contains(AudienceEnum.All);
}

/// <summary>
/// A value as the browser is told about it, once per loaded game: the setting, and the name players read. Animation: how the
/// game shows a change of it (null: as the value says itself).
/// </summary>
public sealed record CardShowView(CardShow Show, string Name, string? Animation = null);

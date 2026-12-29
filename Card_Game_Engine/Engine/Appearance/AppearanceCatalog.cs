namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// How a game looks and sounds by default: theme, table, card back, card face, sounds and music. A look is an id from
/// <see cref="AppearanceCatalog"/> (the table also a color, #2b5d3a, or a picture of the game's own files); null = the default. Purely cosmetic: rules never read it, and each player may
/// pick their own look on top of it.
/// </summary>
public class GameAppearance
{
    public string? Theme { get; set; }
    public string? Table { get; set; }
    public string? CardBack { get; set; }
    public string? CardFace { get; set; }

    /// <summary>How fast cards move on the table: "slow", "normal" or "fast" (null = normal).</summary>
    public string? AnimationSpeed { get; set; }

    /// <summary>v0.57: how much darker a picture of the game's own is drawn as the table, 0 to 90 (null: worked out from the picture).</summary>
    public int? TableShade { get; set; }

    /// <summary>
    /// v0.57: what the game sounds like: what the app makes a sound for (<see cref="SoundCatalog.Events"/>) → the sound
    /// played there: a file of the game's, one of the app's, or "none". Left out: as in every game.
    /// </summary>
    public Dictionary<string, string>? Sounds { get; set; }

    /// <summary>
    /// v0.61: how the game shows what its cards do: a line of <see cref="AnimationCatalog"/> ("card.move") → one of its choices
    /// ("none"). Left out: the app's way, as in every game before.
    /// </summary>
    public Dictionary<string, string>? Animations { get; set; }

    /// <summary>
    /// v0.61: false: resting the mouse on a card, or holding it with a finger, doesn't show it big in this game (a board of
    /// pieces, a game of speed). Left out: it does, unless a player switched it off for themselves.
    /// </summary>
    public bool? CardZoom { get; set; }

    /// <summary>v0.57: the tune at the table: a file of the game's, "none", or left out (the app's tune).</summary>
    public string? Music { get; set; }
}

/// <summary>
/// The looks CGE can draw. The browser draws each id (ClientApp/src/app/shared/services/theme.service.ts and
/// src/themes/); keep both lists the same. Here they let the checker flag unknown ids and tell the AI what exists.
/// </summary>
public static class AppearanceCatalog
{
    public record Option(string Id, string Name);

    public static readonly IReadOnlyList<Option> Themes = new Option[]
    {
        new("felt", "Felt Lounge"), new("arcade", "Arcade Night"), new("paper", "Paper"),
    };

    public static readonly IReadOnlyList<Option> Tables = new Option[]
    {
        new("green-felt", "Green felt"), new("blue-felt", "Blue felt"), new("walnut", "Walnut"),
        new("midnight", "Midnight stage"),
    };

    public static readonly IReadOnlyList<Option> CardBacks = new Option[]
    {
        new("burgundy", "Burgundy"), new("felt-gold", "Felt gold"), new("sunburst", "Sunburst"),
        new("minimal", "Minimal"), new("slash", "Slash"),
    };

    public static readonly IReadOnlyList<Option> CardFaces = new Option[]
    {
        new("classic", "Classic"), new("big-index", "Big index"), new("four-colour", "Four-colour"),
    };

    public static readonly IReadOnlyList<Option> AnimationSpeeds = new Option[]
    {
        new("slow", "Slow"), new("normal", "Normal"), new("fast", "Fast"),
    };

    /// <summary>"theme 'neon' is not a known theme (felt, arcade, paper)" for every id that isn't known.</summary>
    public static IEnumerable<string> Problems(GameAppearance? appearance, IReadOnlyDictionary<string, Files.GameFile>? files = null)
    {
        if (appearance == null) yield break;
        foreach (var (field, value, list) in new[]
                 {
                     ("theme", appearance.Theme, Themes), ("table", appearance.Table, Tables),
                     ("card back", appearance.CardBack, CardBacks), ("card face", appearance.CardFace, CardFaces),
                     ("animation speed", appearance.AnimationSpeed, AnimationSpeeds),
                 })
        {
            if (string.IsNullOrWhiteSpace(value) || list.Any(o => o.Id == value)) continue;
            if (list == Tables && (Colors.Is(value) || Files.GameFiles.Find(files, value) is { File.Kind: Files.GameFiles.Picture })) continue;
            if (list == Tables)
            {
                yield return $"The table \"{value}\" is no color like #2b5d3a, no picture among the game's files and none of the app's tables " +
                             $"({string.Join(", ", list.Select(o => o.Id))}); the default is used.";
                continue;
            }

            yield return $"The {field} \"{value}\" isn't one CGE knows ({string.Join(", ", list.Select(o => o.Id))}); " +
                         "the default is used.";
        }
    }
}

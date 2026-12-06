namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// How a game looks by default: theme, table, card back and card face. Each is an id from
/// <see cref="AppearanceCatalog"/>; null = the default. Purely cosmetic: rules never read it, and each player may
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
    public static IEnumerable<string> Problems(GameAppearance? appearance)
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
            yield return $"The {field} \"{value}\" isn't one CGE knows ({string.Join(", ", list.Select(o => o.Id))}); " +
                         "the default is used.";
        }
    }
}

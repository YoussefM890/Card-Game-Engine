using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// A game's own card pictures ("pictures" in the game JSON). A picture has nothing to do with a card's values: a
/// deck card names the one it shows with <c>face: "pic:id"</c>. The engine never looks inside a picture; the
/// server only keeps them while the room is open and hands them to each player once, when the game loads.
/// </summary>
public partial class GamePictures
{
    /// <summary>Longest picture (characters of its address) and all of a game's together.</summary>
    public const int MaxPictureLength = 400_000;
    public const int MaxTotalLength = 3_200_000;
    public const int MaxPictures = 250;

    /// <summary>How a picture sits on a card that doesn't have its shape: fit, fill or stretch.</summary>
    public string? Fit { get; set; }

    /// <summary>The colour behind a picture that doesn't cover the card (Fit), as #rrggbb.</summary>
    public string? Background { get; set; }

    /// <summary>The picture id of the game's own card back; null = each player's own choice of back.</summary>
    public string? Back { get; set; }

    /// <summary>
    /// Picture id → where the image is: the image itself as a data: address (SVG, PNG, JPG or WebP), or one of the
    /// app's own card files (assets/cards/...). Nothing else is kept: an address on another site would tell that
    /// site who is playing.
    /// </summary>
    public Dictionary<string, string> Items { get; set; } = new();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9_\-]{0,63}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"^data:image/(svg\+xml|png|jpeg|webp);base64,[A-Za-z0-9+/=]+$")]
    private static partial Regex DataPattern();

    [GeneratedRegex(@"^assets/cards/[a-z0-9_\-]+(/[a-z0-9_\-]+)*\.(svg|png|jpg|webp)$")]
    private static partial Regex AssetPattern();

    [GeneratedRegex(@"^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColourPattern();

    public static bool IsPictureId(string id) => IdPattern().IsMatch(id);

    public static bool IsPictureSource(string source) =>
        source.Length <= MaxPictureLength && (AssetPattern().IsMatch(source) || DataPattern().IsMatch(source));

    /// <summary>
    /// What a room keeps of the pictures a game arrived with, and what was left out (told to the host). Null when
    /// nothing usable is left.
    /// </summary>
    public static GamePictures? Clean(GamePictures? given, List<string> problems)
    {
        if (given == null) return null;
        var kept = new GamePictures
        {
            Fit = given.Fit is "fill" or "stretch" ? given.Fit : "fit",
            Background = given.Background != null && ColourPattern().IsMatch(given.Background) ? given.Background : null,
        };
        var total = 0;
        var dropped = new List<string>();
        foreach (var (id, source) in given.Items ?? new())
        {
            if (!IsPictureId(id) || source == null || !IsPictureSource(source) ||
                kept.Items.Count >= MaxPictures || total + source.Length > MaxTotalLength)
            {
                dropped.Add(id);
                continue;
            }

            total += source.Length;
            kept.Items[id] = source;
        }

        if (dropped.Count > 0)
            problems.Add($"{dropped.Count} card {(dropped.Count == 1 ? "picture was" : "pictures were")} left out " +
                         $"(not an SVG, PNG, JPG or WebP picture, or too big): {string.Join(", ", dropped.Take(5))}" +
                         (dropped.Count > 5 ? ", ..." : "") + ".");
        if (given.Back != null && kept.Items.ContainsKey(given.Back)) kept.Back = given.Back;
        return kept.Items.Count == 0 ? null : kept;
    }
}

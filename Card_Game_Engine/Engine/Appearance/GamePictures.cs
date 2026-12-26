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

    /// <summary>
    /// v0.57: what is behind the game's cards (<see cref="BehindCard"/>): a color as #rrggbb, "none" (the table shows through),
    /// null = the usual card. A deck card may say otherwise for itself. Also for a game without pictures of its own.
    /// </summary>
    public string? Behind { get; set; }

    /// <summary>
    /// Before v0.57: the color behind the cards with a picture of the game's own, and only those, as #rrggbb. Kept, so a game
    /// saved then looks as it did; the builder writes <see cref="Behind"/>.
    /// </summary>
    public string? Background { get; set; }

    /// <summary>
    /// The picture id of the game's own card back; null = each player's own choice of back. "none" (v0.57, unless a picture
    /// is called that): nothing at all, so nobody sees that a face-down card lies there.
    /// </summary>
    public string? Back { get; set; }

    /// <summary>v0.57: what is behind the game's own back; null = the same as behind its cards.</summary>
    public string? BackBehind { get; set; }

    /// <summary>
    /// v0.57: false: a card that would show its name (no picture, no rank and suit) doesn't, for the game's cards that don't say
    /// it themselves. Rules, messages, the builder and a screen reader use the name as before. Only a look, null = shown.
    /// </summary>
    public bool? ShowName { get; set; }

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

    public static bool IsPictureId(string id) => IdPattern().IsMatch(id);

    public static bool IsPictureSource(string source) =>
        source.Length <= MaxPictureLength && (AssetPattern().IsMatch(source) || DataPattern().IsMatch(source));

    /// <summary>
    /// What a room keeps of the pictures a game arrived with, and what was left out (told to the host). Null when
    /// nothing usable is left: no picture, and the cards look as in every game.
    /// </summary>
    public static GamePictures? Clean(GamePictures? given, List<string> problems)
    {
        if (given == null) return null;
        var kept = new GamePictures
        {
            Fit = given.Fit is "fill" or "stretch" ? given.Fit : "fit",
            Behind = BehindCard.Clean(given.Behind) is { } behind && behind != BehindCard.Card ? behind : null,
            Background = Colors.Is(given.Background) ? given.Background : null,
            ShowName = given.ShowName == false ? false : null,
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
        if (given.Back != null && kept.Items.ContainsKey(given.Back))
        {
            kept.Back = given.Back;
            kept.BackBehind = BehindCard.Clean(given.BackBehind);
        }
        else if (given.Back == BehindCard.Nothing) kept.Back = BehindCard.Nothing;

        return kept.Items.Count == 0 && kept.Behind == null && kept.Back == null && kept.ShowName == null ? null : kept;
    }
}

using Card_Game_Engine.Engine.CardShows;

namespace Card_Game_Engine.Engine.Timers;

/// <summary>
/// v0.60: how a timer can look: the looks a card's values have (v0.55), without those that are about the card itself (its
/// edge, its corner, the whole of it) or that compare with a usual value. The browser has the same list
/// (ClientApp/src/app/shared/table-value/table-value.ts; TimerLooksTests compares the two).
/// </summary>
public static class TimerLooks
{
    public const string Usual = "ring";

    private static readonly HashSet<string> NotATimers = new() { "tab", "word", "balance" };

    public static readonly IReadOnlyList<CardLookName> All =
        CardShowNames.Looks.Where(l => l.At != null && l.Places == null && !NotATimers.Contains(l.Id)).ToList();

    public static bool Has(string? look) => All.Any(l => l.Id == look);

    /// <summary>The name a text stands for (null: none): "hourglass", "Flap clock".</summary>
    public static string? Find(string text) => CardShowNames.Find("look", text) is { } look && Has(look) ? look : null;
}

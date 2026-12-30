using ActionKey = Card_Game_Engine.Models.CreateGame.Classes.ActionKey;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>
/// The keys of a keyboard a game can use (v0.62), by the name a game file, the builder and the play screen call them. A letter is
/// the one printed on the key. The browser's names (game-keys.ts) are the same.
/// </summary>
public static class KeyNames
{
    /// <summary>Keys the play screen uses itself: F is full screen, Esc stops picking and leaves full screen.</summary>
    public static readonly IReadOnlyList<string> Taken = new[] { "F", "Esc" };

    public static readonly IReadOnlyList<string> All = new[] { "Space", "Enter", "Up", "Down", "Left", "Right" }
        .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString())).Concat(Enumerable.Range(0, 10).Select(n => n.ToString()))
        .Except(Taken).ToList();

    private static readonly Dictionary<string, string> Others = new(StringComparer.OrdinalIgnoreCase)
    {
        [" "] = "Space", ["Spacebar"] = "Space", ["Space bar"] = "Space", ["Return"] = "Enter", ["Escape"] = "Esc",
        ["ArrowUp"] = "Up", ["ArrowDown"] = "Down", ["ArrowLeft"] = "Left", ["ArrowRight"] = "Right",
        ["Arrow up"] = "Up", ["Arrow down"] = "Down", ["Arrow left"] = "Left", ["Arrow right"] = "Right",
        ["↑"] = "Up", ["↓"] = "Down", ["←"] = "Left", ["→"] = "Right",
    };

    /// <summary>The same for a key a game can have; null: none (also F and Esc, which stay the play screen's).</summary>
    public static string? Usable(string? written) => Read(written) is { } name && !Taken.Contains(name) ? name : null;

    /// <summary>An action's keys as a player's screen gets them: those a game can have, by their own names.</summary>
    public static List<ActionKey> Usable(List<ActionKey> keys) => keys.Count == 0
        ? keys
        : keys.Select(key => new ActionKey { Key = Usable(key.Key) ?? "", Taps = key.Taps }).Where(key => key.Key != "").DistinctBy(key => key.Key).ToList();

    /// <summary>The name of the key somebody wrote ("a", "ArrowUp", " "), also of one a game can't use; null: no key we know.</summary>
    public static string? Read(string? written)
    {
        if (string.IsNullOrEmpty(written)) return null;
        if (Others.TryGetValue(written, out var other)) return other;
        var name = written.Trim();
        return Others.GetValueOrDefault(name) ?? All.Concat(Taken).FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
    }
}

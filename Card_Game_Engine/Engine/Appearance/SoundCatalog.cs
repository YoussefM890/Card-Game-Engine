using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// v0.57: the sounds the app has of its own, by name. A game may put one of them, or a file of its own, on anything the
/// app makes a sound for (<see cref="Events"/>) and play one from a rule (Play Sound, Show Message).
/// The browser plays them (ClientApp/src/assets/sounds/table/set.json and shared/services/sound.service.ts); a test
/// keeps the lists the same.
/// </summary>
public static class SoundCatalog
{
    public record AppSound(string Id, string Name);

    /// <summary>The word for no sound at all.</summary>
    public const string None = "none";

    /// <summary>What the app makes a sound for by itself, each with a sound of that name.</summary>
    public static readonly IReadOnlyList<AppSound> Events = new AppSound[]
    {
        new("card.slide", "A card slides"), new("card.place", "A card lands"), new("card.slam", "A card slams down"),
        new("card.swap", "Two cards swap"), new("card.burn", "A card burns"), new("card.shatter", "A card shatters"),
        new("card.gather", "Cards gather"), new("card.shuffle", "Shuffle"), new("turn", "Your turn"), new("button", "A button is pressed"),
        new("refused", "Not allowed"), new("message", "A message shows"), new("game.end", "The game ends"),
    };

    /// <summary>
    /// v0.61: what cards do that the app has no sound of its own for: a game may put one on it all the same
    /// (<see cref="GameAppearance.Sounds"/>). Left out: silent, but cards that are dealt or turned over are heard as one that slides.
    /// </summary>
    public static readonly IReadOnlyList<AppSound> Moments = new AppSound[]
    {
        new("card.deal", "Cards are dealt"), new("card.turn", "Change Visibility: a card turns over"), new("card.sort", "Cards are put in order"),
        new("card.value", "A number on a card changes"),
    };

    /// <summary>Everything a game may put a sound on.</summary>
    public static IEnumerable<AppSound> Heard => Events.Concat(Moments);

    /// <summary>
    /// Sounds a game names: in its rules, messages, effects and moves, or for one of the events. Of some there are several,
    /// numbered. A game keeps the name (fire_1), so one that is here stays and a new one gets the next number.
    /// </summary>
    public static readonly IReadOnlyList<AppSound> Extra = new AppSound[]
    {
        new("coin", "Coin"), new("bell", "Bell"), new("drum", "Drum"), new("drumroll", "Drum roll"), new("hit", "Hit"), new("magic", "Magic"),
        new("whoosh", "Whoosh"), new("splash", "Splash"), new("tick", "Tick"), new("win", "Win"), new("lose", "Lose"),
        new("fire_1", "Fire 1"), new("fire_2", "Fire 2"), new("fire_3", "Fire 3"), new("fire_4", "Fire 4"), new("fire_5", "Fire 5"),
        new("glass_1", "Glass 1"), new("glass_2", "Glass 2"), new("glass_3", "Glass 3"),
        new("slam_1", "Slam 1"), new("slam_2", "Slam 2"), new("slam_3", "Slam 3"), new("slam_4", "Slam 4"),
        new("swap_1", "Swap 1"), new("swap_2", "Swap 2"), new("swap_3", "Swap 3"),
    };

    public static IEnumerable<AppSound> All => Events.Concat(Extra);

    /// <summary>The game's own file a sound's name means, if it means one: "coin" is the app's, also when a file is called Coin.</summary>
    public static (string Id, GameFile File)? Own(string? name, IReadOnlyDictionary<string, GameFile>? files) =>
        GameFiles.Find(files, name, wanted => All.Any(s => s.Id == wanted));

    /// <summary>Whether a name written in a rule or the look is a sound: one of the game's own, one of the app's, or none at all.</summary>
    public static bool Plays(string name, IReadOnlyDictionary<string, GameFile>? files) =>
        name == None || (Own(name, files) is { } own ? own.File.Kind == GameFiles.Sound : All.Any(s => s.Id == name));

    /// <summary>"Did you mean card.shuffle?", from the app's sounds and the game's files; empty when nothing is close.</summary>
    public static string Instead(string name, IReadOnlyDictionary<string, GameFile>? files)
    {
        var names = All.Select(s => s.Id).Concat(files?.Where(f => f.Value?.Kind == GameFiles.Sound).Select(f => f.Key) ?? Enumerable.Empty<string>()).ToList();
        var close = CloseNames.Nearest(name, names, n => n);
        return close.Count > 0 ? $"Did you mean {string.Join(" or ", close)}?" : "";
    }
}

using Card_Game_Engine.Engine.Files;

namespace Card_Game_Engine.Engine.Effects;

/// <summary>
/// v0.59: one effect of the app's library: how a step looks that hits, heals or points at something. From: it comes from a
/// card, a cell or a player, so it has to know which. Ends: it can be blocked or stopped on its way. OnValue: a step that
/// changes a value can have it; the others only Show Animation shows. Fits: what it is made for (-1 a loss, 1 a gain, 0 both).
/// Sound: the app's sound heard at its contact.
/// </summary>
public sealed record EffectKind(string Id, string Name, string Text, bool From = false, bool Ends = false, bool OnValue = true, int Fits = 0,
    string Sound = Appearance.SoundCatalog.None);

/// <summary>
/// The effects there are and how long they take. The browser draws them (ClientApp/src/app/shared/effects: library.ts and
/// timing.ts have the same list and numbers, EffectLibraryTests compares them). A new effect: a line here, a line there and
/// its drawing.
/// </summary>
public static class EffectCatalog
{
    public const string Attack = "attack", Hit = "hit", Projectile = "projectile", Area = "area", Heal = "heal",
        Arrow = "arrow", Pulse = "pulse", ScreenShake = "screen_shake", InFront = "in_front";

    /// <summary>No effect at all (one side of an if()).</summary>
    public const string None = Appearance.SoundCatalog.None;

    /// <summary>So many cards at most come up in front at once: more can't be read.</summary>
    public const int MostInFront = 12;

    public const string Hits = "hits", Blocked = "blocked", Stopped = "stopped";

    public static readonly IReadOnlyList<EffectKind> All = new EffectKind[]
    {
        new(Attack, "Attack", "The card runs into its target and goes back", From: true, Ends: true, Fits: -1, Sound: "hit"),
        new(Hit, "Hit", "The target is struck where it lies", Fits: -1, Sound: "hit"),
        new(Projectile, "Projectile", "Something bright flies from a card to its target", From: true, Ends: true, Fits: -1, Sound: "hit"),
        new(Area, "Area", "A wave runs over all of them at once", Fits: -1, Sound: "hit"),
        new(Heal, "Heal", "A soft light with small crosses going up", Fits: 1, Sound: "magic"),
        new(Arrow, "Arrow", "An arrow from one card to another, or one to each", From: true, OnValue: false, Sound: "whoosh"),
        new(Pulse, "Pulse", "It swells twice and shines: look here", OnValue: false),
        new(ScreenShake, "Screen shake", "The whole table shakes for a moment", OnValue: false),
        new(InFront, "In front", "The card comes up big over the dark table and stays until a step moves it", OnValue: false),
    };

    public static readonly IReadOnlyList<(string Id, string Name, string Text)> Endings = new[]
    {
        (Hits, "It hits", "It reaches its target"),
        (Blocked, "Blocked", "It is held up by a shield"),
        (Stopped, "Stopped", "It is stopped halfway"),
    };

    public static EffectKind? Kind(string? id) => All.FirstOrDefault(k => k.Id == id);

    /// <summary>Whether a setting that takes one of these lists (its picker) has a word of CGE's own.</summary>
    public static bool IsWord(string? picker, string word) => picker switch
    {
        ParameterPickers.Effect or ParameterPickers.Animation => word == None || Kind(word) != null,
        ParameterPickers.Ends => Endings.Any(e => e.Id == word),
        _ => false,
    };

    /// <summary>
    /// When an effect touches its target (values change in that moment) and when all of it is over, in milliseconds at normal
    /// speed. The first kind of each effect that can be blocked or stopped is followed by the other two.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (int Contact, int Over)> Ms = new Dictionary<string, (int, int)>
    {
        ["attack"] = (340, 760), ["attack blocked"] = (320, 820), ["attack stopped"] = (280, 860),
        ["hit"] = (110, 560),
        ["projectile"] = (480, 920), ["projectile blocked"] = (450, 920), ["projectile stopped"] = (330, 820),
        ["area"] = (420, 940),
        ["heal"] = (300, 1050),
        ["arrow"] = (300, 1250),
        ["pulse"] = (220, 900),
        ["screen_shake"] = (60, 460),
        ["in_front"] = (560, 1450),
    };

    public static (int Contact, int Over) Times(string kind, string ends) =>
        ends != Hits && Ms.TryGetValue($"{kind} {ends}", out var other) ? other : Ms.GetValueOrDefault(kind);

    /// <summary>Words over a target come up as the effect touches it and stay at least so long, to be read.</summary>
    public const int WordsMs = 900;

    /// <summary>Cards in front of the table step aside before something else happens on it, and go home after the last step.</summary>
    public const int AsideMs = 260, HomeMs = 220;

    /// <summary>The same for an effect as a board plays it, at its own speed and with its words.</summary>
    public static (double Contact, double Over) TimesOf(EffectView effect)
    {
        var (contact, over) = Times(effect.Kind, effect.Ends);
        if (effect.Targets.Any(t => !string.IsNullOrEmpty(t.Text))) over = Math.Max(over, contact + WordsMs);
        return (contact * effect.Slower, over * effect.Slower);
    }

    /// <summary>The effect somebody may have meant (" Did you mean attack?"), for a name that isn't there.</summary>
    public static string Instead(string name, IReadOnlyDictionary<string, GameEffect>? own) =>
        Names.CloseNames.DidYouMean(name, All.Select(k => k.Id).Concat(own?.Keys ?? Enumerable.Empty<string>())) is { Length: > 0 } close ? close
            : $" The app has {string.Join(", ", All.Select(k => k.Id))}; make one of your own with effects.";

    /// <summary>How much longer (or shorter) a speed makes it.</summary>
    public static double Slower(string? speed) => speed switch { "slow" => 1.6, "fast" => .6, _ => 1 };
}

/// <summary>
/// v0.59: an effect the maker made and gave a name ("effects" in the game JSON, by id): one of the library with their own
/// color, sound, words and speed. Every step that names it changes with it.
/// </summary>
public class GameEffect
{
    /// <summary>What people read ("Fireball"). The id stays when it changes.</summary>
    public string? Name { get; set; }

    /// <summary>The effect of the library it is made of (<see cref="EffectCatalog.All"/>).</summary>
    public string? Looks { get; set; }

    public string? Color { get; set; }
    public string? Sound { get; set; }

    /// <summary>The words at the contact; {formulas} and {amount} work.</summary>
    public string? Text { get; set; }

    /// <summary>"slow", "fast"; else as long as usual.</summary>
    public string? Speed { get; set; }
}

public static class GameEffects
{
    /// <summary>Most effects of one game.</summary>
    public const int Max = 60;

    /// <summary>The game's own effect a name means, by its id or by its name (Fireball). The library's own words always mean the library.</summary>
    public static (string Id, GameEffect Effect)? Find(IReadOnlyDictionary<string, GameEffect>? effects, string? name)
    {
        if (effects == null || string.IsNullOrWhiteSpace(name)) return null;
        var wanted = name.Trim();
        if (wanted == EffectCatalog.None || EffectCatalog.Kind(wanted) != null) return null;
        if (effects.TryGetValue(wanted, out var known) && known != null) return (wanted, known);
        var id = GameFiles.IdOf(wanted);
        if (id.Length == 0) return null;
        foreach (var (key, effect) in effects)
            if (effect != null && (GameFiles.IdOf(key) == id || GameFiles.IdOf(effect.Name) == id)) return (key, effect);
        return null;
    }

    /// <summary>What a room keeps of them, and what was left out (told to the host). Null when none is left.</summary>
    public static Dictionary<string, GameEffect>? Clean(Dictionary<string, GameEffect>? given, List<string> problems)
    {
        if (given is not { Count: > 0 }) return null;
        var kept = new Dictionary<string, GameEffect>();
        foreach (var (id, effect) in given)
        {
            var name = effect?.Name ?? id;
            if (effect == null || !GameFiles.IsId(id)) problems.Add($"The effect \"{name}\" was left out: its id must be small letters, digits and _.");
            else if (EffectCatalog.Kind(id) != null || id == EffectCatalog.None) problems.Add($"The effect \"{name}\" was left out: the app has an effect of that name.");
            else if (EffectCatalog.Kind(effect.Looks) == null) problems.Add($"The effect \"{name}\" was left out: it is made of \"{effect.Looks}\", which the app doesn't have.");
            else if (kept.Count >= Max) problems.Add($"A game has {Max} effects of its own at most; \"{name}\" was left out.");
            else kept[id] = effect;
        }

        return kept.Count > 0 ? kept : null;
    }
}

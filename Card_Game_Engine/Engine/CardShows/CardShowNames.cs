using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Engine.CardShows;

/// <summary>State (v0.59): what a card is just now (frozen); it shows no amount and stays while it is so.</summary>
public enum CardLookGroupEnum { Numbers, Bars, Pieces, Card, State }

/// <summary>When an effect fits: a value going down, going up, or either.</summary>
public enum CardEffectUseEnum { Down, Up, Both }

/// <summary>A way to draw a value on a card, as far as the server needs it.</summary>
/// <param name="At">Where it sits unless the value says otherwise; null: it covers the whole card and has no place.</param>
public sealed record CardLookName(string Id, string Name, CardLookGroupEnum Group, string? At)
{
    /// <summary>It shows a part of something (a bar, a heart that fills), so it has to know what full is.</summary>
    public bool NeedsFull { get; init; } = true;

    /// <summary>It writes digits only, no words.</summary>
    public bool Digits { get; init; }

    /// <summary>The only places it can lie in. Null: any.</summary>
    public string[]? Places { get; init; }

    /// <summary>The most it can count; above it, it stays full and adds a "+".</summary>
    public int? Limit { get; init; }
}

public sealed record CardEffectName(string Id, string Name, CardEffectUseEnum Use);

/// <summary>
/// v0.55: the names the settings of a value on the cards may have (<see cref="CardShow"/>). The browser draws them and
/// has its own entry for each (ClientApp/src/app/shared/card-values: looks-*.ts, changes.ts, effects.ts, figures.ts);
/// this is the same list for the checker, the code form and what the AI is told. CardShowNamesTests compares the two.
/// </summary>
public static class CardShowNames
{
    public static readonly string[] Places = { "top left", "top", "top right", "left", "center", "right", "bottom left", "bottom", "bottom right" };
    public static readonly string[] ColorModes = { "blend", "steps", "one" };
    public static readonly string[] Seats = { "on", "corner", "beside" };
    public static readonly string[] Higher = { "good", "bad", "neither" };

    /// <summary>What a value is drawn as when it names no look, or one that is not there.</summary>
    public const string UsualLook = "badge";

    public const int MostEffects = 3, LevelWords = 5, LongestWord = 14;

    public static readonly CardLookName[] Looks =
    {
        // ---- Numbers and badges
        new("number", "Plain number", CardLookGroupEnum.Numbers, "bottom right") { NeedsFull = false },
        new("badge", "Badge", CardLookGroupEnum.Numbers, "bottom right") { NeedsFull = false },
        new("pill", "Icon and number", CardLookGroupEnum.Numbers, "bottom") { NeedsFull = false },
        new("fraction", "Current of full", CardLookGroupEnum.Numbers, "bottom"),
        new("tab", "Edge tab", CardLookGroupEnum.Numbers, "left") { NeedsFull = false },
        new("fold", "Folded corner", CardLookGroupEnum.Numbers, "top right") { NeedsFull = false, Places = new[] { "top left", "top right", "bottom left", "bottom right" } },
        new("flag", "Hanging flag", CardLookGroupEnum.Numbers, "top left") { NeedsFull = false },
        new("corners", "Playing card corners", CardLookGroupEnum.Numbers, null) { NeedsFull = false },
        new("word", "A word", CardLookGroupEnum.Numbers, "bottom"),
        new("flap", "Flap clock", CardLookGroupEnum.Numbers, "bottom") { NeedsFull = false },
        new("digital", "Digital display", CardLookGroupEnum.Numbers, "bottom") { NeedsFull = false, Digits = true },
        new("giant", "Giant watermark", CardLookGroupEnum.Numbers, null) { NeedsFull = false },

        // ---- Bars and gauges
        new("bar", "Health bar", CardLookGroupEnum.Bars, "bottom"),
        new("strip", "Edge strip", CardLookGroupEnum.Bars, "left") { Places = new[] { "left", "right", "top", "bottom" } },
        new("sidebar", "Side bar", CardLookGroupEnum.Bars, "left"),
        new("thermometer", "Thermometer", CardLookGroupEnum.Bars, "left"),
        new("cells", "Cell bar", CardLookGroupEnum.Bars, "bottom") { Limit = 20 },
        new("rising", "Rising bars", CardLookGroupEnum.Bars, "bottom right"),
        new("ring", "Ring", CardLookGroupEnum.Bars, "bottom right"),
        new("dial", "Needle dial", CardLookGroupEnum.Bars, "bottom"),
        new("pie", "Pie", CardLookGroupEnum.Bars, "bottom right"),
        new("liquid", "Filled shape", CardLookGroupEnum.Bars, "bottom right"),
        new("battery", "Battery", CardLookGroupEnum.Bars, "bottom"),
        new("balance", "Better or worse", CardLookGroupEnum.Bars, "bottom"),
        new("clip", "Sliding clip", CardLookGroupEnum.Bars, "left"),
        new("fuse", "Burning fuse", CardLookGroupEnum.Bars, "bottom"),
        new("hourglass", "Hourglass", CardLookGroupEnum.Bars, "top right"),
        new("moon", "Moon phase", CardLookGroupEnum.Bars, "top right"),
        new("candle", "Melting candle", CardLookGroupEnum.Bars, "bottom left"),
        new("plant", "Growing plant", CardLookGroupEnum.Bars, "bottom left"),

        // ---- Counted pieces
        new("icons", "Row of icons", CardLookGroupEnum.Pieces, "top") { Limit = 10 },
        new("dots", "Dot column", CardLookGroupEnum.Pieces, "left") { Limit = 20 },
        new("coins", "Stack of coins", CardLookGroupEnum.Pieces, "bottom left") { Limit = 20 },
        new("tally", "Tally marks", CardLookGroupEnum.Pieces, "top") { Limit = 30 },
        new("dice", "Dice", CardLookGroupEnum.Pieces, "bottom") { Limit = 36 },
        new("petals", "Petals", CardLookGroupEnum.Pieces, "bottom right") { Limit = 20 },
        new("orbit", "Orbiting points", CardLookGroupEnum.Pieces, "top right") { Limit = 20 },
        new("beads", "Abacus", CardLookGroupEnum.Pieces, "bottom") { Limit = 20 },

        // ---- The card itself
        new("outline", "Line around the card", CardLookGroupEnum.Card, null),
        new("dashes", "Dashes around the card", CardLookGroupEnum.Card, null) { Limit = 30 },
        new("around", "Icons around the card", CardLookGroupEnum.Card, null) { Limit = 20 },
        new("frame", "Frame thickness", CardLookGroupEnum.Card, null),
        new("aura", "Inner glow", CardLookGroupEnum.Card, null),
        new("hue", "Hue over the card", CardLookGroupEnum.Card, null),
        new("hurt", "Hue when hurt", CardLookGroupEnum.Card, null),
        new("faded", "Losing its color", CardLookGroupEnum.Card, null),
        new("level", "Color level", CardLookGroupEnum.Card, null),
        new("flood", "Flooded card", CardLookGroupEnum.Card, null),
        new("spotlight", "Shrinking spotlight", CardLookGroupEnum.Card, null),
        new("cracks", "Cracked glass", CardLookGroupEnum.Card, null),
        new("wounds", "Claw marks", CardLookGroupEnum.Card, null),
        new("burnt", "Burnt edges", CardLookGroupEnum.Card, null),
        new("frozen", "Frozen edges", CardLookGroupEnum.Card, null),
        new("tiles", "Missing tiles", CardLookGroupEnum.Card, null),
        new("doors", "Closing doors", CardLookGroupEnum.Card, null),
        new("rays", "Rays of light", CardLookGroupEnum.Card, null) { Limit = 20 },

        // ---- States
        new("iced", "Frozen", CardLookGroupEnum.State, null) { NeedsFull = false },
        new("poisoned", "Poisoned", CardLookGroupEnum.State, null) { NeedsFull = false },
        new("burning", "On fire", CardLookGroupEnum.State, null) { NeedsFull = false },
        new("asleep", "Asleep", CardLookGroupEnum.State, null) { NeedsFull = false },
        new("shielded", "Shield", CardLookGroupEnum.State, null) { NeedsFull = false },
        new("sideways", "Lies sideways", CardLookGroupEnum.State, null) { NeedsFull = false },
    };

    public static readonly Dictionary<string, string> Travels = new()
    {
        ["instant"] = "Instant", ["count"] = "Count", ["trail"] = "Pale trail", ["steps"] = "One by one", ["spring"] = "Spring",
        ["reel"] = "Slot reel", ["scramble"] = "Scramble",
    };

    public static readonly CardEffectName[] Effects =
    {
        new("float", "Floating number", CardEffectUseEnum.Both), new("pop", "Pop", CardEffectUseEnum.Both),
        new("shake", "Shake", CardEffectUseEnum.Down), new("turn", "Turn over", CardEffectUseEnum.Both), new("stamp", "Stamp", CardEffectUseEnum.Up),
        new("jelly", "Jelly", CardEffectUseEnum.Both), new("spin", "Full spin", CardEffectUseEnum.Up),
        new("ghost", "Ghost of the old value", CardEffectUseEnum.Both), new("glitch", "Glitch", CardEffectUseEnum.Down),
        new("flash", "Color flash", CardEffectUseEnum.Both), new("glow", "Soft glow", CardEffectUseEnum.Up),
        new("shockwave", "Shockwave", CardEffectUseEnum.Both), new("pieces", "Pieces fly off", CardEffectUseEnum.Down),
        new("gather", "Drawn in", CardEffectUseEnum.Up), new("stars", "Circling stars", CardEffectUseEnum.Up),
        new("fire", "On fire", CardEffectUseEnum.Up), new("lightning", "Lightning", CardEffectUseEnum.Up),
        new("arrows", "Arrows", CardEffectUseEnum.Both), new("confetti", "Confetti", CardEffectUseEnum.Up),
        new("crack", "Crack", CardEffectUseEnum.Down), new("drip", "Drip", CardEffectUseEnum.Down), new("splat", "Splat", CardEffectUseEnum.Down),
        new("bandage", "Bandage", CardEffectUseEnum.Up), new("token", "Token drops", CardEffectUseEnum.Up), new("slash", "Slash", CardEffectUseEnum.Down),
        new("hit", "White hit", CardEffectUseEnum.Down), new("recoil", "Card recoil", CardEffectUseEnum.Down),
        new("lift", "Lift to the player", CardEffectUseEnum.Both), new("sweep", "Color sweep", CardEffectUseEnum.Both),
        new("shine", "Shine", CardEffectUseEnum.Up), new("bite", "Bite", CardEffectUseEnum.Down),
    };

    /// <summary>The drawings for badges, filled shapes and icons.</summary>
    public static readonly Dictionary<string, string> Figures = new()
    {
        ["circle"] = "Circle", ["heart"] = "Heart", ["shield"] = "Shield", ["drop"] = "Drop", ["hexagon"] = "Hexagon", ["diamond"] = "Diamond",
        ["square"] = "Square", ["star"] = "Star", ["burst"] = "Burst", ["gem"] = "Gem", ["banner"] = "Banner", ["flame"] = "Flame",
        ["sword"] = "Sword", ["swords"] = "Crossed swords", ["dagger"] = "Dagger", ["axe"] = "Axe", ["spear"] = "Spear", ["bow"] = "Bow and arrow",
        ["hammer"] = "War hammer", ["claws"] = "Claws", ["fist"] = "Fist", ["target"] = "Target", ["bomb"] = "Bomb", ["bullet"] = "Bullet",
        ["blast"] = "Explosion", ["bolt"] = "Lightning", ["helmet"] = "Helmet", ["castle"] = "Castle", ["plus"] = "Cross", ["skull"] = "Skull",
        ["leaf"] = "Leaf", ["coin"] = "Coin", ["key"] = "Key", ["flask"] = "Flask", ["book"] = "Book", ["clock"] = "Clock", ["crown"] = "Crown",
        ["sun"] = "Sun", ["moon"] = "Moon", ["snow"] = "Snowflake", ["paw"] = "Paw", ["spark"] = "Sparkle", ["eye"] = "Eye", ["up"] = "Arrow up",
        ["flag"] = "Flag", ["note"] = "Note", ["foot"] = "Boot",
    };

    /// <summary>The states there are, as code writes them.</summary>
    public static string States => string.Join(", ", Looks.Where(l => l.Group == CardLookGroupEnum.State).Select(l => InCode(l.Id)));

    /// <summary>v0.59: whether a look is a state (frozen): it shows no value.</summary>
    public static bool IsState(string? look) => Look(look).Group == CardLookGroupEnum.State;

    public static CardLookName Look(string? id) => Looks.FirstOrDefault(l => l.Id == id) ?? Looks.First(l => l.Id == UsualLook);

    // ---------------------------------------------------------------- the settings that take one of these names

    private static Dictionary<string, string> Plain(IEnumerable<string> names) => names.ToDictionary(n => n);

    /// <summary>Per setting (its name in the file): each name it may have, with what people read for it.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Settings = new()
    {
        ["look"] = Looks.ToDictionary(l => l.Id, l => l.Name),
        ["at"] = Plain(Places),
        ["numberAt"] = Plain(Seats),
        ["colorMode"] = Plain(ColorModes),
        ["shape"] = Figures,
        ["icon"] = Figures,
        ["higher"] = Plain(Higher),
        ["travel"] = Travels,
        ["down"] = Effects.ToDictionary(e => e.Id, e => e.Name),
        ["up"] = Effects.ToDictionary(e => e.Id, e => e.Name),
    };

    /// <summary>Whether a setting takes one of the names here (down and up: a list of them).</summary>
    public static bool Takes(string setting) => Settings.ContainsKey(setting);

    public static IReadOnlyCollection<string> Of(string setting) => Settings[setting].Keys;

    /// <summary>The name a text stands for: itself, "bottom_right" for "bottom right", or what people read for it ("filled shape"). Null: none.</summary>
    public static string? Find(string setting, string text)
    {
        var names = Settings[setting];
        if (names.ContainsKey(text)) return text;
        var wanted = CloseNames.Fold(text);
        return names.Keys.FirstOrDefault(n => CloseNames.Fold(n) == wanted) ?? names.Where(n => CloseNames.Fold(n.Value) == wanted).Select(n => n.Key).FirstOrDefault();
    }

    /// <summary>A name as code writes it: bottom right is bottom_right.</summary>
    public static string InCode(string name) => CodeNames.Safe(name.Replace(' ', '_'));

    /// <summary>"Did you mean heart?", or all the names when there are few of them and none is close.</summary>
    public static string Instead(string setting, string text)
    {
        var names = Settings[setting];
        var close = CloseNames.Nearest(text, names, n => n.Key).Concat(CloseNames.Nearest(text, names, n => n.Value)).Select(n => n.Key).Distinct().Take(3).ToList();
        return close.Count > 0 ? $"Did you mean {string.Join(" or ", close)}?"
            : names.Count <= 9 ? $"It can be {string.Join(", ", names.Keys)}." : "";
    }
}

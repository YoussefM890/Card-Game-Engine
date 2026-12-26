using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Files;

namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// v0.57: a setting that is one of a list (a sound, an icon, a color: <see cref="ParameterPickers"/>). It holds the name
/// picked, or a formula giving one, as a choice variable's value does: if(game.Turn = me, coin, bell).
/// </summary>
public static partial class PickedValue
{
    /// <summary>The word for nothing picked: no sound, no icon, the usual color.</summary>
    public const string None = SoundCatalog.None;

    [GeneratedRegex(@"^[\p{L}\p{N}_\-]+$")]
    private static partial Regex OneWord();

    [GeneratedRegex("(\"[^\"]*\")|#[0-9a-fA-F]{6}\\b")]
    private static partial Regex ColorInFormula();

    [GeneratedRegex(@"^\s*\{([^{}]*)\}\s*$")]
    private static partial Regex WholeInBraces();

    [GeneratedRegex(@"^[\p{L}_][\p{L}\p{N}_]*$")]
    private static partial Regex PlainWord();

    /// <summary>What a name never has and every formula giving one does: signs, brackets, quotes, a name reached with a dot.</summary>
    [GeneratedRegex(@"[{}()""=<>+*/]|\.\p{L}")]
    private static partial Regex FormulaSigns();

    /// <summary>
    /// Whether the text is a name as it stands (one nobody added yet too), not a formula giving one: "Rock and roll" is a name.
    /// The builder reads it the same way (shared/functions/picked-value.ts, isPickedName).
    /// </summary>
    public static bool IsName(string text)
    {
        text = text.Trim();
        return OneWord().IsMatch(text) || Colors.Is(text) || SoundCatalog.All.Any(s => s.Id == text) ||
               !FormulaSigns().IsMatch(text);
    }

    /// <summary>The formula with its colors in quotes, as code has to write them (# begins a comment there).</summary>
    public static string Quoted(string text) => ColorInFormula().Replace(text, m => m.Groups[1].Success ? m.Value : $"\"{m.Value}\"");

    /// <summary>A formula written as a message writes one, {game.Weather}, without its braces; any other text as it is.</summary>
    public static string WithoutBraces(string text) => WholeInBraces().Match(text) is { Success: true } m ? m.Groups[1].Value.Trim() : text;

    /// <summary>A name as a formula writes it: in quotes when it is more than one plain word ("card.place", "#c0392b").</summary>
    public static string InFormula(string name) => PlainWord().IsMatch(name) ? name : $"\"{name}\"";

    /// <summary>
    /// The app's own word of a list (its picker), written as the app writes it, whatever its capitals: Hit is hit. Null: none of
    /// its words. A formula gives such words too, and a game may have a choice or a player of the same name.
    /// </summary>
    public static string? AppWord(string? picker, string name) => (picker switch
    {
        ParameterPickers.Icon => CardShowNames.Figures.Keys,
        ParameterPickers.Sound => SoundCatalog.All.Select(s => s.Id),
        ParameterPickers.Effect or ParameterPickers.Animation => EffectCatalog.All.Select(k => k.Id),
        ParameterPickers.Ends => EffectCatalog.Endings.Select(e => e.Id),
        ParameterPickers.Color => Enumerable.Empty<string>(),
        _ => null,
    })?.Append(None).FirstOrDefault(word => string.Equals(word, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Every name a list has, with what people read for it: what a formula field offers.</summary>
    public static IEnumerable<(string Name, string Note)> Names(string picker, IReadOnlyDictionary<string, GameFile>? files,
        IReadOnlyDictionary<string, GameEffect>? effects = null) => picker switch
    {
        ParameterPickers.Icon => CardShowNames.Figures.Select(f => (f.Key, $"icon: {f.Value.ToLowerInvariant()}")).Append((None, "no icon")),
        ParameterPickers.Sound => (files ?? new Dictionary<string, GameFile>()).Where(f => f.Value?.Kind == GameFiles.Sound).Select(f => (f.Key, "a sound of the game"))
            .Concat(SoundCatalog.Extra.Concat(SoundCatalog.Events).Select(s => (s.Id, $"the app's sound: {s.Name.ToLowerInvariant()}")))
            .Append((None, "no sound")),
        ParameterPickers.Effect or ParameterPickers.Animation => (effects ?? new Dictionary<string, GameEffect>()).Where(e => e.Value != null)
            .Select(e => (e.Key, $"the game's own effect: {e.Value.Name ?? e.Key}"))
            .Concat(EffectCatalog.All.Where(k => k.OnValue || picker == ParameterPickers.Animation).Select(k => (k.Id, $"effect: {k.Text.ToLowerInvariant()}")))
            .Append((None, "no effect")),
        ParameterPickers.Ends => EffectCatalog.Endings.Select(e => (e.Id, e.Text.ToLowerInvariant())),
        _ => new[] { (None, "the usual color") },
    };
}

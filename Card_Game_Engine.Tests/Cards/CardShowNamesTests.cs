using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.CardShows;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>v0.55: the browser draws the looks and effects, the server tells the AI and the checker their names: one list, kept twice.</summary>
public class CardShowNamesTests
{
    private static string Read(string file, [CallerFilePath] string source = "") => File.ReadAllText(
        Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", "src", "app", "shared", "card-values", file)).Replace("\r\n", "\n");

    /// <summary>The entries of a list in the browser's code ("  heart: {"), each with its text up to the next one.</summary>
    private static List<(string Id, string Name, string Text)> Entries(string file, string from = "")
    {
        var code = Read(file);
        code = code[code.IndexOf(from, StringComparison.Ordinal)..];
        return Regex.Matches(code, @"^  (\w+): \{(.*?)(?=^  \w+: \{|^\};)", RegexOptions.Multiline | RegexOptions.Singleline)
            .Select(m => (m.Groups[1].Value, Regex.Match(m.Groups[2].Value, "name: '([^']+)'").Groups[1].Value, m.Groups[2].Value)).ToList();
    }

    [Fact]
    public void The_looks_are_the_browsers()
    {
        var looks = new[] { "looks-numbers.ts", "looks-gauges.ts", "looks-counted.ts", "looks-card.ts", "looks-states.ts" }.SelectMany(f => Entries(f)).ToList();
        Assert.Equal(looks.Select(l => $"{l.Id}: {l.Name}"), CardShowNames.Looks.Select(l => $"{l.Id}: {l.Name}"));
        foreach (var (id, _, text) in looks)
        {
            var look = CardShowNames.Look(id);
            var card = text.Contains("...CARD"); // a look of the whole card: it needs full, and has no place
            Assert.True(look.NeedsFull == (card || text.Contains("needsFull: true")), id);
            Assert.True(look.Digits == text.Contains("digits: true"), id);
            Assert.True(look.Limit != null == text.Contains("limit: "), id);
            Assert.True(look.Places != null == text.Contains("places: "), id);
            Assert.True((look.Group == CardLookGroupEnum.State) == text.Contains("...STATE"), id);
            if (card || text.Contains("...STATE") || text.Contains("whole: true") && !text.Contains("places: ")) Assert.True(look.At == null, id);
            else Assert.True(look.At == (Regex.Match(text, "at: '([^']+)'") is { Success: true } at ? at.Groups[1].Value : "bottom right"), id);
        }
    }

    [Fact]
    public void So_are_the_changes_effects_and_drawings()
    {
        Assert.Equal(Entries("changes.ts", "export const TRAVELS").Select(t => $"{t.Id}: {t.Name}"), CardShowNames.Travels.Select(t => $"{t.Key}: {t.Value}"));
        Assert.Equal(Entries("figures.ts", "export const FIGURES").Select(t => $"{t.Id}: {t.Name}"), CardShowNames.Figures.Select(t => $"{t.Key}: {t.Value}"));
        var uses = new Dictionary<string, CardEffectUseEnum> { ["loss"] = CardEffectUseEnum.Down, ["gain"] = CardEffectUseEnum.Up, ["both"] = CardEffectUseEnum.Both };
        Assert.Equal(Entries("effects.ts", "export const EFFECTS").Select(e => new CardEffectName(e.Id, e.Name, uses[Regex.Match(e.Text, "use: '(\\w+)'").Groups[1].Value])), CardShowNames.Effects);
    }

    [Fact]
    public void And_the_places_and_limits()
    {
        var model = Read("model.ts");
        string List(string name) => Regex.Match(model, $@"{name} = \[(.*?)\]").Groups[1].Value.Replace("'", "");
        Assert.Equal(List("PLACES"), string.Join(", ", CardShowNames.Places));
        Assert.Equal(List("SEATS"), string.Join(", ", CardShowNames.Seats));
        Assert.Equal(List("LEVEL_WORDS").Split(',').Length, CardShowNames.LevelWords);
        Assert.Contains($"MOST_VALUES = {CardShow.Most};", model);
        Assert.Contains($"MOST_STATES = {CardShow.MostStates};", model);
        Assert.Contains($"STATE_MS = {CardShow.StateMs};", Read("card-states.ts"));
        Assert.Contains($"MOST_EFFECTS = {CardShowNames.MostEffects};", model);
        Assert.Contains($"look: '{CardShowNames.UsualLook}'", Read("settings.ts"));
    }

    [Theory]
    [InlineData("look", "filled_shape", "liquid")]
    [InlineData("look", "Health bar", "bar")]
    [InlineData("at", "bottom_right", "bottom right")]
    [InlineData("shape", "crossed swords", "swords")]
    [InlineData("down", "floating_number", "float")]
    [InlineData("down", "explode", null)]
    public void A_name_is_found_however_it_is_written(string setting, string text, string? name) => Assert.Equal(name, CardShowNames.Find(setting, text));
}

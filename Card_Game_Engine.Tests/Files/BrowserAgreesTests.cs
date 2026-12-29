using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Files;

namespace Card_Game_Engine.Tests.Files;

/// <summary>v0.57: the lists the browser keeps for itself say the same as the engine's.</summary>
public class BrowserAgreesTests
{
    private static string Client(string path, [CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (!File.Exists(Path.Combine(dir!.FullName, "Card_Game_Engine", "Card_Game_Engine.csproj"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp", "src", path)).Replace("\r\n", "\n");
    }

    private static Dictionary<string, string> Names(string text, string list)
    {
        var body = Regex.Match(text, $@"export const {list}[^=]*= \{{(.*?)\}};", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(body, @"'?([\w.\-]+)'?: '([^']+)'").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
    }

    [Fact]
    public void The_sounds_have_the_same_names_and_each_has_its_files()
    {
        var service = Client("app/shared/services/sound.service.ts");
        Assert.Equal(SoundCatalog.Events.ToDictionary(s => s.Id, s => s.Name), Names(service, "SOUND_NAMES"));
        Assert.Equal(SoundCatalog.Extra.ToDictionary(s => s.Id, s => s.Name), Names(service, "EXTRA_SOUNDS"));
        Assert.Equal(SoundCatalog.Moments.ToDictionary(s => s.Id, s => s.Name), Names(service, "CARD_MOMENTS"));
        var set = JsonNode.Parse(Client("assets/sounds/table/set.json"))!["sounds"]!.AsObject();
        Assert.Equal(SoundCatalog.Events.Select(s => s.Id).Order(), set.Select(s => s.Key).Order());
        // (an event without files is silent, or heard as a usual one: sound.service.ts)
        Assert.All(set.SelectMany(s => s.Value!["files"]!.AsArray()), file => Assert.StartsWith("RIFF", Client($"assets/sounds/table/{file}")));
        Assert.All(SoundCatalog.Extra, s => Assert.StartsWith("RIFF", Client($"assets/sounds/extra/{s.Id}.wav")));
        // Fire 2 is fire_2: the lists put the numbered ones together by their names (SOUND_GROUPS)
        Assert.All(SoundCatalog.Extra.Where(s => char.IsDigit(s.Name[^1]) || char.IsDigit(s.Id[^1])), s => Assert.Equal(s.Id, GameFiles.IdOf(s.Name)));
    }

    /// <summary>The settings that are one of a list (picked-value.ts): the same ids, each with a default unless a step needs it.</summary>
    [Fact]
    public void The_settings_that_are_one_of_a_list_are_the_same()
    {
        var browser = Regex.Match(Client("app/shared/functions/picked-value.ts"), @"PICKED_SETTINGS = \{([^}]*)\}").Groups[1].Value;
        var there = Regex.Matches(browser, @"(\w+): (\d+)").ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
        var actions = Card_Game_Engine.Engine.EngineRegistry.Catalog.Actions.ToList();
        var here = actions.SelectMany(a => a.Parameters).Where(p => p.Picker != null).ToList();
        Assert.Equal(there.OrderBy(t => t.Key), here.Select(p => KeyValuePair.Create(p.Picker!, p.Id)).Distinct().OrderBy(t => t.Key));
        Assert.All(actions, a => Assert.All(a.Parameters.Where(p => p.Picker != null),
            p => Assert.Equal(a.Required.Any(g => g.Contains(p.Id)), p.WhenLeftOut == null)));
    }

    [Fact]
    public void The_files_have_the_same_limits()
    {
        var rules = Client("app/shared/files/file-rules.ts").Replace("_", "");
        foreach (var limit in GameFiles.Limits)
        {
            var line = Regex.Match(rules, limit.Kind + @": \{bytes: (\d+)(?:, seconds: (\d+))?\}");
            Assert.Equal(limit.Bytes.ToString(CultureInfo.InvariantCulture), line.Groups[1].Value);
            Assert.Equal(limit.Seconds?.ToString(CultureInfo.InvariantCulture) ?? "", line.Groups[2].Value);
        }

        Assert.Contains($"MAXFILES = {GameFiles.MaxFiles};", rules);
        Assert.Contains($"MAXTOTAL = {GameFiles.MaxTotal};", rules);
    }

    [Fact]
    public void The_guides_example_of_a_look_and_its_sounds_is_read()
    {
        var guide = Client("assets/Ai Guide Code.md");
        var code = guide[(guide.IndexOf("```python", guide.IndexOf("## 2.15", StringComparison.Ordinal), StringComparison.Ordinal) + 10)..];
        code = code[..code.IndexOf("```", StringComparison.Ordinal)];
        var (look, steps) = (code[..code.IndexOf("play_sound", StringComparison.Ordinal)], code[code.IndexOf("play_sound", StringComparison.Ordinal)..]);
        var read = CodeReader.Read("game(\"Sea\")\nSouth = Player(\"Bottom\")\nboard(rows=1, columns=1)\nStock = Cell(row=1, column=1)\n" + look +
                                   "@when(game_start)\ndef storm():\n    " + steps.TrimEnd().Replace("\n", "\n    ") + "\n");
        Assert.Empty(read.Problems);
        var appearance = read.Game!["appearance"]!;
        Assert.Equal("""{"card.shuffle":"waves","game.end":"none"}""", appearance["sounds"]!.ToJsonString());
        Assert.Equal("sea_song", (string?)appearance["music"]);
        Assert.Equal(3, read.Game["rules"]![0]!["actions"]!.AsArray().Count);
    }
}

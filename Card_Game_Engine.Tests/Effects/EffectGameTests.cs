using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Engine.Names;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Effects;

/// <summary>v0.59: effects as a game keeps them: the file, the code, renames, moved cells, the checker, and the browser's list.</summary>
public class EffectGameTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The small game of <see cref="EffectTests"/> with a rule whose steps have these looks.</summary>
    private static JsonObject Game(params (int Action, (P Id, string Value)[] Settings)[] steps)
    {
        var game = (JsonObject)JsonNode.Parse(EffectTests.Small)!;
        game["rules"] = new JsonArray(new JsonObject
        {
            ["name"] = "fight", ["description"] = "Fight", ["triggers"] = new JsonArray(new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() }),
            ["actions"] = new JsonArray(steps.Select(s => (JsonNode)new JsonObject
            {
                ["id"] = s.Action,
                ["parameters"] = new JsonArray(s.Settings.Select(p => (JsonNode)new JsonObject { ["id"] = (int)p.Id, ["value"] = p.Value }).ToArray()),
            }).ToArray()),
        });
        return game;
    }

    private static (int, (P, string)[]) Hurt(params (P, string)[] looks) =>
        (7, new (P, string)[] { (P.Variable, "1"), (P.AtPositions, "2"), (P.Value, "-2") }.Concat(looks).ToArray());

    private static (int, (P, string)[]) Show(params (P, string)[] settings) => (25, settings);

    private static List<GameCheck> Said(JsonObject game) => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!);

    private static List<string> About(JsonObject game) => Said(game).Select(c => c.Message).Where(m => m.Contains("ffect") || m.Contains("Animation")).ToList();

    [Fact]
    public void Steps_with_effects_read_back_from_code_as_they_were()
    {
        var game = Game(Hurt((P.Effect, "attack"), (P.EffectFrom, "game.Attacker"), (P.Ends, "\"blocked\" if 1 = 2 else \"hits\""), (P.EffectText, "Blocked {amount}"), (P.Color, "#4aa3ff"),
                (P.Sound, "none"), (P.Speed, "slow")),
            Hurt((P.Effect, "fireball"), (P.EffectFrom, "-2")),
            Show((P.Animation, "arrow"), (P.EffectFrom, "game.Attacker"), (P.Targets, "0, -2, me, cards(1)")),
            Show((P.Animation, "screen_shake")));
        var code = CodeWriter.Write(game.ToJsonString());
        Assert.Contains("effect=attack", code);
        Assert.Contains("attacker=game.Attacker", code);
        Assert.Contains("show_animation(screen_shake)", code);
        Assert.Contains("\"fireball\": {\"name\": \"Fire ball\"", code);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems) + code);
        Assert.Equal(code, CodeWriter.Write(read.Game));
        static string Of(JsonNode? node) => node!.ToJsonString();
        Assert.Equal(Of(game["effects"]), Of(read.Game["effects"]));
        for (var i = 0; i < 4; i++)
        foreach (var setting in game["rules"]![0]!["actions"]![i]!["parameters"]!.AsArray())
        {
            var back = read.Game["rules"]![0]!["actions"]![i]!["parameters"]!.AsArray().SingleOrDefault(p => (int)p!["id"]! == (int)setting!["id"]!);
            Assert.True(back != null && $"{back["value"]}" == $"{setting!["value"]}", $"step {i + 1}, {(P)(int)setting!["id"]!}: {setting["value"]} came back as {back?["value"]}\n{code}");
        }
    }

    [Fact]
    public void A_renamed_variable_and_player_and_a_moved_cell_are_followed()
    {
        var game = Game(Hurt((P.Effect, "attack"), (P.EffectFrom, "game.Attacker"), (P.EffectText, "{this.Health} left")), Show((P.Animation, "arrow"), (P.EffectFrom, "Seat 2"), (P.Targets, "0, Seat 1, -2")));
        game["effects"]!["fireball"]!["text"] = "{game.Attacker} {amount}";
        string Setting(JsonObject from, int step, P id) => $"{from["rules"]![0]!["actions"]![step]!["parameters"]!.AsArray().Single(p => (int)p!["id"]! == (int)id)!["value"]}";
        var renamed = NameChanges.Rename(game, NameKinds.Variable, "Attacker", "Champion").Game!;
        Assert.Equal("game.Champion", Setting(renamed, 0, P.EffectFrom));
        Assert.Equal("{game.Champion} {amount}", $"{renamed["effects"]!["fireball"]!["text"]}");
        Assert.Equal("{this.Life} left", Setting(NameChanges.Rename(game, NameKinds.Variable, "Health", "Life").Game!, 0, P.EffectText));
        Assert.Equal("North", Setting(NameChanges.Rename(game, NameKinds.Player, "Seat 2", "North").Game!, 1, P.EffectFrom));
        var moved = CellMoves.Apply(game, new Dictionary<int, int> { [0] = 2, [2] = 0 }).Game!;
        Assert.Equal(("2, Seat 1, -2", "Seat 2"), (Setting(moved, 1, P.Targets), Setting(moved, 1, P.EffectFrom)));
    }

    [Fact]
    public void The_checker_has_nothing_to_say_about_effects_that_work()
    {
        Assert.Empty(About(Game(Hurt((P.Effect, "attack"), (P.EffectFrom, "game.Attacker"), (P.Ends, "blocked"), (P.EffectText, "{this.Health} {amount}")),
            Hurt((P.Effect, "\"fireball\" if 1 = 2 else \"attack\""), (P.EffectFrom, "game.Attacker")), Hurt((P.Effect, "none")),
            Show((P.Animation, "arrow"), (P.EffectFrom, "Seat 1"), (P.Targets, "me, 0, game.Attacker")), Show((P.Animation, "screen_shake")))));
    }

    public static IEnumerable<object[]> Wrong() => new (string Said, (int, (P, string)[]) Step)[]
    {
        ("there is no effect \"atack\", so none is shown. Did you mean attack?", Hurt((P.Effect, "atack"))),
        ("Attack doesn't know where it comes from, so it is shown as a hit", Hurt((P.Effect, "attack"))),
        ("Arrow doesn't know where it comes from, so it is shown as a pulse", Show((P.Animation, "arrow"), (P.Targets, "0"))),
        ("Heal comes from nowhere", Hurt((P.Effect, "heal"), (P.EffectFrom, "game.Attacker"))),
        ("Hit can't be blocked or stopped", Hurt((P.Effect, "hit"), (P.Ends, "blocked"))),
        ("an effect ends with hits, blocked or stopped", Hurt((P.Effect, "attack"), (P.EffectFrom, "game.Attacker"), (P.Ends, "gone"))),
        ("\"Color\" and \"Speed\" belong to an effect", Hurt((P.Color, "#ffffff"), (P.Speed, "fast"))),
        ("so the effect keeps its usual color", Hurt((P.Effect, "hit"), (P.Color, "red"))),
        ("Pulse is made for the step Show Animation", Hurt((P.Effect, "pulse"))),
        ("nothing is shown, because it doesn't say on what", Show((P.Animation, "pulse"))),
        ("is no cell of the board and no player", Show((P.Animation, "pulse"), (P.Targets, "77"))),
        ("takes cards, cells or players", Show((P.Animation, "pulse"), (P.Targets, "game.Attacker.count > 1"))),
        ("not everybody may see Secret", (7, new (P, string)[] { (P.Variable, "3"), (P.Value, "1"), (P.Effect, "hit") })),
        ("Attacker holds cards, so no effect plays", (6, new (P, string)[] { (P.Variable, "4"), (P.Value, "2"), (P.Effect, "hit") })),
    }.Select(w => new object[] { w.Said, w.Step.Item1, w.Step.Item2.Select(s => $"{(int)s.Item1}|{s.Item2}").ToArray() });

    [Theory]
    [MemberData(nameof(Wrong))]
    public void The_checker_says_what_an_effect_misses(string said, int action, string[] settings)
    {
        var game = Game((action, settings.Select(s => s.Split('|', 2)).Select(s => ((P)int.Parse(s[0]), s[1])).ToArray()));
        Assert.Contains(Said(game), c => c.Message.Contains(said));
    }

    [Fact]
    public void Own_effects_that_cannot_be_are_told()
    {
        var game = Game();
        game["effects"] = JsonNode.Parse("""{"hit": {"looks": "attack"}, "Bad id": {"looks": "hit"}, "smoke": {"looks": "fog"}, "ice": {"looks": "hit", "color": "blue", "text": "{game.Nobody}"}}""");
        var said = string.Join("\n", Said(game).Select(c => c.Message));
        foreach (var part in new[] { "the app has an effect of that name", "its id must be small letters", "it is made of \"fog\"", "the color \"blue\"", "Nobody" }) Assert.Contains(part, said);
    }

    // ---- the browser draws the same effects, as long as the server counts on

    private static string Browser(string file, [System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (!Directory.Exists(Path.Combine(folder!.FullName, "Card_Game_Engine", "ClientApp"))) folder = folder.Parent;
        return File.ReadAllText(Path.Combine(folder.FullName, "Card_Game_Engine", "ClientApp", "src", "app", "shared", "effects", file));
    }

    [Fact]
    public void The_browser_has_the_same_effects()
    {
        var there = Regex.Matches(Browser("library.ts"), @"\{id: '(\w+)', name: '([^']+)', text: '([^']+)'(?<more>[^}]*)\}").Select(m =>
        {
            var more = m.Groups["more"].Value;
            bool Has(string what) => more.Contains($"{what}: true");
            return (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, Has("from"), Has("ends"), !Has("only"), more.Contains("fits: -1") ? -1 : more.Contains("fits: 1") ? 1 : 0,
                Regex.Match(more, @"sound: '(\w+)'") is { Success: true } sound ? sound.Groups[1].Value : "none");
        }).ToList();
        Assert.Equal(EffectCatalog.All.Select(k => (k.Id, k.Name, k.Text, k.From, k.Ends, k.OnValue, k.Fits, k.Sound)),
            there.Take(EffectCatalog.All.Count).Select(t => (t.Item1, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6, t.Item7, t.Item8)));
        Assert.Equal(EffectCatalog.Endings.Select(e => (e.Id, e.Name, e.Text)), there.Skip(EffectCatalog.All.Count).Select(t => (t.Item1, t.Item2, t.Item3)));
    }

    [Fact]
    public void They_take_as_long_on_both_sides()
    {
        var there = Regex.Matches(Browser("timing.ts"), @"'([a-z_ ]+)': \{contact: (\d+), over: (\d+)\}").ToDictionary(m => m.Groups[1].Value, m => (int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
        Assert.True(there.Count > 10);
        Assert.Contains($"WORDS_MS = {EffectCatalog.WordsMs};", Browser("timing.ts"));
        Assert.Contains($"ASIDE_MS = {EffectCatalog.AsideMs}, HOME_MS = {EffectCatalog.HomeMs};", Browser("timing.ts"));
        foreach (var kind in EffectCatalog.All)
        foreach (var ends in EffectCatalog.Endings.Where(e => kind.Ends || e.Id == EffectCatalog.Hits))
            Assert.Equal(EffectCatalog.Times(kind.Id, ends.Id), there[ends.Id == EffectCatalog.Hits ? kind.Id : $"{kind.Id} {ends.Id}"]);
    }
}

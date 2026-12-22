using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;

namespace Card_Game_Engine.Tests.Code;

/// <summary>
/// v0.54: the writer (game to code) never refuses a game the engine can import. Set CGE_CODE_OUT to a folder to
/// get every printed file there (the dev script .planning/gauntlet/check-code.py checks them with Python's own
/// parser), and CGE_GAUNTLET to the gauntlet folder to print its games too.
/// </summary>
public class CodeWriterTests
{
    public static IEnumerable<object[]> GameFiles() => CodeGames.All().Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(GameFiles))]
    public void Every_game_is_written_as_code(string file)
    {
        var code = CodeWriter.Write(File.ReadAllText(CodeGames.PathOf(file)));
        Assert.StartsWith("game(", code);
        if (Environment.GetEnvironmentVariable("CGE_CODE_OUT") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, CodeGames.FlatName(file) + ".py"), code);
        }
    }

    /// <summary>War as the PO reviewed its code form (layer 3). A change to the form shows here first: look at the
    /// new print, and save it over war.golden.py only when it reads better.</summary>
    [Fact]
    public void War_prints_as_reviewed()
    {
        var code = CodeWriter.Write(File.ReadAllText(CodeGames.PathOf("library/war.json")));
        var golden = File.ReadAllText(Path.Combine(CodeGames.Source(), "war.golden.py"));
        Assert.Equal(golden.Replace("\r\n", "\n"), code.Replace("\r\n", "\n"));
    }

    [Fact]
    public void A_game_with_an_unknown_step_a_broken_formula_and_an_unknown_part_still_prints()
    {
        var game = JsonNode.Parse(File.ReadAllText(CodeGames.PathOf("library/war.json")))!.AsObject();
        var actions = game["rules"]![0]!["actions"]!.AsArray();
        actions.Add(new JsonObject { ["id"] = 999, ["parameters"] = new JsonArray(new JsonObject { ["id"] = 1, ["value"] = "x" }) });
        game["manualTriggers"]![0]!["availableWhen"] = "game.Cards_up = = No and [Rank:here]";
        game["somethingNew"] = new JsonObject { ["a"] = 1 };
        var code = CodeWriter.Write(game);
        Assert.Contains("step(999, {1: \"x\"})", code);
        Assert.Contains("available_when=formula(\"game.Cards_up = = No and [Rank:here]\")", code);
        Assert.Contains("extra(\"somethingNew\", {\"a\": 1})", code);
    }
}

/// <summary>The games the code tests read: the Library, the sample games and (with CGE_GAUNTLET) the gauntlet's.</summary>
public static class CodeGames
{
    public static IEnumerable<string> All()
    {
        var assets = Assets();
        foreach (var folder in new[] { "library", "sample-games" })
        foreach (var file in Directory.GetFiles(Path.Combine(assets, folder), "*.json").OrderBy(f => f))
            if (Path.GetFileName(file) != "index.json" && Importable(file))
                yield return $"{folder}/{Path.GetFileName(file)}";

        if (Environment.GetEnvironmentVariable("CGE_GAUNTLET") is not { Length: > 0 } gauntlet || !Directory.Exists(gauntlet)) yield break;
        foreach (var file in Directory.GetFiles(gauntlet, "*.json", SearchOption.AllDirectories).OrderBy(f => f))
        {
            var name = Path.GetFileName(file);
            if (name.Contains("playtest") || name.Contains("checks") || name.StartsWith("sim") || name.Contains("report")) continue;
            if (!Importable(file)) continue;
            yield return "gauntlet:" + Path.GetRelativePath(gauntlet, file).Replace('\\', '/');
        }
    }

    private static bool Importable(string file)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(file)) as JsonObject;
            return node != null && node.ContainsKey("rules") && node.ContainsKey("grid") && node.ContainsKey("width") &&
                   node.Deserialize<CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) != null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string PathOf(string file) =>
        file.StartsWith("gauntlet:")
            ? Path.Combine(Environment.GetEnvironmentVariable("CGE_GAUNTLET")!, file["gauntlet:".Length..])
            : Path.Combine(Assets(), file);

    public static string FlatName(string file) =>
        file.Replace("gauntlet:", "gauntlet-").Replace('/', '-').Replace(".json", "");

    public static string Source([System.Runtime.CompilerServices.CallerFilePath] string source = "") => Path.GetDirectoryName(source)!;

    public static string Assets([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets");
    }
}

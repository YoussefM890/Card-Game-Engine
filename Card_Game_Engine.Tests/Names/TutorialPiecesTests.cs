using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.63: the tutorial hands out triggers, steps and settings by their keys, and points at them by the names the lists have. A name
/// changed here and not there would leave the player without the step of a chapter: no list offers it, and nobody says why.
/// </summary>
public class TutorialPiecesTests
{
    private static string Chapters([CallerFilePath] string source = "") => string.Join("\n", Directory.GetFiles(
        Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", "src", "app", "tutorial"), "*.ts", SearchOption.AllDirectories).Select(File.ReadAllText));

    private static IEnumerable<ElementDefinition> Elements => EngineRegistry.Catalog.Triggers.Cast<ElementDefinition>().Concat(EngineRegistry.Catalog.Actions);

    [Fact]
    public void Every_piece_that_is_handed_out_is_one_of_the_engine()
    {
        var there = Elements.SelectMany(e => new[] { e.Key }.Concat(e.Parameters.Select(p => p.Key).Concat(e.OneFields.Select(f => f.Key)).Select(key => $"{e.Key}.{key}"))).ToHashSet();
        var given = Regex.Matches(Chapters(), @"'piece:([\w.]+)'").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains("moveCard", given);
        Assert.Empty(given.Where(piece => !there.Contains(piece)));
    }

    [Fact]
    public void Every_name_the_tutorial_points_at_in_a_list_is_one_of_the_engine()
    {
        // (a list shows "Play a card (Manual)", and the tutorial looks for "Play a card")
        static string Short(string name) => Regex.Replace(name, @" \(.*\)$", "");
        var there = Elements.SelectMany(e => new[] { e.Display }.Concat(e.Parameters.Select(p => p.Display)).Concat(e.OneFields.Select(f => f.Display))).Select(Short).ToHashSet();
        var named = Regex.Matches(Chapters(), @"\boption: '([^']+)'").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains("At Positions", named);
        Assert.Empty(named.Where(name => !there.Contains(name)));
    }
}

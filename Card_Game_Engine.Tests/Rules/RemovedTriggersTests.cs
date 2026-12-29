using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Tests.Simulation;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.61: the start of a rule "Formula" (trigger 4) is gone: Condition says the same. Its number is not used again, and a
/// game that has it gets the answer any unknown start of a rule gets.
/// </summary>
public class RemovedTriggersTests
{
    private const int Formula = 4, NeverMade = 99;

    private static string Game(int trigger) => $$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}],
          "variables": [{"id": 1, "name": "Phase", "type": 0, "scope": 0, "initialValue": "0"}],
          "startingDeck": [{"value": 2, "suit": 1}, {"value": 3, "suit": 1}],
          "rules": [
            {"triggers": [{"id": 0, "parameters": []}], "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []},
            {"description": "One more", "triggers": [{"id": {{trigger}}, "parameters": [{"id": 13, "value": "cards(0) > 0"}]}],
             "actions": [{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 2, "value": "1"}]}], "rules": []}]
        }
        """;

    [Fact]
    public void The_numbers_of_removed_triggers_are_not_used_again() =>
        Assert.DoesNotContain(EngineRegistry.Catalog.Triggers, t => t.Id is 3 or Formula or 5 or 6);

    [Fact]
    public void A_game_that_has_it_gets_the_answer_of_any_unknown_trigger()
    {
        static List<string> Said(int trigger) => Checks(Game(trigger));
        Assert.Contains(Said(Formula), m => m.StartsWith("Error") && m.Contains("unknown trigger 4."));
        Assert.Equal(Said(NeverMade), Said(Formula).Select(m => m.Replace("trigger 4", "trigger 99")));
    }

    [Fact]
    public void Its_rule_never_starts_and_the_others_do()
    {
        var game = new TestGame(Game(Formula));
        game.Room.RuleService.FireTriggerIfFound(0);
        Assert.Equal("1", game.Shown("Phase"));
        Assert.Empty(game.Room.Grid[1].Cards);
    }

    [Fact]
    public void In_code_it_is_no_word_any_more()
    {
        // (a word that is no trigger is read as a condition, and the checker says that it can't be worked out)
        static List<string> Said(string word)
        {
            var read = CodeReader.Read(Regex.Replace(CodeWriter.Write(Game(8)), @"@when\((?!game_starts)(.+)\)", $"@when({word}($1))"));
            Assert.True(read.Ok, string.Join("\n", read.Problems));
            Assert.Contains(word, read.Game.ToJsonString());
            return Checks(read.Game.ToJsonString()).Select(m => m.Replace(word, "WORD")).ToList();
        }

        Assert.Contains(Said("formula_trigger"), m => m.StartsWith("Error") && m.Contains("WORD"));
        Assert.Equal(Said("no_such_trigger"), Said("formula_trigger"));
    }

    [Fact]
    public void Nothing_an_AI_or_a_maker_reads_speaks_of_it()
    {
        var texts = Guides().Append(("the catalog the AI gets", CatalogMarkdown.Build())).Append(("the code reference", CodeReference.Text)).ToList();
        Assert.True(texts.Count > 5);
        foreach (var (name, text) in texts)
        foreach (var words in new[] { "formula_trigger", "formula trigger", "### Formula (", "key: formula,", "{root.", "{$" })
            Assert.False(text.Contains(words, StringComparison.OrdinalIgnoreCase), $"{name} says \"{words}\"");
    }

    [Fact]
    public void No_Library_game_has_a_trigger_that_is_not_there()
    {
        var known = EngineRegistry.Catalog.Triggers.Select(t => t.Id).ToHashSet();
        var games = Directory.GetFiles(LibraryGamesTests.Folder(), "*.json").ToDictionary(f => Path.GetFileName(f), f => TriggerIds(JsonNode.Parse(File.ReadAllText(f))).ToList());
        Assert.True(games.Values.Sum(ids => ids.Count) > 100);
        Assert.Empty(games.SelectMany(g => g.Value.Where(id => id >= 0 && !known.Contains(id)).Select(id => $"{g.Key}: {id}")));
    }

    private static List<string> Checks(string game) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(game,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!).Select(c => $"{c.Severity}: {c.Message}").ToList();

    private static IEnumerable<int> TriggerIds(JsonNode? node) => node switch
    {
        JsonObject o => (o["triggers"] as JsonArray ?? new()).OfType<JsonObject>().Select(t => t["id"]).OfType<JsonValue>().Select(id => id.GetValue<int>())
            .Concat(o.SelectMany(p => TriggerIds(p.Value))),
        JsonArray a => a.SelectMany(TriggerIds),
        _ => Array.Empty<int>(),
    };

    private static IEnumerable<(string Name, string Text)> Guides() =>
        Directory.GetFiles(Path.GetDirectoryName(LibraryGamesTests.Folder().TrimEnd('/', '\\'))!, "*.md", SearchOption.AllDirectories)
            .Select(file => (Path.GetFileName(file), File.ReadAllText(file)));
}

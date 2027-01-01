using System.Text.Json;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Tests.Rules;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.63: the options a step or trigger brings when it is picked in the builder (Required and ComesWith) or when a choice is made
/// in it (NeedsWith), and what the checker says while they are still empty: what it says when they are missing, once.
/// </summary>
public class NeededOptionsTests
{
    private static readonly List<ElementDefinition> Elements =
        EngineRegistry.Catalog.Actions.Cast<ElementDefinition>().Concat(EngineRegistry.Catalog.Triggers).ToList();

    private static List<string> Check(string triggers, string actions) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>($$"""
            {"width": 3, "height": 1, "modules": ["variables"],
             "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
             "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 0, "initialValue": "0"},
                           {"id": 2, "name": "Frozen", "type": 0, "scope": 3, "initialValue": "0"},
                           {"id": 3, "name": "Order", "type": 4, "scope": 0, "initialValue": ""},
                           {"id": 4, "name": "Chosen", "type": 5, "scope": 0, "initialValue": ""}],
             "timers": [{"id": 1, "name": "Clock", "time": "30"}],
             "rules": [{"description": "Mine", "triggers": [{{triggers}}], "actions": [{{actions}}]}]}
            """, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!).Select(c => c.Message).ToList();

    private static string Part(int id, params (int Id, string Value)[] settings) =>
        $$"""{"id": {{id}}, "parameters": [{{string.Join(", ", settings.Select(s => $$"""{"id": {{s.Id}}, "value": "{{s.Value}}"}"""))}}]}""";

    private static List<string> CheckOne(ElementDefinition element, params (int, string)[] settings) => element is TriggerDefinition
        ? Check(Part(element.Id, settings), Part(6, (12, "1"), (9, "5")))
        : Check(Part(0), Part(element.Id, settings));

    [Fact]
    public void The_groups_name_options_it_has_each_once()
    {
        Assert.All(Elements, element =>
        {
            var ids = element.Required.Concat(element.ComesWith).SelectMany(group => group).ToList();
            Assert.Equal(ids.Distinct(), ids);
            Assert.All(ids, id => Assert.Contains(element.Parameters, p => p.Id == id));
            Assert.All(element.ComesWith, Assert.NotEmpty);
            Assert.All(element.NeedsWith, needed =>
            {
                Assert.NotEmpty(needed.OneOf);
                Assert.All(needed.OneOf, id =>
                {
                    Assert.Contains(element.Parameters, p => p.Id == id);
                    Assert.DoesNotContain(id, ids);
                });
                // The choice is one it has: these words of its list, or a variable the option applies to
                var choice = element.Parameters.Single(p => p.Id == needed.Choice);
                Assert.True(needed.With == null || needed.Unless == null);
                if ((needed.With ?? needed.Unless) is { } choices)
                    Assert.All(choices, one => Assert.True(choice.Options.Any(o => $"{o.Value}" == one) ||
                                                           Card_Game_Engine.Engine.Effects.EffectCatalog.IsWord(choice.Picker, one), $"{element.Display}: {one}"));
                else
                {
                    Assert.Equal(OptionSources.Variables, choice.OptionSource);
                    Assert.All(needed.OneOf, id => Assert.True(element.Parameters.Single(p => p.Id == id) is { AppliesToScopes: not null } or { AppliesToTypes: not null }));
                }
            });
        });
    }

    /// <summary>A step that changes card variables says whose value changes; the catalog must not forget it for one that comes later.</summary>
    [Fact]
    public void Whatever_changes_a_card_variable_brings_On_Cards() => Assert.All(
        Elements.Where(e => e.Parameters.Any(p => p.Key == "atPositions" && p.AppliesToScopes != null)),
        e => Assert.Contains(e.NeedsWith, n => n.OneOf.SequenceEqual(new[] { e.Parameters.Single(p => p.Key == "atPositions").Id })));

    /// <summary>A step added later is told here: its sentence can't be read without a setting that nobody would bring.</summary>
    [Fact]
    public void What_its_sentence_always_says_comes_with_it_or_has_a_default()
    {
        foreach (var element in Elements.Where(e => e.Sentence != null))
        {
            var always = element.Sentence!;
            while (Regex.Replace(always, @"\[[^\[\]]*\]", "") is var shorter && shorter != always) always = shorter;
            var brings = element.Required.Concat(element.ComesWith).Concat(element.NeedsWith.Select(n => n.OneOf)).SelectMany(group => group).ToHashSet();
            foreach (Match key in Regex.Matches(always, @"\{(\w+)\}"))
            {
                var option = element.Fields.Single(p => p.Key == key.Groups[1].Value); // (v0.63: {visibleTo}, several settings in one)
                // (End Game says who won by itself: a message is an extra)
                Assert.True(option.Default != null || brings.Contains(option.Id) || (element.Key, option.Key) == ("endGame", "text"),
                    $"{element.Display}: {option.Display}");
            }
        }
    }

    [Fact]
    public void An_empty_option_is_told_like_a_missing_one_and_once()
    {
        foreach (var element in Elements)
        {
            var empty = element.Required.Concat(element.ComesWith).Select(group => (group[0], "")).ToArray();
            var told = CheckOne(element, empty);
            Assert.Equal(CheckOne(element), told);
            Assert.Equal(told.Distinct(), told);
            Assert.All(element.Required, group => Assert.Single(told, m =>
                m.Contains($"{element.Display} needs ") && m.Contains($"\"{element.Parameters.Single(p => p.Id == group[0]).Display}\"")));
        }
    }

    [Fact]
    public void A_trigger_says_one_thing_at_a_time_until_it_can_fire()
    {
        List<string> Told(int trigger, params (int, string)[] settings) =>
            Check(Part(trigger, settings), Part(6, (12, "1"), (9, "5"))).Where(m => m.Contains("Variable trigger") || m.Contains("Deck Card Count")).ToList();

        Assert.Equal(new[] { "Rule 1 (Mine): the Variable trigger has no variable, so it never fires. Pick the one it watches." }, Told(7, (19, ""), (7, "")));
        Assert.Contains("the Variable trigger on Score has no comparison", Assert.Single(Told(7, (19, "1"), (7, ""))));
        Assert.Empty(Told(7, (19, "1"), (7, "3")));
        Assert.Empty(Told(7, (19, "1"), (7, ""), (11, "2"))); // Whenever It Changes takes none

        Assert.Contains("Deck Card Count needs \"Positions\"", Assert.Single(Told(2, (3, ""), (7, ""))));
        Assert.Contains("Deck Card Count has no comparison, so it never fires", Assert.Single(Told(2, (3, "0"), (7, ""))));
        Assert.Empty(Told(2, (3, "0"), (7, "0"), (11, "0")));
    }

    public static TheoryData<string, int, (int, string)[], int, string?> Choices() => new()
    {
        // Change List: Items to remove or add, nothing more for the others
        { "action", (int)ActionEnum.ChangePlayerList, new[] { (12, "3"), (15, "1") }, 16, "Rule 1 (Mine): Change List with \"Remove\" needs \"Items (remove/add)\", so nothing changes." },
        { "action", (int)ActionEnum.ChangePlayerList, new[] { (12, "3"), (15, "2") }, 16, "with \"Add at the end\" needs \"Items (remove/add)\"" },
        { "action", (int)ActionEnum.ChangePlayerList, new[] { (12, "3"), (15, "6") }, 16, "with \"Add at the start\" needs \"Items (remove/add)\"" },
        { "action", (int)ActionEnum.ChangePlayerList, new[] { (12, "3"), (15, "4") }, 16, null },
        { "action", (int)ActionEnum.ChangeTimer, new[] { (70, "1"), (71, "add") }, 20, "Change Timer with \"Add time to\" needs \"Seconds\", so it can't run." },
        { "action", (int)ActionEnum.ChangeTimer, new[] { (70, "1"), (71, "stop") }, 20, null },
        // Set Variable, Add To Variable: whose value changes
        { "action", (int)ActionEnum.SetVariable, new[] { (12, "2"), (9, "5") }, 5, "say on which cards in \"On Cards" },
        { "action", (int)ActionEnum.ChangeVariable, new[] { (12, "2") }, 5, "say on which cards in \"On Cards" },
        { "action", (int)ActionEnum.SetVariable, new[] { (12, "1"), (9, "5") }, 5, null },
        // The Variable trigger: a comparison, but not to see every change
        { "trigger", (int)TriggerEnum.Variable, new[] { (19, "1"), (11, "0") }, 7, "has no comparison" },
        { "trigger", (int)TriggerEnum.Variable, new[] { (19, "1"), (11, "2") }, 7, null },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public void What_a_choice_needs_is_told_once_while_it_is_missing_or_empty(string kind, int id, (int, string)[] settings, int option, string? says)
    {
        var element = Elements.Single(e => e.Id == id && e is TriggerDefinition == (kind == "trigger"));
        var missing = CheckOne(element, settings);
        Assert.Equal(missing, CheckOne(element, settings.Append((option, "")).ToArray()));
        Assert.Equal(missing.Distinct(), missing);
        if (says != null) Assert.Single(missing, m => m.Contains(says));
        Assert.Equal(says != null, element.NeedsWith.Any(n => n.OneOf.Contains(option) &&
            (n.With == null && n.Unless == null ? settings.Any(s => s == (n.Choice, "2")) : n.Needs(settings.FirstOrDefault(s => s.Item1 == n.Choice).Item2))));
        if (says == null) Assert.DoesNotContain(missing, m => m.Contains(element.Parameters.Single(p => p.Id == option).Display));
    }

    /// <summary>One added later is told here: what its choice needs has to be said while it is empty, by the shared check or one of its own.</summary>
    [Fact]
    public void Every_option_a_choice_needs_is_told_while_it_is_empty()
    {
        // What the other options hold, so that only the needed one is missing
        var filled = new Dictionary<string, string> { ["variables"] = "1", ["timers"] = "1" };
        foreach (var element in Elements)
        foreach (var needed in element.NeedsWith)
        {
            var choice = element.Parameters.Single(p => p.Id == needed.Choice);
            var option = element.Parameters.Single(p => p.Id == needed.OneOf[0]);
            foreach (var chosen in needed.With ?? new List<string> { needed.Unless != null ? choice.Default ?? "pulse" : option.AppliesToScopes != null ? "2" : "4" })
            {
                var settings = element.Required.Concat(element.ComesWith).Select(group => group[0])
                    .Concat(element.NeedsWith.Where(n => n != needed && (n.With != null || n.Unless != null) && n.Needs(chosen)).Select(n => n.OneOf[0]))
                    .Where(p => p != needed.Choice).Distinct()
                    .Select(p => (p, element.Key == "changePlayerList" && p == 12 ? "3" : filled.GetValueOrDefault(element.Parameters.Single(d => d.Id == p).OptionSource ?? "", "0")))
                    .Append((needed.Choice, chosen)).ToArray();
                var missing = CheckOne(element, settings);
                Assert.Equal(missing, CheckOne(element, settings.Append((option.Id, "")).ToArray()));
                var given = CheckOne(element, settings.Append((option.Id, "0")).ToArray());
                Assert.True(missing.Except(given).Any(), $"{element.Display} with {chosen}: nobody says that {option.Display} is missing. It says: {string.Join(" | ", missing)}");
            }
        }
    }
}

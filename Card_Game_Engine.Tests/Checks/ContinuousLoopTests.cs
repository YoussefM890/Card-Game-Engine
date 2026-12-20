using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.53 (Frontline rule 2): a Continuous trigger the rule's steps can't make false is said, but the steps behind an inner
/// rule waiting for an event the rule can't cause (a card move when nothing moves cards, a button) are not counted.
/// </summary>
public class ContinuousLoopTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static List<GameCheck> Check(params string[] items) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "Red"}, {"id": -2, "role": "Blue"}],
          "variables": [{"id": 2, "name": "Phase", "type": 0, "scope": 0, "initialValue": "1"},
                        {"id": 4, "name": "Total", "type": 0, "scope": 0, "initialValue": "0"}],
          "manualTriggers": [{"id": -9, "name": "Go", "visibleTo": [-1, -2]}],
          "rules": [{"description": "Place", "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "2"}, {"id": 5, "value": "1"}, {"id": 11, "value": "1"}]}],
                     "actions": [{{string.Join(", ", items)}}]}]
        }
        """, Json)!).Where(c => c.Message.Contains("is Continuous")).ToList();

    private static string AddTotal => """{"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}""";
    private static string Move => """{"id": 2, "parameters": [{"id": 7, "value": "0"}, {"id": 2, "value": "1"}]}""";
    private static string Inner(int trigger, string items) =>
        "{\"rule\": {\"triggers\": [{\"id\": " + trigger + ", \"parameters\": []}], \"actions\": [" + items + "]}}";

    [Fact]
    public void A_step_that_cant_make_the_trigger_false_is_said()
    {
        Assert.Single(Check(AddTotal));
        Assert.Single(Check(Inner(1, AddTotal), Move)); // a card moves, so the inner rule can run
    }

    [Fact]
    public void Steps_behind_an_event_the_rule_cant_cause_are_not_counted()
    {
        Assert.Empty(Check(Inner(1, AddTotal))); // nothing moves cards: the Add To behind it never runs from this rule
        Assert.Empty(Check(Inner(0, AddTotal))); // the game start never comes from inside a rule
        Assert.Single(Check(Inner(0, AddTotal), AddTotal)); // the open step still counts
    }
}

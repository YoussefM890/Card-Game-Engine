using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Actions;

/// <summary>v0.59: what fills each player's screen when the game ends (End Game's Ending).</summary>
public class EndingTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static string Game(string settings) => $$"""
        {
          "name": "Race", "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "End", "visibleTo": [-1]}],
          "rules": [{"description": "End", "triggers": [{"id": -1, "parameters": []}], "rules": [],
                     "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}{{settings}}]}]}]
        }
        """;

    [Theory]
    // Nobody said who won: nothing, unless the step chooses an ending
    [InlineData("", null, null, null)]
    [InlineData(""", {"id": 59, "value": "fireworks"}""", "fireworks", "fireworks", "fireworks")]
    [InlineData(""", {"id": 45, "value": "-1"}""", "confetti", "calm", "confetti")]
    [InlineData(""", {"id": 45, "value": "-1"}, {"id": 59, "value": "Fireworks"}""", "fireworks", "calm", "fireworks")]
    [InlineData(""", {"id": 45, "value": "-1"}, {"id": 59, "value": "calm"}""", "calm", "calm", "calm")]
    [InlineData(""", {"id": 45, "value": "-1"}, {"id": 59, "value": "none"}""", null, null, null)]
    [InlineData(""", {"id": 47, "value": "draw"}""", "calm", "calm", "calm")]
    [InlineData(""", {"id": 47, "value": "nobody"}, {"id": 59, "value": "confetti"}""", "calm", "calm", "calm")]
    public void The_winners_celebrate_and_the_others_see_a_calm_light(string settings, string? north, string? south, string? watcher)
    {
        var room = new Room("ending");
        room.AddUser(new User("one", true, "One"));
        room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(Game(settings), Json)!);
        Assert.Null(Endings.For(room, -1));
        var before = GameState.Capture(room);
        room.RuleService.ProcessActions(room.Rules[0].Actions);
        Assert.True(room.Ended);
        Assert.Equal((north, south, watcher), (Endings.For(room, -1), Endings.For(room, -2), Endings.For(room, null)));
        var after = GameState.Capture(room);
        before.Restore(room);
        Assert.Null(Endings.For(room, -1));
        after.Restore(room);
        Assert.Equal(north, Endings.For(room, -1));
    }

    [Fact]
    public void Code_says_it_both_ways_and_the_checker_tells_of_a_party_nobody_sees()
    {
        var code = CodeWriter.Write(JsonNode.Parse(Game(""", {"id": 45, "value": "me"}, {"id": 59, "value": "fireworks"}"""))!.AsObject());
        Assert.Contains("ending=fireworks", code);
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Contains("\"fireworks\"", back.Game.ToJsonString());
        Assert.Equal(code, CodeWriter.Write(back.Game));

        List<string> Told(string settings) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(Game(settings), Json)!).Select(c => c.Message).Where(m => m.Contains("ireworks") || m.Contains("rockets")).ToList();
        Assert.Empty(Told(""", {"id": 45, "value": "me"}, {"id": 59, "value": "fireworks"}"""));
        Assert.Contains(Told(""", {"id": 47, "value": "nobody"}, {"id": 59, "value": "fireworks"}"""), m => m.Contains("everybody sees the calm light"));
        Assert.NotEmpty(Told(""", {"id": 45, "value": "me"}, {"id": 59, "value": "rockets"}"""));
    }
}

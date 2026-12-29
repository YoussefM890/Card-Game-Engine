using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Chance;

/// <summary>v0.61: a small board with two seats, a table of spots and a few cards, for the tests of random(1, 6) and .random.</summary>
public static class ChanceGame
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 6 cells: a pile of 8 cards at 0, spots 1 to 4 (a table), an empty cell 5. Buttons -1 (runs <paramref name="steps"/>) and -2.
    /// </summary>
    public static string Json(string steps = "", string functions = "", string variables = "", string rules = "", string more = "", string column = "") => $$"""
        {
          "width": 6, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions", "teams"], "allowUndo": true,
          "permissions": {"denyByDefault": true, "entries": []},
          "players": [{"id": -1, "role": "Seat 1", "teamId": 1}, {"id": -2, "role": "Seat 2", "teamId": 2}],
          "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Blue"}],
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1},
                           {"value": 5, "suit": 1}, {"value": 6, "suit": 1}, {"value": 7, "suit": 1}, {"value": 8, "suit": 1}],
          "variables": [{"id": 1, "name": "Roll", "type": 0, "scope": 0, "initialValue": "0"},
                        {"id": 2, "name": "Luck", "type": 0, "scope": 1, "initialValue": "0"},
                        {"id": 3, "name": "Who", "type": 3, "scope": 0},
                        {"id": 4, "name": "Many", "type": 4, "scope": 0},
                        {"id": 5, "name": "Spot", "type": 6, "scope": 0},
                        {"id": 6, "name": "Kept", "type": 5, "scope": 0},
                        {"id": 7, "name": "Colour", "type": 2, "scope": 0, "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}, {"id": 3, "name": "Green"}]},
                        {"id": 8, "name": "Strength", "type": 0, "scope": 3, "initialValue": "1"},
                        {"id": 9, "name": "Flag", "type": 1, "scope": 0, "initialValue": "false"}{{Comma(variables)}}],
          "tables": [{"id": 1, "name": "Spots", "columns": [{"name": "Cell", "type": "cell"}, {"name": "Line", "type": "number"}{{Comma(column)}}],
                      "rows": [{"id": 1, "Cell": 1, "Line": 1}, {"id": 2, "Cell": 2, "Line": 1}, {"id": 3, "Cell": 3, "Line": 2}, {"id": 4, "Cell": 4, "Line": 2}]}],
          "functions": [{{functions}}],
          "manualTriggers": [{"id": -1, "name": "Go", "visibleTo": [-1, -2]}, {"id": -2, "name": "Other", "visibleTo": [-1, -2]}],
          "rules": [{"description": "Go", "triggers": [{"id": -1, "parameters": []}], "rules": [], "actions": [{{steps}}]}{{Comma(rules)}}]{{Comma(more)}}
        }
        """;

    private static string Comma(string more) => more.Length == 0 ? "" : ", " + more;

    /// <summary>A step: its action and its boxes by id.</summary>
    public static string Step(ActionEnum action, params (ActionParameterEnum Box, string Value)[] boxes) =>
        $$"""{"id": {{(int)action}}, "parameters": [{{string.Join(", ", boxes.Select(b => $$"""{"id": {{(int)b.Box}}, "value": {{JsonSerializer.Serialize(b.Value)}}}"""))}}]}""";

    /// <summary>Set Variable: game or player variable (its id) to a value.</summary>
    public static string Set(int variable, string value) =>
        Step(ActionEnum.SetVariable, (ActionParameterEnum.Variable, variable.ToString()), (ActionParameterEnum.Value, value));

    public static TestGame Started(string json, int? seed = 1)
    {
        var game = new TestGame(json);
        if (seed is { } s) game.Room.Random = new Random(s);
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return game;
    }

    /// <summary>Seat 1 presses "Go" (a bot's seat acts without a person in the room).</summary>
    public static void Press(this TestGame game, int button = -1, int seat = -1)
    {
        if (game.Room.GetBot(seat) == null) game.Room.Bots.Add(new BotSeat(seat));
        game.Room.RuleService.FireTriggerIfFound(button, BotSeat.UserIdFor(seat));
    }

    public static string Problems(this TestGame game) => string.Join("\n", game.Room.PendingProblems);

    /// <summary>What the checker says, the errors and warnings about chance only.</summary>
    public static List<string> Checks(string json) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, Web)!)
        .Where(c => c.Severity is CheckSeverityEnum.Error or CheckSeverityEnum.Warning).Select(c => $"{c.Severity}: {c.Message}")
        .Where(m => m.Contains("random") || m.Contains("roll(") || m.Contains("starting")).ToList();
}

/// <summary>A source of chance that counts how often it is asked and gives what it is told to (else what a seed gives).</summary>
public sealed class CountedRandom(params double[] first) : Random(5)
{
    private int _next;

    public int Asked { get; private set; }

    public override double NextDouble()
    {
        Asked++;
        return _next < first.Length ? first[_next++] : base.NextDouble();
    }
}

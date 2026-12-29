using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using static Card_Game_Engine.Tests.Chance.ChanceGame;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Chance;

/// <summary>
/// v0.61: where a formula is worked out again and again, chance is refused: the checker says it before (and what to do instead),
/// a game that is played all the same doesn't crash, the host is told, and the list as you type doesn't offer it there.
/// </summary>
public class ChanceRefusedTests
{
    private const string Roll = "{\"name\": \"roll\", \"inputs\": [], \"formula\": \"random(1, 6)\"}";
    private const string Yes = "random(1, 6) >= 1";

    /// <summary>A formula written where it is worked out again and again, by the place's name.</summary>
    private static string With(string place, string yes)
    {
        var game = JsonNode.Parse(Json(Set(1, "1"), functions: Roll))!.AsObject();
        JsonObject Of(string json) => JsonNode.Parse(json)!.AsObject();
        var button = game["manualTriggers"]![0]!.AsObject();
        var rule = game["rules"]![0]!.AsObject();
        var variables = game["variables"]!.AsArray();
        JsonObject Condition() => Of($$"""{"id": 8, "parameters": [{"id": 13, "value": {{JsonSerializer.Serialize(yes)}}}, {"id": 11, "value": "1"}]}""");
        switch (place)
        {
            case "available when": button["availableWhen"] = yes; break;
            case "shown when": button["shownWhen"] = yes; break;
            case "ready when" or "which card may be picked":
                game["manualTriggers"]![0] = Of($$"""{"id": -1, "name": "Go", "visibleTo": [-1, -2], "picks": [{"from": [0], "min": 1, "max": 1}]}""");
                if (place == "ready when") game["manualTriggers"]![0]!["readyWhen"] = yes;
                else game["manualTriggers"]![0]!["picks"]![0]!["which"] = yes;
                break;
            case "what starts a rule": game["rules"]!.AsArray().Add(Of("""{"description": "Watch", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "?"}]}], "rules": [], "actions": []}""")); game["rules"]![1]!["triggers"]![0]!["parameters"]![0]!["value"] = yes; break;
            case "a rule's condition": rule["actions"]!.AsArray().Add(Of($$"""{"rule": {"triggers": [{{Condition().ToJsonString()}}], "actions": [{{Set(1, "2")}}]} }""")); break;
            case "for each row where": rule["actions"]!.AsArray().Add(Of($$"""{"each": "Spots", "where": {{JsonSerializer.Serialize(yes)}}, "actions": [{{Set(1, "2")}}]}""")); break;
            case "a move permission": game["permissions"]!["entries"]!.AsArray().Add(Of($$"""{"id": 1, "effect": 0, "playerIds": [-1], "cells": [0], "when": {{JsonSerializer.Serialize(yes)}}}""")); break;
            case "what a card shows": game["cardShows"] = JsonNode.Parse($$"""[{"id": 1, "value": "Strength", "when": {{JsonSerializer.Serialize(yes)}}, "at": "top-left"}]"""); break;
            case "a cell shown while": game["grid"] = Of($$"""{"5": {"id": 5, "shownWhen": {{JsonSerializer.Serialize(yes)}} } }"""); break;
            case "what counts for bots": game["botGoal"] = JsonNode.Parse("""["me.Luck + random(1, 6)"]"""); break;
            case "a table's formula column":
                game["tables"]![0]!["columns"]!.AsArray().Add(Of($$"""{"name": "Good", "type": "yesno", "formula": {{JsonSerializer.Serialize(yes)}}}""")); break;
            case "a card's own value": variables[7]!["initialValue"] = "random(1, 6)"; break;
            case "a card's own value (exception)": variables[7]!["exceptions"] = JsonNode.Parse($$"""[{"when": {{JsonSerializer.Serialize(yes)}}, "value": "2"}]"""); break;
            case "a test of the game": game["tests"] = JsonNode.Parse($$"""[{"id": 1, "name": "Lucky", "kind": 0, "formula": {{JsonSerializer.Serialize(yes)}}}]"""); break;
            default: throw new ArgumentException(place);
        }

        return game.ToJsonString();
    }

    public static IEnumerable<object[]> Places() => new[]
    {
        "available when", "shown when", "ready when", "which card may be picked", "what starts a rule", "a rule's condition", "for each row where",
        "a move permission", "what a card shows", "a cell shown while", "what counts for bots", "a table's formula column", "a card's own value",
        "a card's own value (exception)",
    }.Select(p => new object[] { p });

    [Theory]
    [MemberData(nameof(Places))]
    public void Where_a_formula_is_worked_out_again_and_again_chance_is_an_error_that_says_what_to_do(string place)
    {
        var said = ChanceGame.Checks(With(place, Yes));
        Assert.True(said.Any(m => m.StartsWith("Error") && m.Contains("something else each time") && m.Contains("Set Variable")), string.Join("\n", said));
        if (place == "what counts for bots" || place.StartsWith("a card's")) return; // (a number; a card's value calls no functions of the game)

        // A function that asks chance is the same, and a list's .random too
        said = ChanceGame.Checks(With(place, "roll() > 0"));
        Assert.True(said.Any(m => m.StartsWith("Error") && m.Contains("roll()") && m.Contains("something else each time")), string.Join("\n", said));
        Assert.Contains(ChanceGame.Checks(With(place, "game.players.random = Seat_1")), m => m.StartsWith("Error") && m.Contains(".random") && m.Contains("something else each time"));
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void Played_all_the_same_it_draws_nothing_and_does_not_crash(string place)
    {
        var chance = new CountedRandom();
        var room = new Room("test") { Random = chance };
        var problems = room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(With(place, Yes), new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
        if (place.StartsWith("a card's")) Assert.Contains(problems, p => p.Contains("something else each time")); else Assert.Empty(problems);
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        room.Bots.Add(new BotSeat(-1));
        var before = chance.Asked;
        for (var i = 0; i < 2; i++)
        {
            _ = room.GetTransferGrid(BotSeat.UserIdFor(-1));
            _ = room.GetScores(-1);
            room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        }

        Assert.Equal(before, chance.Asked);
        if (place is "a rule's condition" or "for each row where") Assert.Contains("something else each time", string.Join("\n", room.PendingProblems));
    }

    [Fact]
    public void A_test_of_the_game_that_asks_chance_says_why_it_can_t()
    {
        var game = JsonSerializer.Deserialize<global::CreateGame>(With("a test of the game", Yes), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var test = Card_Game_Engine.Engine.Simulation.Simulator.Run(game, new(Games: 1, MaxMoves: 10, Seed: 1)).Tests.Single();
        Assert.False(test.Passed);
        Assert.Contains("something else each time", test.Error);
    }

    [Fact]
    public void Which_cards_in_a_step_is_refused_and_its_other_boxes_are_not()
    {
        string Move(string count, string which) => Json(Step(ActionEnum.MoveCard, (P.FromPosition, "0"), (P.ToPosition, "tables.Spots.random.Cell"), (P.CardCount, count), (P.Which, which)));
        Assert.Empty(ChanceGame.Checks(Move("random(1, 3)", "this.Rank > 1")));
        Assert.Contains(ChanceGame.Checks(Move("1", "this.Rank > random(1, 3)")), m => m.StartsWith("Error") && m.Contains("something else each time"));
    }

    // ---- the list as you type

    private static Completions Offered(string text, bool chance, params string[] locals) =>
        NameCompletion.At(JsonNode.Parse(Json(functions: Roll + ", {\"name\": \"rock\", \"inputs\": [], \"formula\": \"3\"}"))!.AsObject(), text, text.Length, null, locals, chance: chance);

    [Theory]
    [InlineData("ran", "random")]
    [InlineData("1 + ro", "roll")]
    [InlineData("game.players.ran", "random")]
    [InlineData("tables.Spots.", "random")]
    [InlineData("tables.Spots.where(c => c.Line = 1).ra", "random")]
    [InlineData("Kept: {game.Kept.ran", "random")]
    public void The_list_offers_chance_only_where_it_may_be_asked(string text, string word)
    {
        Assert.Contains(Offered(text, true).Items, i => i.Text == word);
        Assert.DoesNotContain(Offered(text, false).Items, i => i.Text == word);
    }

    [Theory]
    [InlineData("random")]
    [InlineData("game.players.rand")]
    [InlineData("random(1, 6)")]
    [InlineData("random(1, 6) > 3")]
    [InlineData("roll() = 6")]
    [InlineData("Rolled {random(1, 6)")]
    public void Typed_where_it_may_not_be_the_box_says_why(string text)
    {
        Assert.Contains("something else each time", Offered(text, false).Why);
        Assert.Null(Offered(text, true).Why);
    }

    /// <summary>In the brackets of a cell's up() and path() stand its directions, and what else may stand there: chance only where it may be asked.</summary>
    [Theory]
    [InlineData("cell(1).right(ran", "random")]
    [InlineData("cell(1).path(right, ro", "roll")]
    public void In_the_brackets_of_a_way_too(string text, string word)
    {
        Assert.Contains(Offered(text, true).Items, i => i.Text == word);
        Assert.DoesNotContain(Offered(text, false).Items, i => i.Text == word);
        Assert.Contains("something else each time", Offered(text + (word == "roll" ? "ll" : "dom"), false).Why);
        Assert.Contains(Offered("cell(1).path(ri", false).Items, i => i.Text == "right");
        Assert.Contains(Offered("cell(1).path(right).random.", true).Items, i => i.Text == "up");
    }

    [Fact]
    public void Everything_else_is_offered_as_before()
    {
        foreach (var text in new[] { "ro", "game.", "game.players.", "tables.Spots.first.", "me.Lu", "r" })
        {
            var (with, without) = (Offered(text, true).Items.Select(i => i.Text), Offered(text, false).Items.Select(i => i.Text));
            Assert.Equal(with.Where(t => t is not ("random" or "roll")), without);
        }

        // An own function with the word's name is offered as any other
        var own = JsonNode.Parse(Json(functions: """{"name": "random", "inputs": [], "formula": "4"}"""))!.AsObject();
        Assert.Contains(NameCompletion.At(own, "ran", 3).Items, i => i is { Text: "random", Note: "the game's function" });
    }

    [Fact]
    public void What_random_gives_leads_on()
    {
        Assert.Contains(Offered("game.players.random.", true).Items, i => i.Text == "Luck");
        Assert.Contains(Offered("tables.Spots.random.", true).Items, i => i.Text == "Cell");
        Assert.Contains(Offered("game.players.random(2).", true).Items, i => i.Text == "count");
        Assert.Equal("player", Offered("game.players.rando", true).Items.Single(i => i.Text == "random").Leads);
    }

    [Theory]
    [InlineData("game.players.rando")]
    [InlineData("rando(1, 6)")]
    public void Did_you_mean_random_is_asked_only_where_it_may_be(string text)
    {
        var game = JsonNode.Parse(Json())!.AsObject();
        Assert.Contains(NameGuess.Missing(game, text, "number", chance: true).Single().Close, c => c.Name == "random");
        var refused = NameGuess.Missing(game, text, "number").Single();
        Assert.DoesNotContain(refused.Close, c => c.Name == "random");
        Assert.DoesNotContain(refused.Candidates, c => c.Kind == NameKinds.Function); // (still a typo, not a new function)
    }

    // ---- the game as code

    [Theory]
    [InlineData(0, "random(1, 6)")]
    [InlineData(0, "roll() + 1")]
    [InlineData(1, "random(1, 2) = 1")]
    [InlineData(2, "list(Red, Blue).random")]
    [InlineData(3, "game.players.random")]
    [InlineData(4, "game.players.random(2)")]
    [InlineData(6, "tables.Spots.random.Cell")]
    public void A_starting_formula_comes_back_from_the_code(int type, string start)
    {
        var options = type == 2 ? """, "options": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}]""" : "";
        var json = Json(Set(1, "random(1, 6) + game.players.random.Luck"), functions: Roll,
            variables: $$"""{"id": 20, "name": "First", "type": {{type}}, "scope": 0, "initialValue": {{JsonSerializer.Serialize(start)}}{{options}}}""");
        var code = CodeWriter.Write(json);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems) + "\n" + code);
        Assert.Equal(code, CodeWriter.Write(read.Game));
        var first = read.Game["variables"]!.AsArray().First(v => (string?)v!["name"] == "First")!;
        Assert.Equal(start.Replace(" ", ""), ((string)first["initialValue"]!).Replace(" ", ""));
        Assert.Contains("random(1, 6) + game.players.random.Luck", code);
        Assert.Contains("random(1, 6) + game.players.random.Luck", read.Game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray().Select(p => p!["value"]!.ToString()));
    }
}

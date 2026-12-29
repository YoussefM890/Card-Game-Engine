using System.Text.Json.Nodes;
using System.Text.Json;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>v0.59: what a card is just now (frozen, lying sideways): a look for as long as something about the card is true.</summary>
public class CardStatesTests
{
    private const string Iced = """{"id": 1, "look": "iced", "when": "this.Frozen > 0"}""";

    // A row everyone sees (0), a hand only seat 1 sees (1), the deck (2, face down)
    private const string Game = """
        {
          "width": 3, "height": 1, "startingPosition": 2, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Frozen", "scope": 3, "type": 0, "initialValue": "0", "visibility": {"audiences": [0]}},
            {"id": 2, "name": "Used", "scope": 3, "type": 1, "initialValue": "false", "visibility": {"audiences": [0]}}
          ],
          "cardShows": [SHOWS],
          "grid": {
            "0": {"id": 0, "visibility": 2, "layout": "row"},
            "1": {"id": 1, "visibility": 4, "visibleTo": [-1], "layout": "fan"},
            "2": {"id": 2, "visibility": 3}
          },
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}, {"value": 8, "suit": 4}],
          "rules": []
        }
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static JsonObject Node(params string[] shows) => JsonNode.Parse(Game.Replace("SHOWS", string.Join(",", shows)))!.AsObject();

    private static global::CreateGame File(params string[] shows) => Node(shows).Deserialize<global::CreateGame>(Json)!;

    private static Room Table(params string[] shows)
    {
        var room = new Room("states");
        room.AddUser(new User("watcher", true, "Watcher"));
        room.LoadGame(File(shows));
        room.Bots.Add(new BotSeat(-1));
        Move(room, 0, 2);
        Move(room, 1, 1);
        room.Table.Sent();
        return room;
    }

    private static void Do(Room room, ActionEnum action, params (ActionParameterEnum Id, string Value)[] parameters)
    {
        var made = new Action { Id = (int)action };
        made.Parameters.AddRange(parameters.Select(p => new Parameter { Id = (int)p.Id, Value = p.Value }));
        room.RuleService.ProcessActions(new() { made });
    }

    private static void Move(Room room, int to, int count) =>
        Do(room, ActionEnum.MoveCard, (ActionParameterEnum.FromPosition, "2"), (ActionParameterEnum.ToPosition, $"{to}"), (ActionParameterEnum.CardCount, $"{count}"));

    /// <summary>A variable of the cards in the row and in the hand.</summary>
    private static void Set(Room room, int variable, string value) =>
        Do(room, ActionEnum.SetVariable, (ActionParameterEnum.Variable, $"{variable}"), (ActionParameterEnum.AtPositions, "0, 1"), (ActionParameterEnum.Value, value));

    /// <summary>What the first card of the row shows, by id.</summary>
    private static List<int> Row(Room room) => room.GetTransferGrid("watcher")[0].Cards![0].Shows?.Select(s => s.Id).ToList() ?? new();

    [Theory]
    [InlineData("this.Frozen > 0", null)]
    [InlineData("cold(this)", "cold")] // (through one of the game's own functions too)
    [InlineData("cold(this)", "cold", true)] // (and through what the function works out before its answer: v0.61)
    public void A_state_that_would_tell_a_hidden_value_is_left_out_and_the_checker_says_so(string when, string? function, bool before = false)
    {
        var node = Node($$"""{"id": 1, "look": "iced", "when": "{{when}}"}""");
        if (function != null) node["functions"] = JsonNode.Parse($$"""[{"name": "{{function}}", "inputs": [{"name": "c", "type": "card"}], "formula": "c.Frozen > 0"}]""");
        if (before) (node["functions"]![0]!["with"], node["functions"]![0]!["formula"]) = (JsonNode.Parse("""[{"name": "ice", "formula": "c.Frozen"}]"""), "ice > 0");
        Assert.DoesNotContain(GameChecker.Check(node.Deserialize<global::CreateGame>(Json)!), c => c.Message.Contains("may not see"));
        node["variables"]![0]!["visibility"] = JsonNode.Parse("""{"audiences": []}""");
        Assert.Contains(GameChecker.Check(node.Deserialize<global::CreateGame>(Json)!), c => c.Message.Contains("players may not see Frozen, so the cards don't show this state"));
        var room = new Room("states");
        room.LoadGame(node.Deserialize<global::CreateGame>(Json)!);
        Assert.Empty(room.CardShows!.Shows);
    }

    [Fact]
    public void A_state_is_there_while_it_is_so()
    {
        var room = Table(Iced, """{"id": 2, "look": "sideways", "value": "this.Used"}""");
        Assert.Empty(Row(room));
        Set(room, 1, "2");
        Assert.Equal(new[] { 1 }, Row(room));
        Assert.Equal(new ShownValue(1, null, "Yes", null, null), room.GetTransferGrid("watcher")[0].Cards![0].Shows!.Single());
        Set(room, 2, "true");
        Assert.Equal(new[] { 1, 2 }, Row(room));
        Set(room, 1, "0");
        Assert.Equal(new[] { 2 }, Row(room));
    }

    [Fact]
    public void Its_coming_and_going_has_its_time_and_only_who_sees_the_face_is_told()
    {
        var room = Table(Iced);
        Set(room, 1, "2");
        Assert.Equal(CardShow.StateMs, room.GetTransferSteps("watcher").Single().Values);
        Assert.Null(room.GetTransferGrid("watcher")[1].Cards![0].Shows);
        room.Table.Sent();
        Set(room, 1, "2"); // it stays frozen: nothing to see
        Assert.All(room.GetTransferSteps("watcher"), step => Assert.Equal(0, step.Values));
        room.Table.Sent();
        Set(room, 1, "0");
        Assert.Equal(CardShow.StateMs, room.GetTransferSteps("watcher").Single().Values);
    }

    [Fact]
    public void States_take_no_place_of_a_value()
    {
        var values = Enumerable.Range(1, 5).Select(i => $$"""{"id": {{i}}, "value": "this.Frozen + {{i}}", "look": "number", "x": {{i}}}""");
        var states = Enumerable.Range(6, 7).Select(i => $$"""{"id": {{i}}, "look": "asleep", "when": "this.Frozen >= 0"}""");
        var all = values.Concat(states).ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4, 6, 7, 8, 9, 10, 11 }, Row(Table(all)));
        var told = GameChecker.Check(File(all)).Where(c => c.Message.Contains("so this one is left out")).Select(c => c.At);
        Assert.Equal(new[] { "/cardShows/4", "/cardShows/11" }, told);
    }

    [Fact]
    public void The_checker_asks_while_what_is_true()
    {
        List<string> Told(string show) => GameChecker.Check(File(show)).Where(c => c.Message.StartsWith("On the card")).Select(c => $"{c.At} {c.Message}").ToList();
        Assert.Empty(Told(Iced));
        Assert.Contains(Told("""{"id": 1, "look": "iced"}"""), m => m.StartsWith("/cardShows/0/when") && m.Contains("(Frozen)") && m.Contains("this.Frozen > 0"));
        Assert.Contains(Told("""{"id": 1, "look": "iced", "value": "this.Frozen", "when": "not normal"}"""), m => m.Contains("a state has no normal"));
        Assert.Contains(Told("""{"id": 1, "look": "iced", "when": "this.Frosen > 0"}"""), m => m.Contains("Frosen"));
    }

    [Fact]
    public void In_code_it_says_only_when()
    {
        var file = Node(Iced, """{"id": 2, "look": "sideways", "value": "this.Used"}""", """{"id": 3, "name": "On the run", "look": "burning", "when": "this.Rank > 5"}""");
        var code = CodeWriter.Write(file);
        Assert.Equal(new[] { "on_card(look=iced, when=this.Frozen > 0)", "on_card(this.Used, look=sideways)", "on_card(name=\"On the run\", look=burning, when=this.Rank > 5)" },
            code.Split('\n').Where(l => l.StartsWith("on_card(")));
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal(code, CodeWriter.Write(back.Game));
        // an answer changes the state with the same look, and takes one off by it
        var changed = CodeChanges.Apply(file, "on_card(look=iced, when=this.Frozen > 1)");
        Assert.Empty(changed.Problems);
        Assert.Equal(new[] { "this.Frozen > 1", null, "this.Rank > 5" }, changed.File!.Deserialize<global::CreateGame>(Json)!.CardShows!.Select(s => s.When));
        var without = CodeChanges.Apply(file, "remove(on_card(look=iced))");
        Assert.Empty(without.Problems);
        Assert.Equal(new[] { 2, 3 }, without.File!.Deserialize<global::CreateGame>(Json)!.CardShows!.Select(s => s.Id));
    }
}

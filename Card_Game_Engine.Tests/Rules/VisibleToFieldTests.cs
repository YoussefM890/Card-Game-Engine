using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Tests.Simulation;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.63: "Visible to" of Change Visibility and Move Cards is one field: a choice, or players and teams, or a formula. The game
/// file keeps its three settings (4, 11, 17); sentences, the code form and the checks know the one field.
/// </summary>
public class VisibleToFieldTests
{
    private const int ChangeVisibility = 14, MoveCards = 2;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Four seats in two teams; the step is done by a button, or as the game starts.</summary>
    private static string Game(int step, string settings, string trigger = "-1", string more = "") => """
        {
          "width": 2, "height": 1, "startingPosition": 0, "modules": ["variables", "teams"],
          "players": [{"id": -1, "role": "North", "teamId": 1}, {"id": -2, "role": "East", "teamId": 2}, {"id": -3, "role": "South", "teamId": 1}, {"id": -4, "role": "West", "teamId": 2}],
          "teams": [{"id": 1, "name": "NS"}, {"id": 2, "name": "EW"}],
          "grid": {"1": {"visibility": 4, "visibleTo": [-4]}},
          "variables": [{"id": 1, "name": "Who", "type": 3, "scope": 0, "initialValue": "East"},
                        {"id": 2, "name": "Nobody_yet", "type": 3, "scope": 0, "initialValue": ""}],
          "startingDeck": [{"value": 5, "suit": 1}],
          "manualTriggers": [{"id": -1, "name": "Go", "visibleTo": [-1, -2, -3, -4]}],
          "rules": [{"triggers": [{"id": TRIGGER, "parameters": []}], "actions": [{"id": STEP, "parameters": [CELLS SETTINGS]} MORE]}]
        }
        """.Replace("TRIGGER", trigger).Replace("STEP", step.ToString()).Replace("SETTINGS", settings).Replace("MORE", more)
        .Replace("CELLS", step == MoveCards ? """{"id": 1, "value": "0"}, {"id": 2, "value": "1"}""" : """{"id": 5, "value": "0"}""");

    private static string Set(params (int Id, string Value)[] settings) =>
        string.Concat(settings.Select(s => $$""", {"id": {{s.Id}}, "value": "{{s.Value}}"}"""));

    private static string Sentence(int step, string settings)
    {
        var json = Game(step, settings);
        var action = JsonNode.Parse(json)!["rules"]![0]!["actions"]![0].Deserialize<Action>(Json)!;
        return Sentences.Describe(action, new TestGame(json).Room);
    }

    [Theory]
    [InlineData("", "visible to all players")]
    [InlineData("4=2", "visible to all players")]
    [InlineData("4=3", "visible to no players")]
    [InlineData("4=1", "visible as the cell says")]
    [InlineData("4=4", "visible to the player who did it")]
    [InlineData("4=5", "visible to their team")]
    [InlineData("11=-2", "visible to East")]
    [InlineData("11=-2;17=1", "visible to East, NS")]
    [InlineData("4=3;17=1", "visible to NS")]
    public void A_sentence_says_the_field_once(string settings, string words)
    {
        var sentence = Sentence(ChangeVisibility, Settings(settings));
        Assert.EndsWith(": " + words, sentence);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(sentence, "visible").Count);
    }

    [Fact]
    public void Move_Cards_says_it_only_when_it_is_set()
    {
        Assert.DoesNotContain("visible", Sentence(MoveCards, ""));
        Assert.EndsWith(", visible to no players", Sentence(MoveCards, Set((4, "3"))));
        Assert.EndsWith(", visible to East, NS", Sentence(MoveCards, Set((11, "-2"), (17, "1"))));
    }

    [Fact]
    public void Swap_Cards_has_the_same_words_for_its_choice()
    {
        var json = Game(ChangeVisibility, "").Replace("\"id\": 14", "\"id\": 17")
            .Replace("""{"id": 5, "value": "0"}""", """{"id": 34, "value": "0"}, {"id": 35, "value": "1"}, {"id": 4, "value": "0"}""");
        var action = JsonNode.Parse(json)!["rules"]![0]!["actions"]![0].Deserialize<Action>(Json)!;
        Assert.EndsWith(", visible as before", Sentences.Describe(action, new TestGame(json).Room));
        Assert.Contains("visible_to=as_before)", CodeWriter.Write(json));
    }

    private static string Settings(string written) =>
        Set(written.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => (int.Parse(s.Split('=')[0]), s.Split('=')[1])).ToArray());

    // ---------------------------------------------------------------- the code form: one argument

    [Theory]
    [InlineData("4=3", "nobody")]
    [InlineData("4=1", "as_the_cell_says")]
    [InlineData("4=4", "who_did_it")]
    [InlineData("4=5", "their_team")]
    [InlineData("11=-2", "East")]
    [InlineData("11=-2,-3", "[East, South]")]
    [InlineData("17=1", "NS")]
    [InlineData("11=-2;17=1", "[East, NS]")]
    [InlineData("11=game.Who", "game.Who")]
    [InlineData("11=game.Who;17=2", "[game.Who, EW]")]
    public void The_code_form_has_one_argument_and_gives_the_same_settings_back(string settings, string word)
    {
        foreach (var step in new[] { ChangeVisibility, MoveCards })
        {
            var json = Game(step, Settings(settings));
            var code = CodeWriter.Write(json);
            if (step == MoveCards && settings == "4=1")
            {
                Assert.DoesNotContain("visible_to=", CodeOfStep(code)); // (its default)
                continue;
            }

            Assert.Contains($", visible_to={word})", CodeOfStep(code));
            var read = CodeReader.Read(code);
            Assert.True(read.Ok, string.Join("\n", read.Problems));
            Assert.Equal(SettingsIn(JsonNode.Parse(json)!), SettingsIn(read.Game));
        }
    }

    private static string CodeOfStep(string code) => code.Split('\n').Single(l => l.Contains("change_visibility(") || l.Contains("move_cards(")).Trim();

    private static List<(int, string)> SettingsIn(JsonNode game) => game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray()
        .Select(p => ((int)p!["id"]!, string.Concat(((string)p["value"]!).Where(c => c != ' ')))).Where(p => p.Item1 is 4 or 11 or 17).OrderBy(p => p.Item1).ToList();

    [Theory]
    [InlineData("visible_to=[everyone, East]", "everyone stands alone: visible_to=everyone")]
    [InlineData("visible_to=[nobody]", "nobody stands alone")]
    [InlineData("visible_to=[]", "names nobody")]
    [InlineData("visible_to=hidden", "hidden is not a choice of visible_to: everyone, nobody")]
    [InlineData("visibility=hidden", "has no setting visibility")]
    [InlineData("visible_to_teams=[NS]", "has no setting visible_to_teams")]
    [InlineData("visible_to=nobody, visible_to=East", "twice")]
    public void Anything_else_is_told_with_what_to_write(string written, string told)
    {
        var code = CodeWriter.Write(Game(ChangeVisibility, Set((4, "3")))).Replace("visible_to=nobody", written);
        var read = CodeReader.Read(code);
        Assert.False(read.Ok);
        Assert.Contains(read.Problems, p => p.Message.Contains(told));
    }

    /// <summary>A player called like a choice stands in brackets, so that the choice is never meant by mistake.</summary>
    [Fact]
    public void A_player_called_like_a_choice_stays_that_player()
    {
        var json = Game(ChangeVisibility, Set((11, "-2"))).Replace("\"role\": \"East\"", "\"role\": \"who did it\"").Replace("\"initialValue\": \"East\"", "\"initialValue\": \"\"");
        var code = CodeWriter.Write(json);
        Assert.Contains("visible_to=[who_did_it])", code);
        Assert.Equal(new() { (11, "-2") }, SettingsIn(CodeReader.Read(code).Game));
    }

    // ---------------------------------------------------------------- what it does

    [Theory]
    [InlineData("11=NS", new[] { -3, -1 })]
    [InlineData("11=game.Who.team", new[] { -4, -2 })]
    [InlineData("11=game.Who;17=1", new[] { -3, -2, -1 })]
    [InlineData("4=1", new[] { -4 })]
    public void A_team_among_the_players_is_its_players(string settings, int[] seen)
    {
        var game = new TestGame(Game(MoveCards, Settings(settings)));
        game.Room.RuleService.FireTriggerIfFound(0);
        game.Room.RuleService.FireTriggerIfFound(-1);
        var card = game.Room.Grid[1].Cards.Single();
        Assert.Equal(seen, game.Room.Players.Select(p => p.Id).Where(id => Sees(game, card, id)).Order());
    }

    private static bool Sees(TestGame game, Card_Game_Engine.Models.Global.Classes.Card card, int player) =>
        card.VisibleTo.Contains(player) || card.VisibleToTeams.Any(team => game.Room.GetTeamOf(player) == team);

    // ---------------------------------------------------------------- the tip: shown to somebody who is never there

    private static List<string> Tips(string json) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, Json)!)
        .Where(c => c.Message.Contains("so no player sees the cards")).Select(c => c.Message).ToList();

    [Fact]
    public void Cards_shown_to_somebody_who_is_never_there_get_a_tip()
    {
        Assert.Contains("no rule ever puts a player in game.Nobody_yet", Assert.Single(Tips(Game(ChangeVisibility, Set((11, "game.Nobody_yet"))))));
        Assert.Contains("\"The player who did it\", but the start of the game is nobody's doing", Assert.Single(Tips(Game(MoveCards, Set((4, "4")), trigger: "0"))));
        Assert.Contains("\"me\" is nobody", Assert.Single(Tips(Game(MoveCards, Set((11, "me")), trigger: "0"))));
    }

    [Fact]
    public void Whoever_may_be_there_gets_none()
    {
        foreach (var settings in new[] { "", "4=4", "4=3", "11=me", "11=game.Who", "11=game.Nobody_yet,-2", "11=game.Nobody_yet;17=1", "11=game.Nobody_yet.next" })
            Assert.Empty(Tips(Game(ChangeVisibility, Settings(settings))));
        // (a step fills the variable, somewhere)
        Assert.Empty(Tips(Game(ChangeVisibility, Set((11, "game.Nobody_yet")), more: """, {"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "me"}]}""")));
    }

    public static IEnumerable<object[]> Games() => LibraryGamesTests.Games();

    [Theory]
    [MemberData(nameof(Games))]
    public void No_Library_game_gets_the_tip(string name) => Assert.Empty(Tips(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json"))));

    [Fact]
    public void Every_step_with_the_field_has_the_same_words()
    {
        var steps = EngineRegistry.Catalog.Actions.Where(a => a.OneFields.Count > 0).ToList();
        Assert.Equal(new[] { "changeVisibility", "moveCard" }, steps.Select(a => a.Key).Order());
        foreach (var field in EngineRegistry.Catalog.Actions.Cast<ElementDefinition>().Concat(EngineRegistry.Catalog.Triggers).SelectMany(e => e.OneFields.Select(f => (Of: e, Field: f))))
        {
            var (element, one) = field;
            Assert.DoesNotContain(element.Parameters, p => p.Key == one.Key);
            Assert.All(one.Settings, id => Assert.Contains(element.Parameters, p => p.Id == id));
            var choice = element.Parameters.Single(p => p.Id == one.Choice);
            Assert.All(choice.Options, o => Assert.NotNull(o.Said));
            Assert.Contains(choice.Options, o => $"{o.Value}" == choice.Default);
            Assert.Single(element.Fields, p => p.Field == one);
        }
    }
}

using System.Text.Json;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>v0.55: the values drawn on the cards: what they are, who is told, and at which step.</summary>
public class CardShowsTests
{
    // Seat 1's hand (0, a fan only they see), a row everyone sees (1), a pile everyone sees (2), the deck (3, face down).
    private const string Game = """
        {
          "width": 4, "height": 1, "startingPosition": 3, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [
            {"id": 1, "name": "Health", "scope": 3, "type": 0, "initialValue": "3", "max": 5, "visibility": {"audiences": [0]}},
            {"id": 2, "name": "Attack", "scope": 3, "type": 0, "initialValue": "2", "visibility": {"audiences": [0]}},
            {"id": 3, "name": "Secret", "scope": 3, "type": 0, "initialValue": "9", "visibility": {"audiences": []}},
            {"id": 4, "name": "Asleep", "scope": 3, "type": 1, "initialValue": "false", "visibility": {"audiences": [0]}},
            {"id": 5, "name": "Kind", "scope": 3, "type": 2, "initialValue": "Beast", "options": [{"id": 1, "name": "Beast"}, {"id": 2, "name": "Drummer"}],
             "exceptions": [{"when": "this.Rank = 6", "value": "Drummer"}], "visibility": {"audiences": [0]}}
          ],
          "cardShows": [SHOWS],
          "grid": {
            "0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan"},
            "1": {"id": 1, "visibility": 2, "layout": "row"},
            "2": {"id": 2, "visibility": 2},
            "3": {"id": 3, "visibility": 3}
          },
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}, {"value": 8, "suit": 4}],
          "rules": []
        }
        """;

    private const string Health = """{"id": 1, "value": "this.Health", "look": "liquid"}""";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static global::CreateGame File(params string[] shows) =>
        JsonSerializer.Deserialize<global::CreateGame>(Game.Replace("SHOWS", string.Join(",", shows)), Json)!;

    private static Room Table(params string[] shows)
    {
        var room = new Room("shows");
        room.AddUser(new User("watcher", true, "Watcher"));
        room.LoadGame(File(shows));
        room.Bots.Add(new BotSeat(-1));
        return room;
    }

    private static Action Do(ActionEnum action, params (ActionParameterEnum Id, string Value)[] parameters)
    {
        var made = new Action { Id = (int)action };
        made.Parameters.AddRange(parameters.Select(p => new Parameter { Id = (int)p.Id, Value = p.Value }));
        return made;
    }

    private static void Move(Room room, int from, int to, int count = 1) => room.RuleService.ProcessActions(new() { Do(ActionEnum.MoveCard,
        (ActionParameterEnum.FromPosition, $"{from}"), (ActionParameterEnum.ToPosition, $"{to}"), (ActionParameterEnum.CardCount, $"{count}")) });

    private static void Set(Room room, int variable, string cards, string value) => room.RuleService.ProcessActions(new()
        { Do(ActionEnum.SetVariable, (ActionParameterEnum.Variable, $"{variable}"), (ActionParameterEnum.AtPositions, cards), (ActionParameterEnum.Value, value)) });

    private static ShownValue? Top(Room room, int cell, string viewer = "watcher", int show = 1) =>
        room.GetTransferGrid(viewer)[cell].TopCard?.Shows?.Find(v => v.Id == show);

    [Fact]
    public void A_card_tells_its_values_with_what_they_are_measured_against()
    {
        var room = Table(Health, """{"id": 2, "value": "this.Attack", "normal": "this.Attack - 1"}""");
        Move(room, 3, 2);
        Assert.Equal(new ShownValue(1, 3, null, 3, 5), Top(room, 2)); // Full: the variable's Max
        Assert.Equal(new ShownValue(2, 2, null, 1, 1), Top(room, 2, show: 2)); // Full: Normal
    }

    [Fact]
    public void Empty_is_the_variables_Min_or_what_the_maker_says()
    {
        var file = File(Health, """{"id": 2, "value": "this.Attack", "empty": -10, "full": 40}""", """{"id": 3, "value": "this.Attack", "empty": "0"}""");
        file.Variables!.Find(v => v.Id == 1)!.Min = -5;
        var card = CardShowReport.For(file).Cards[0];
        Assert.Equal(new double?[] { -5, -10, null }, card.Select(v => v.Empty)); // 0 is what a bar starts at anyway
        Assert.Equal((-10, 40), ((int)card[1].Empty!, (int)card[1].Full!));
        Assert.Contains(GameChecker.Check(File("""{"id": 1, "value": "this.Health", "empty": "this.Halth"}""")),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.StartsWith("On the card, value 1") && c.At == "/cardShows/0/empty");
    }

    [Fact]
    public void Only_who_sees_the_face_is_told()
    {
        var room = Table(Health);
        Move(room, 3, 0);
        Assert.Null(room.GetTransferGrid("watcher")[0].TopCard!.Shows);
        Assert.NotNull(Top(room, 0, BotSeat.UserIdFor(-1)));
        Assert.DoesNotContain("shows", JsonSerializer.Serialize(room.GetTransferGrid("watcher"), Json));
    }

    [Fact]
    public void A_variable_players_may_not_see_is_never_shown()
    {
        var room = Table("""{"id": 1, "value": "this.Secret"}""");
        Move(room, 3, 2);
        Assert.Null(Top(room, 2));
        Assert.Contains(GameChecker.Check(File("""{"id": 1, "value": "this.Secret"}""")), c => c.Message.Contains("players may not see Secret"));
    }

    [Fact]
    public void A_worked_out_value_follows_the_table()
    {
        // Attack, and one more for every other Drummer in the row
        var room = Table("""{"id": 1, "name": "Attack", "value": "this.Attack + cell(1).cards.where(c => c.Kind = Drummer).count", "normal": "this.Attack"}""");
        Move(room, 3, 1); // the 5
        Assert.Equal(new ShownValue(1, 2, null, 2, 2), Top(room, 1));
        Move(room, 3, 1); // the 6, a Drummer
        Assert.All(room.GetTransferGrid("watcher")[1].Cards!, card => Assert.Equal(new ShownValue(1, 3, null, 2, 2), card.Shows!.Single()));
        // and the board is told at the step that did it, with the time it takes to see the 5 change
        Assert.Equal(CardShow.UsualDuration, room.GetTransferSteps("watcher").Last().Values);
    }

    [Fact]
    public void Normal_is_the_value_the_card_started_with()
    {
        var room = Table(Health);
        Move(room, 3, 2);
        Set(room, 1, "2", "1");
        Assert.Equal(new ShownValue(1, 1, null, 3, 5), Top(room, 2));
    }

    [Fact]
    public void A_change_is_told_at_its_own_step_and_gets_its_time()
    {
        var room = Table("""{"id": 1, "value": "this.Health", "duration": 500}""");
        Move(room, 3, 2);
        room.Table.Sent();
        Set(room, 1, "2", "1");
        Move(room, 2, 1);
        var steps = room.GetTransferSteps("watcher");
        Assert.Equal(2, steps.Count);
        Assert.Equal(1, steps[0].Cells.Single().TopCard!.Shows!.Single().Number);
        Assert.Equal(500, steps[0].Values);
        Assert.Equal(0, steps[1].Values); // it moved with the same number
    }

    [Fact]
    public void Many_changes_in_a_row_share_their_time()
    {
        TableStepView Step(int n, int values) => new(n, new(), false, values);
        var steps = MotionTiming.ValueTimes(Enumerable.Range(1, 12).Select(n => Step(n, n == 6 ? 0 : 700)).ToList());
        Assert.Equal(new[] { 480, 480, 480, 480, 700, 0, 400, 400, 400, 400, 400, 700 }, steps.Select(s => s.Values));
        Assert.Equal(new[] { 700, 700 }, MotionTiming.ValueTimes(new() { Step(1, 700), Step(2, 700) }).Select(s => s.Values));
    }

    [Fact]
    public void A_score_that_changes_in_between_does_not_end_the_run()
    {
        TableStepView Values(int n) => new(n, new() { new CellCards(0, null, null, 1) }, false, 700);
        TableStepView Score(int n) => new(n, new(), false, 0, null, new() { new VariableValueDto(2, "Hits", Card_Game_Engine.Engine.Variables.VariableScopeEnum.Game, 0, "1") });
        var steps = MotionTiming.ValueTimes(Enumerable.Range(1, 19).Select(n => n % 2 == 0 ? Score(n) : Values(n)).ToList());
        Assert.Equal(9 * 240 + 700, steps.Sum(s => s.Values));
        // a card that moves in between does
        steps[1] = steps[1] with { Cells = new() { new CellCards(0, null, null, 0) } };
        Assert.Equal(700, MotionTiming.ValueTimes(new() { Values(1), steps[1], Values(3) })[0].Values);
    }

    [Theory]
    [InlineData("not normal", null, 1.0)]
    [InlineData("this.Health < 3", null, 1.0)]
    [InlineData("", 3.0, 1.0)]
    public void It_can_show_only_sometimes(string when, double? before, double? after)
    {
        var room = Table($$"""{"id": 1, "value": "this.Health", "when": "{{when}}"}""");
        Move(room, 3, 2);
        Assert.Equal(before, Top(room, 2)?.Number);
        Set(room, 1, "2", "1");
        Assert.Equal(after, Top(room, 2)?.Number);
    }

    [Fact]
    public void Words_are_told_as_words()
    {
        var room = Table("""{"id": 1, "value": "this.Asleep"}""", """{"id": 2, "value": "this.Kind"}""", """{"id": 3, "value": "this.Suit"}""");
        Move(room, 3, 2);
        Assert.Equal((0.0, "No"), (Top(room, 2)!.Number, Top(room, 2)!.Text));
        Assert.Equal((null, "Beast"), (Top(room, 2, show: 2)!.Number, Top(room, 2, show: 2)!.Text));
        Assert.Equal("Hearts", Top(room, 2, show: 3)!.Text);
    }

    [Fact]
    public void A_formula_that_fails_leaves_the_value_out_and_tells_the_host_once()
    {
        var broken = """{"id": 1, "value": "this.Halth"}""";
        var room = Table(broken, """{"id": 2, "value": "this.Health"}""");
        Move(room, 3, 2);
        Assert.Null(Top(room, 2));
        Assert.Equal(3, Top(room, 2, show: 2)!.Number);
        Assert.Single(room.Notes, n => n.Text.Contains("on the cards"));
        Assert.Contains(GameChecker.Check(File(broken)), c => c.Severity == CheckSeverityEnum.Error && c.Message.StartsWith("On the card, value 1") && c.At == "/cardShows/0/value");
        Assert.Single(CardShowReport.For(File(broken)).Problems);
    }

    [Fact]
    public void The_builder_gets_every_deck_card_in_order()
    {
        var file = File(Health);
        file.StartingDeck[2].Values = new() { [1] = "8" };
        var result = CardShowReport.For(file);
        Assert.Equal(new double?[] { 3, 3, 8, 3 }, result.Cards.Select(c => c.Single().Number));
        Assert.Equal("Health", result.Values.Single().Name);
    }

    [Fact]
    public void The_builder_also_gets_what_is_hidden_at_the_start()
    {
        var file = File(Health.Replace("}", ", \"when\": \"not normal\"}"));
        var result = CardShowReport.For(file);
        Assert.All(result.Cards, card => Assert.Equal(3, card.Single().Number));
        Assert.All(result.Hidden, hidden => Assert.Equal(1, hidden.Single()));
        Assert.Empty(CardShowReport.For(File(Health)).Hidden.SelectMany(h => h));
    }

    [Fact]
    public void A_game_that_shows_nothing_costs_and_sends_nothing()
    {
        var room = Table();
        Move(room, 3, 2);
        Assert.Null(room.Grid[2].Cards[0].Shows);
        Assert.All(room.GetTransferSteps("watcher"), s => Assert.Equal(0, s.Values));
    }

    private static System.Text.Json.Nodes.JsonObject Node(params string[] shows) =>
        System.Text.Json.Nodes.JsonNode.Parse(Game.Replace("SHOWS", string.Join(",", shows)))!.AsObject();

    private static List<string> OnCard(string code) => code.Split('\n').Where(l => l.StartsWith("on_card(")).ToList();

    private static List<CardShow> Shows(System.Text.Json.Nodes.JsonObject file) => file.Deserialize<global::CreateGame>(Json)!.CardShows!;

    [Fact]
    public void In_code_each_value_is_a_line_and_comes_back_the_same()
    {
        var file = Node(Health,
            """{"id": 2, "value": "this.Attack + 1", "name": "Attack", "normal": "this.Attack", "look": "badge", "at": "bottom left", "shape": "sword", "colors": ["#ffd166", "#ffd166", "#ffd166"], "numberSize": 1.2, "down": ["float", "shake"], "up": []}""",
            """{"id": 5, "value": "this.Asleep", "look": "frozen", "when": "not normal", "higher": "bad", "travel": "instant", "colors": ["#2fae62", "#f2b01e", "#e5344b"], "colorMode": "one"}""",
            """{"id": 4, "value": "this.Kind", "look": "tab", "at": "top", "when": "this.Rank > 5", "mark": true, "x": -4.5}""");
        var code = CodeWriter.Write(file);
        Assert.Equal(new[]
        {
            "on_card(this.Health, look=liquid)",
            "on_card(this.Attack + 1, name=\"Attack\", look=badge, at=bottom_left, normal=this.Attack, number_size=1.2, colors=\"#ffd166\", shape=sword, down=[float, shake], up=[])",
            "on_card(this.Asleep, look=frozen, id=5, when=not_normal, colors=[\"#2fae62\", \"#f2b01e\", \"#e5344b\"], color_mode=one, higher=bad, travel=instant)",
            "on_card(this.Kind, look=tab, at=top, when=this.Rank > 5, x=-4.5, mark=True)",
        }, OnCard(code));
        var back = CodeReader.Read(code);
        Assert.Empty(back.Problems);
        Assert.Equal(JsonSerializer.Serialize(Shows(file), Json), JsonSerializer.Serialize(Shows(back.Game), Json));
        Assert.Equal(code, CodeWriter.Write(back.Game));
    }

    [Fact]
    public void A_name_the_app_does_not_know_stays_in_the_file_and_is_told()
    {
        var file = Node("""{"id": 1, "value": "this.Health", "look": "hart", "at": "middle", "shape": "sord", "down": ["bang"]}""");
        var back = CodeReader.Read(CodeWriter.Write(file));
        Assert.Empty(back.Problems);
        Assert.Equal("hart", Shows(back.Game).Single().Look);
        var told = GameChecker.Check(file.Deserialize<global::CreateGame>(Json)!).Where(c => c.Message.StartsWith("On the card")).Select(c => (c.At, c.Message)).ToList();
        Assert.Contains(told, c => c.At == "/cardShows/0/look" && c.Message.Contains("there is no look \"hart\", so it is drawn as a badge"));
        Assert.Contains(told, c => c.At == "/cardShows/0/at" && c.Message.Contains("It can be top left"));
        Assert.Contains(told, c => c.At == "/cardShows/0/shape" && c.Message.Contains("Did you mean sword"));
        Assert.Contains(told, c => c.At == "/cardShows/0/down");
    }

    [Theory]
    [InlineData("on_card(this.Health, look=filled_shape, at=\"bottom left\", down=shake, colors=\"#112233\")", "liquid", "bottom left", "shake")]
    [InlineData("on_card(value=this.Health, look=\"liquid\", at=bottom_left, down=[shake], full=None)", "liquid", "bottom left", "shake")]
    public void The_reader_takes_the_names_people_read(string line, string look, string at, string down)
    {
        var show = Shows(CodeReader.Read(CodeWriter.Write(Node()) + "\n" + line).Game).Single();
        Assert.Equal(("this.Health", look, at, down, 1), (show.Value, show.Look, show.At, show.Down!.Single(), show.Id));
        Assert.Null(show.Full);
    }

    [Theory]
    [InlineData("on_card(this.Health, look=hourglas)", "Did you mean hourglass?")]
    [InlineData("on_card(this.Health, at=middle)", "It can be top left")]
    [InlineData("on_card(this.Health, liquid)", "then its settings by name")]
    [InlineData("on_card(this.Health, colour=\"red\")", "has no setting colour: it has ")]
    [InlineData("on_card(look=badge)", "on_card takes a value of the card")]
    [InlineData("on_card(look=frozen, when=this.Attack > 2)", "Only a state needs no value: on_card(look=iced, when=this.Frozen > 0)")]
    public void What_is_wrong_in_the_line_is_said(string line, string message)
    {
        var code = CodeWriter.Write(Node()) + "\n" + line;
        var problem = Assert.Single(CodeReader.Read(code).Problems);
        Assert.Contains(message, problem.Message);
        Assert.Equal(code.Split('\n').Length, problem.Line);
    }

    [Fact]
    public void An_answer_changes_adds_and_removes_one()
    {
        var file = Node(Health, """{"id": 7, "value": "this.Attack", "look": "badge", "shape": "sword", "at": "bottom left"}""", """{"id": 8, "value": "this.Health", "look": "number", "at": "top"}""");
        System.Text.Json.Nodes.JsonObject Lay(string answer)
        {
            var result = CodeChanges.Apply(file, answer);
            Assert.Empty(result.Problems);
            return result.File!;
        }

        // the same name from a variable to a formula, keeping its id; the other two as they were
        var changed = Shows(Lay("on_card(this.Attack + 1, name=\"Attack\", look=pill, icon=sword)"));
        Assert.Equal(new[] { (1, "liquid"), (7, "pill"), (8, "number") }, changed.Select(s => (s.Id, s.Look!)));
        Assert.Null(changed[1].Shape);
        // Health is shown twice: the one with the same look
        Assert.Equal(new[] { null, null, "center" }, Shows(Lay("on_card(this.Health, look=number, at=center)")).Select(s => s.At == "bottom left" ? null : s.At));
        Assert.Equal(new[] { 1, 7, 8, 4 }, Shows(Lay("on_card(this.Kind, look=tab)")).Select(s => s.Id));
        Assert.Equal(new[] { 1, 8 }, Shows(Lay("remove(\"Attack\")")).Select(s => s.Id));
        Assert.Equal(new[] { 1, 8 }, Shows(Lay("remove(on_card(this.Attack))")).Select(s => s.Id));
        Assert.Contains(CodeChanges.Apply(file, "remove(\"Armor\")").Problems, p => p.Message.Contains("no Armor to remove"));
    }

    [Fact]
    public void A_way_to_play_changes_one_value()
    {
        var file = Node(Health, """{"id": 2, "value": "this.Attack", "look": "badge", "at": "bottom left"}""");
        var result = CodeChanges.Apply(file, "way_to_play(\"Clear\", \"Numbers only.\")\n\non_card(this.Health, look=number)");
        Assert.Empty(result.Problems);
        var changes = result.File!["variants"]![0]!["changes"]!.AsObject();
        Assert.Contains("cardShows", changes.Select(c => c.Key));
        Assert.Contains("number", changes.ToJsonString());
        var played = Card_Game_Engine.Engine.Variants.VariantMerge.Apply(file, changes).Game!;
        Assert.Equal(new[] { "number", "badge" }, Shows(played).Select(s => s.Look));
        Assert.Contains("on_card(this.Health, look=number", CodeChanges.Between(file, played));
    }

    private static List<string> Told(params string[] shows) =>
        GameChecker.Check(File(shows)).Where(c => c.Message.StartsWith("On the card")).Select(c => $"{c.At} {c.Message}").ToList();

    [Fact]
    public void The_checker_tells_a_bar_that_can_not_be_full()
    {
        const string zero = """{"id": 1, "value": "this.Attack - 2", "name": "Armor", "look": "liquid"}""";
        Assert.Contains(Told(zero), m => m.StartsWith("/cardShows/0/full") && m.Contains("nothing says what full is"));
        Assert.Empty(Told(zero.Replace("}", ", \"full\": 5}")));
        Assert.Empty(Told(zero.Replace("liquid", "badge")));
        Assert.Empty(Told(Health));
    }

    [Fact]
    public void The_checker_tells_words_on_a_look_for_numbers_and_two_in_one_place()
    {
        Assert.Contains(Told("""{"id": 1, "value": "this.Kind", "look": "bar"}"""), m => m.StartsWith("/cardShows/0/look") && m.Contains("it shows words (Beast)"));
        Assert.Empty(Told("""{"id": 1, "value": "this.Kind", "look": "tab"}"""));
        const string attack = """{"id": 2, "value": "this.Attack", "look": "badge"}""";
        Assert.Contains(Told(Health, attack), m => m.StartsWith("/cardShows/1/at") && m.Contains("bottom right, where Health already is"));
        Assert.Empty(Told(Health, attack.Replace("}", ", \"at\": \"bottom left\"}")));
        Assert.Empty(Told(Health, attack.Replace("}", ", \"y\": -30}")));
        Assert.Empty(Told(Health, attack.Replace("badge", "corners")));
        Assert.Contains(Told("""{"id": 1, "value": "this.Attack", "look": "fold", "at": "top"}"""), m => m.Contains("can't lie at the top"));
    }

    [Fact]
    public void A_value_that_reads_me_can_not_be_worked_out()
    {
        // everybody reads the same number on a card
        Assert.Contains(Told("""{"id": 1, "value": "this.Attack + me.cards.count", "name": "Attack"}"""), m => m.Contains("On the card, value 1 (Attack)"));
    }
}

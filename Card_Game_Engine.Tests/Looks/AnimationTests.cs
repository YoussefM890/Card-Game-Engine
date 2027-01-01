using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>
/// v0.61: how a game shows what its cards do (Look &amp; sound, Animations &amp; sounds), and a step its own. Whatever it says,
/// the rules and the table at the end are the same; only what is played and how long everybody waits for it differ. What
/// the browser does with it: ClientApp/tests/animations.test.mjs.
/// </summary>
public class AnimationTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Stock 0, eight squares 1 to 8, Hand 9, Side 10. Go runs these steps.</summary>
    private static string Code(string steps, string look = "", string shows = "") => $$"""
        game("Quick")
        {{look}}

        Red = Player("Red", sits=bottom)
        Blue = Player("Blue", sits=top)

        board(rows=1, columns=11)
        Stock = Cell(row=1, column=1, label="Stock", sees=nobody)
        {{string.Concat(Enumerable.Range(1, 8).Select(i => $"S{i} = Cell(row=1, column={i + 1}, label=\"S{i}\", sees=everyone)\n"))}}
        Hand = Cell(row=1, column=10, label="Hand", sees=[Red], layout="fan", take="any")
        Side = Cell(row=1, column=11, label="Side", sees=everyone, layout="row")

        deck = standard_52(starts_at=Stock)

        card.Health = Number(start=5)
        {{shows}}

        Go = PlayerAction("Go", shown_to=[Red, Blue])

        @when(Go)
        def go():
            "Steps"
            {{steps.Replace("\n", "\n    ")}}
        """;

    private static JsonObject Game(string code)
    {
        var read = CodeReader.Read(code);
        Assert.Empty(read.Problems.Select(p => p.ToString()));
        return read.Game;
    }

    private static Room Start(string code)
    {
        var room = new Room("quick") { Random = new Random(3) };
        room.AddUser(new User("red", true, "Red"));
        room.AddUser(new User("blue", false, "Blue"));
        Assert.Empty(room.LoadGame(Game(code).Deserialize<global::CreateGame>(Json)!));
        room.AssignPlayerToUser("red", -1);
        room.AssignPlayerToUser("blue", -2);
        room.Started = true;
        return room;
    }

    private static Room Play(string steps, string look = "", string shows = "")
    {
        var room = Start(Code(steps, look, shows));
        room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(t => t.Name == "Go").Id, "red");
        return room;
    }

    private static double Ms(Room room, string user = "red") => MotionTiming.EstimateMs(room.GetTransferMotions(user), room.GetTransferSteps(user), null);

    private static string Animations(string what) => $"look(animations={{{what}}})";

    /// <summary>One card on each square, each by a step of its own.</summary>
    private static readonly string Laid = string.Join("\n", Enumerable.Range(1, 8).Select(i => $"move_cards(Stock, S{i})"));

    [Fact]
    public void A_game_that_says_nothing_is_played_from_the_same_lists()
    {
        var room = Play(Laid);
        var played = Staging.Of(room);
        Assert.Same(room.PendingMotions, played.Motions);
        Assert.Same(room.Table.Pending, played.Steps);
        Assert.Equal(8 * (MotionTiming.SlideMs + MoveTiming.SlideOffMs), Ms(room), 3);
        Assert.All(room.GetTransferMotions("red"), m => Assert.Equal(0, m.Animation));
        Assert.All(room.GetTransferSteps("red"), s => Assert.Equal((0, null), (s.Sorting, s.SortSound)));
    }

    [Theory]
    [InlineData("none", 0)]
    [InlineData("at_once", 530)]
    [InlineData("fast", (150 + 380 + 7 * 70) / 2.0)]
    public void A_deal_in_many_steps_can_be_shown_as_one(string choice, double ms)
    {
        var (usual, room) = (Play(Laid), Play(Laid, Animations($"\"card.deal\": \"{choice}\"")));
        Assert.Equal(ms, Ms(room), 3);
        var step = Assert.Single(room.GetTransferSteps("red"));
        Assert.Equal(room.PendingMotions[^1].Step, step.Step);
        Assert.Equal(9, step.Cells.Count);
        Assert.All(room.GetTransferMotions("red"), m => Assert.Equal(step.Step, m.Step));
        // The table is the same at the end, and in between nobody is told more
        Assert.Equal(usual.Grid.Select(c => string.Join(",", c.Cards.Select(x => x.Id))), room.Grid.Select(c => string.Join(",", c.Cards.Select(x => x.Id))));
        Assert.Equal(usual.GetTransferMotions("blue").Select(m => (m.From, m.To, m.Card?.Id)), room.GetTransferMotions("blue").Select(m => (m.From, m.To, m.Card?.Id)));
    }

    [Fact]
    public void Dealing_and_moving_are_told_apart()
    {
        var look = Animations("\"card.deal\": \"none\"");
        // To one place after the other: no deal. A card drawn and one turned up from the same deck: neither
        Assert.All(new[] { "move_cards(Stock, S1)", "move_cards(Stock, Side, count=9)", "move_cards(Stock, Hand)\nmove_cards(Stock, S1)" },
            steps => Assert.Equal(Ms(Play(steps)), Ms(Play(steps, look))));
        // One step to several places is, and so are a few cards for each, step after step
        Assert.All(new[] { "move_cards(Stock, [S1, S2])", "move_cards(Stock, Hand, count=5)\nmove_cards(Stock, Side, count=5)" }, steps => Assert.Equal(0, Ms(Play(steps, look))));
        // What cards that move do is another line
        Assert.Equal(Ms(Play(Laid)), Ms(Play(Laid, Animations("\"card.move\": \"none\""))));
    }

    [Theory]
    [InlineData("none", 4)]
    [InlineData("glow", 3)]
    [InlineData("glide", 6)]
    public void Nothing_waits_for_a_move_that_is_simply_there(string choice, int animation)
    {
        var steps = "move_cards(Stock, S1)\nmove_cards(S1, S2)\nmove_cards(S2, S3)";
        var room = Play(steps, Animations($"\"card.move\": \"{choice}\""));
        Assert.Equal(0, Ms(room));
        Assert.All(room.GetTransferMotions("red"), m => Assert.Equal(animation, m.Animation));
        // One picture for all of it: the card lies where the last step left it
        var step = Assert.Single(room.GetTransferSteps("red"));
        Assert.Equal(1, step.Cells.Single(c => c.Id == 3).Count);
        Assert.DoesNotContain(step.Cells, c => c.Id is 1 or 2);
    }

    [Fact]
    public void A_pause_and_another_animation_keep_their_place_between_moves_without_one()
    {
        var room = Play("move_cards(Stock, S1)\npause(1)\nmove_cards(S1, S2)\nmove_cards(S2, S3, animation=normal)\nmove_cards(S3, S4)", Animations("\"card.move\": \"none\""));
        Assert.Equal(1000 + MotionTiming.SlideMs, Ms(room), 3);
        Assert.Equal(4, room.GetTransferSteps("red").Count);
    }

    [Fact]
    public void A_step_with_a_look_of_its_own_wins()
    {
        double Of(string step, string line = "\"card.move\": \"none\"") => Ms(Play(step, Animations(line)));
        Assert.Equal(0, Of("move_cards(Stock, S1)"));
        Assert.Equal(530, Of("move_cards(Stock, S1, animation=normal)"), 3);
        Assert.Equal(265, Of("move_cards(Stock, S1, animation=fast)"), 3);
        Assert.Equal(530 + MoveTiming.SlamMs, Of("move_cards(Stock, S1, lands=slams_down)"), 3);
        Assert.Equal(0, Of("move_cards(Stock, S1, sound=coin)")); // (a sound is a choice of its own)
        Assert.Equal(0, Of("move_cards(Stock, S1, animation=none)", "\"card.move\": \"slams_down\""));
        Assert.Equal(530, Of("move_cards(Stock, [S1, S2, S3], animation=normal)", "\"card.deal\": \"none\"") - 2 * MotionTiming.StaggerMs, 3);
    }

    [Fact]
    public void Slams_down_and_fades_are_the_looks_a_step_has()
    {
        CardMotion Of(string look) => Assert.Single(Play("move_cards(Stock, S1)", look).GetTransferMotions("red"));
        Assert.Equal(MoveLooks.SlamsDown, Of(Animations("\"card.move\": \"slams_down\"")).Lands);
        var fades = Of(Animations("\"card.move\": \"fades\""));
        Assert.Equal((MoveLooks.Fades, MoveLooks.Appears, null), (fades.Leaves, fades.Lands, fades.Sound));
        // Silent by itself, but the game's own sound of a card that lands is heard
        Assert.Equal("coin", Of("look(animations={\"card.move\": \"fades\"}, sounds={\"card.place\": \"coin\"})").Sound);
        Assert.Null(Assert.Single(Play("move_cards(Stock, S1, lands=appears)", "look(sounds={\"card.place\": \"coin\"})").GetTransferMotions("red")).Sound);
    }

    [Fact]
    public void A_deal_with_a_sound_of_its_own_is_heard_once()
    {
        var look = "look(sounds={\"card.deal\": \"coin\"})";
        Assert.Equal(new[] { ("card.deal", false), (null, true), (null, true) }, Play("move_cards(Stock, S1, count=2)\nmove_cards(Stock, S2)\nmove_cards(Stock, S3)", look).GetTransferMotions("red").Select(m => (m.Sound, m.Hushed)));
        Assert.Null(Assert.Single(Play("move_cards(Stock, S1)", look).GetTransferMotions("red")).Sound);
        // A step that names its sound keeps it
        Assert.Equal(new[] { "bell", "bell" }, Play("move_cards(Stock, [S1, S2], sound=bell)", look).GetTransferMotions("red").Select(m => m.Sound));
    }

    [Theory]
    [InlineData("card.swap", "swap_cards(S1, S2, animation={0})", MoveTiming.SwapMs)]
    [InlineData("card.shuffle", "shuffle(Side, animation={0})", MotionTiming.ShuffleMs)]
    [InlineData("card.turn", "change_visibility(S1, visible_to=nobody, animation={0})", MotionTiming.FlipMs)]
    [InlineData("card.sort", "sort_cards(Side, this.rank, animation={0})", MotionTiming.SortMs)]
    public void So_do_the_other_things_cards_do(string line, string step, int usual)
    {
        double Of(string own, string look = "")
        {
            var room = Start(Code(own == "" ? step.Replace(", animation={0}", "") : string.Format(step, own), look));
            foreach (var cell in new[] { 1, 2, 10, 10, 10, 10 })
            {
                var card = room.Grid[0].Cards.First(c => cell != 10 || c.FaceValue == 2 + room.Grid[10].Cards.Count);
                room.Grid[0].Cards.Remove(card);
                card.Visibility = CardVisibilityEnum.Visible;
                room.Grid[cell].Cards.Add(card);
            }

            room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(t => t.Name == "Go").Id, "red");
            return Ms(room, "blue");
        }

        Assert.Equal(usual, Of(""), 3);
        Assert.Equal(usual / 2.0, Of("fast"), 3);
        Assert.Equal(0, Of("none"));
        Assert.Equal(0, Of("", Animations($"\"{line}\": \"none\"")));
        Assert.Equal(usual / 2.0, Of("", Animations($"\"{line}\": \"fast\"")), 3);
        Assert.Equal(usual, Of("normal", Animations($"\"{line}\": \"none\"")), 3);
    }

    // ---- a number on a card

    private const string Badge = "on_card(this.Health, look=badge)";

    [Theory]
    [InlineData("", 700)]
    [InlineData("\"card.value\": \"none\"", 0)]
    [InlineData("\"card.value\": \"fast\"", 350)]
    [InlineData("\"card.value\": \"no_waiting\"", 0)]
    public void The_game_says_how_a_number_on_a_card_changes(string line, int ms)
    {
        var steps = "move_cards(Stock, S1, animation=none)\nadd_to_variable(card.Health, at_positions=S1, value=-2)";
        var room = Play(steps, line == "" ? "" : Animations(line), Badge);
        Assert.Equal(ms, Ms(room), 3);
        // Also when nothing waits for it, it changes once the cards have landed
        Assert.Equal(new[] { false, true }, room.GetTransferSteps("red").Select(s => s.ValuesChange));
        Assert.Equal(line == "" ? null : line.Split('"')[3], room.CardShows!.Views().Single().Animation);
        // One that says itself how it changes keeps that
        var own = Play(steps, line == "" ? "" : Animations(line), "on_card(this.Health, look=badge, duration=500)");
        Assert.Equal(500, Ms(own), 3);
        Assert.Null(own.CardShows!.Views().Single().Animation);
    }

    [Theory]
    [InlineData("this.Health > 4, look=hue, full=1", 0)] // a yes/no is there or it isn't: nothing is drawn on its way
    [InlineData("this.Health > 4, look=hue, full=1, travel=instant", 0)]
    [InlineData("this.Health, look=badge, travel=instant, down=[], up=[]", 0)]
    [InlineData("this.Health, look=badge, travel=instant, up=[]", 700)] // it goes down, and floats
    [InlineData("this.Health, look=badge, travel=instant", 700)]
    [InlineData("this.Health, look=badge, down=[], up=[]", 700)] // it counts
    public void Nothing_waits_for_a_change_that_is_not_drawn(string shows, int ms) =>
        Assert.Equal(ms, Ms(Play("move_cards(Stock, S1, animation=none)\nadd_to_variable(card.Health, at_positions=S1, value=-2)", "", $"on_card({shows})")), 3);

    // ---- a card that sets off on the tap

    [Theory]
    [InlineData("", 1)]
    [InlineData("\"card.move\": \"fast\"", 1)]
    [InlineData("\"card.move\": \"none\"", 0)]
    [InlineData("\"card.move\": \"glow\"", 0)]
    [InlineData("\"card.move\": \"glide\"", 0)]
    [InlineData("\"card.move\": \"fades\"", 0)]
    public void A_card_that_will_not_fly_does_not_set_off_on_the_tap(string line, int early)
    {
        var room = Start(Code("move_cards(Stock, S1)", line == "" ? "" : Animations(line)));
        var found = room.Rehearsal.For(Rehearsal.Of(room, "red")!, -1, null, () => false, int.MaxValue);
        Assert.Equal(early, found.Count(e => e.Cards.Count > 0));
        Assert.All(found.SelectMany(e => e.Cards), way => Assert.Equal(line.Contains("fast"), way.Fast));
    }

    // ---- the same in the file, in code, for the checker and for the browser

    [Fact]
    public void Code_says_it_and_reads_it_back()
    {
        var code = CodeWriter.Write(Game(Code("move_cards(Stock, S1, animation=glow)\nshuffle(Stock, animation=none, sound=coin)\nchange_visibility(S1, visible_to=nobody, animation=fast)",
            "look(animations={\"card.move\": \"none\", \"card.deal\": \"at_once\"}, sounds={\"card.deal\": \"coin\"})")));
        Assert.Contains("animations={\"card.move\": \"none\", \"card.deal\": \"at_once\"}", code);
        Assert.Contains("move_cards(Stock, S1, animation=glow)", code);
        Assert.Contains("shuffle(Stock, animation=none, sound=\"coin\")", code);
        Assert.Contains("animation=fast", code);
        Assert.Equal(code, CodeWriter.Write(Game(code)));
        // As the guide for the AI writes it: names without quotes
        var look = Game(Code("move_cards(Stock, S1)", "look(animations={\"card.deal\": at_once, \"card.value\": none}, sounds={\"card.place\": coin})"))["appearance"]!;
        Assert.Equal(("at_once", "none", "coin"), ((string)look["animations"]!["card.deal"]!, (string)look["animations"]!["card.value"]!, (string)look["sounds"]!["card.place"]!));
    }

    [Fact]
    public void The_checker_knows_the_lines_and_their_choices()
    {
        List<string> Check(string look) => GameChecker.Check(Game(Code("move_cards(Stock, S1)", look)).Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).ToList();
        Assert.DoesNotContain(Check("look(animations={\"card.move\": \"glow\"}, sounds={\"card.sort\": \"coin\", \"card.turn\": \"none\"})"), m => m.Contains("animation") || m.Contains("sound"));
        var wrong = Check("look(animations={\"card.move\": \"at_once\", \"card.jump\": \"none\"})");
        Assert.Single(wrong, m => m.StartsWith("The animation \"at_once\" is none for \"A card moves\" (none, fast, glow, glide, slams_down, fades)"));
        Assert.Single(wrong, m => m.StartsWith("The look has an animation for \"card.jump\", which is nothing the cards do (card.move, card.deal"));
        // It is played the app's way all the same
        Assert.Equal(530, Ms(Play("move_cards(Stock, S1)", Animations("\"card.move\": \"at_once\", \"card.jump\": \"none\""))), 3);
    }

    [Fact]
    public void The_checker_says_when_a_step_has_ways_nobody_sees()
    {
        List<string> Check(string step) => GameChecker.Check(Game(Code(step)).Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).ToList();
        Assert.Single(Check("move_cards(Stock, S1, animation=none, lands=slams_down)"), m => m.Contains("which nobody sees then"));
        Assert.Single(Check("move_cards(Stock, S1, animation=glide, leaves=burns)"), m => m.Contains("which nobody sees then"));
        Assert.DoesNotContain(Check("move_cards(Stock, S1, animation=fast, lands=slams_down)"), m => m.Contains("which nobody sees then"));
    }

    [Fact]
    public void The_browser_has_the_same_lists()
    {
        var text = Browser("src/app/shared/card-moves/animations.ts");
        var there = Regex.Matches(text, @"\{id: '([\w.]+)', name: '([^']+)', sound: '([\w.]+)', choices: \[([^\]]*)\]\}")
            .Select(m => $"{m.Groups[1].Value}|{m.Groups[2].Value}|{m.Groups[3].Value}|{Regex.Replace(m.Groups[4].Value, @"['\s]", "")}");
        Assert.Equal(AnimationCatalog.Lines.Select(l => $"{l.Id}|{l.Name}|{l.Sound}|{string.Join(",", l.Choices.Select(c => c.Id))}"), there);
        var names = Regex.Matches(Regex.Match(text, @"CHOICE_NAMES[^{]*\{(.*?)\};", RegexOptions.Singleline).Groups[1].Value, @"(\w+): '([^']+)'").Select(m => $"{m.Groups[1].Value}: {m.Groups[2].Value}");
        Assert.Equal(AnimationCatalog.Lines.SelectMany(l => l.Choices).Distinct().Select(c => $"{c.Id}: {c.Name}").Order(), names.Order());
        var shown = Regex.Match(text, @"SHOWN = \{([^}]*)\}").Groups[1].Value;
        Assert.Equal("usual: 1, fast: 2, glow: 3, none: 4, atOnce: 5, glide: 6", shown.Trim());
        Assert.Equal((1, 2, 3, 4, 5, 6), (MoveLooks.Usual, MoveLooks.Quick, MoveLooks.Glows, MoveLooks.Still, MoveLooks.AtOnce, MoveLooks.Glides));
    }

    private static string Browser(string file, [System.Runtime.CompilerServices.CallerFilePath] string source = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", file));
}

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>
/// v0.61: the animation Glide: for the game the card is there at once, and the players see it on its way at an even speed for as
/// long as the timer runs that moved it. What the browser does with it: ClientApp/tests/glides.test.mjs.
/// </summary>
public class GlideTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A card goes to S2 with every end of Step (`time`). `more`: other rules; `step`: what an end does.</summary>
    private static string Code(string time = "0.3", string step = "start_timer(game.Step)", string more = "", string animation = "glide") => $$"""
        game("Run")
        look(animations={"card.move": "{{animation}}"})

        Red = Player("Red", sits=bottom)
        Blue = Player("Blue", sits=top)

        board(rows=1, columns=8)
        Stock = Cell(row=1, column=1, label="Stock", sees=nobody)
        {{string.Concat(Enumerable.Range(1, 6).Select(i => $"S{i} = Cell(row=1, column={i + 1}, label=\"S{i}\", sees=everyone)\n"))}}
        Side = Cell(row=1, column=8, label="Side", sees=everyone)

        deck = standard_52(starts_at=Stock)

        game.Step = Timer({{time}})

        Go = PlayerAction("Go", shown_to=[Red, Blue])

        @when(Go)
        def go():
            "Go"
            move_cards(Stock, S1)
            start_timer(game.Step)

        @when(timer_ends(game.Step))
        def next_step():
            "Next step"
            move_cards(Stock, S2)
            {{step.Replace("\n", "\n    ")}}

        {{more}}
        """;

    private static Room Start(string code)
    {
        var read = CodeReader.Read(code);
        Assert.Empty(read.Problems.Select(p => p.ToString()));
        var room = new Room("run") { Random = new Random(3) };
        room.AddUser(new User("red", true, "Red"));
        Assert.Empty(room.LoadGame(read.Game.Deserialize<global::CreateGame>(Json)!));
        room.AssignPlayerToUser("red", -1);
        room.Started = true;
        room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(t => t.Name == "Go").Id, "red");
        return room;
    }

    private static List<CardMotion> Moves(Room room) => room.GetTransferMotions("red").Where(m => m.Kind == CardMotionKindEnum.Move).ToList();

    /// <summary>What the timer's next moment or end moves.</summary>
    private static CardMotion Next(Room room)
    {
        room.PendingMotions.Clear();
        room.Table.Forget();
        Assert.True(room.RuleService.EndNextTimer());
        return Assert.Single(Moves(room));
    }

    [Theory]
    [InlineData("0.3", "start_timer(game.Step)", 300)]
    [InlineData("0.2", "start_timer(game.Step)", 200)]
    [InlineData("1.5", "start_timer(game.Step)", 1500)]
    [InlineData("0.3", "start_timer(game.Step, seconds=0.25)", 250)]
    [InlineData("0.3", "pass", 300)] // it stands still now: as long as it ran
    [InlineData("30", "start_timer(game.Step)", MoveTiming.GlideMostMs)]
    public void A_card_glides_until_the_timer_that_moved_it_comes_again(string time, string step, int ms)
    {
        var room = Start(Code(time, step == "pass" ? "" : step));
        var move = Next(room);
        Assert.Equal((MoveLooks.Glides, ms, 0, 2), (move.Animation, move.GlideMs, move.From, move.To));
        Assert.Equal(0, MotionTiming.EstimateMs(room.GetTransferMotions("red"), room.GetTransferSteps("red"), null));
    }

    [Fact]
    public void One_that_no_timer_moved_takes_the_usual_time()
    {
        var move = Assert.Single(Moves(Start(Code())));
        Assert.Equal((MoveLooks.Glides, 0), (move.Animation, move.GlideMs));
    }

    /// <summary>A rule in the middle of the timer (so much time left) moves a card too: each glides until the next of both.</summary>
    [Fact]
    public void A_moment_of_the_timer_is_a_step_as_well()
    {
        var room = Start(Code("0.5", more: """
            @when(time_left(game.Step, 0.2))
            def halfway():
                "Halfway"
                move_cards(Stock, Side)
            """));
        Assert.Equal(new[] { (7, 200), (2, 300), (7, 200), (2, 300) }, Enumerable.Range(0, 4).Select(_ => Next(room)).Select(m => (m.To!.Value, m.GlideMs)));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("glow")]
    [InlineData("slams_down")]
    public void Nothing_is_said_of_it_for_another_animation(string animation) => Assert.Equal(0, Next(Start(Code(animation: animation))).GlideMs);

    [Fact]
    public void A_step_can_glide_in_a_game_whose_cards_fly_and_the_other_way_round()
    {
        Assert.Equal((MoveLooks.Glides, 300), Of("fast", "glide"));
        Assert.Equal((MoveLooks.Usual, 0), Of("glide", "normal"));
        return;

        (int, int) Of(string game, string step)
        {
            var move = Next(Start(Code(animation: game).Replace("Stock, S2)", $"Stock, S2, animation={step})")));
            return (move.Animation, move.GlideMs);
        }
    }

    [Fact]
    public void Code_and_the_checker_know_it()
    {
        var code = Code(animation: "fast").Replace("Stock, S2)", "Stock, S2, animation=glide)");
        var game = CodeReader.Read(code).Game;
        Assert.Contains("animation=glide)", CodeWriter.Write(game));
        Assert.DoesNotContain(Check(game), m => m.Contains("nimation"));
        // Only a card that moves glides
        var swap = CodeReader.Read(Code().Replace("move_cards(Stock, S1)", "swap_cards(S1, S2, animation=glide)"));
        Assert.True(swap.Problems.Any() || Check(swap.Game).Any(m => m.Contains("nimation")), string.Join("\n", Check(swap.Game)));
        return;

        static List<string> Check(JsonObject game) => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).ToList();
    }

    [Fact]
    public void The_browser_knows_the_same_time() =>
        Assert.Equal(MoveTiming.GlideMs, int.Parse(Regex.Match(Browser("src/app/shared/card-moves/timing.ts"), @"GLIDE_MS = (\d+)").Groups[1].Value));

    /// <summary>A step of such a game sends the whole board: what is nothing special about a square is left out, and the browser reads it as nothing.</summary>
    [Fact]
    public void An_empty_square_is_only_its_number()
    {
        var room = Start(Code());
        room.Grid[7].Label = null;
        var grid = JsonSerializer.SerializeToNode(room.GetTransferGrid("red"), Json)!.AsArray();
        Assert.Equal("""{"id":7}""", grid[7]!.ToJsonString());
        Assert.Equal(51, (int)grid[0]!["count"]!);
        Assert.Equal("Stock", (string)grid[0]!["label"]!);
        Assert.NotNull(grid[1]!["topCard"]);
        Assert.Equal((3, 2), Spans(new GridTransferItem { SpanColumns = 3, SpanRows = 2 }));
        Assert.Equal((null, null), Spans(new GridTransferItem()));
        return;

        static (int?, int?) Spans(GridTransferItem square)
        {
            var sent = JsonSerializer.SerializeToNode(square, Json)!;
            return ((int?)sent["spanColumns"], (int?)sent["spanRows"]);
        }
    }

    private static string Browser(string file, [System.Runtime.CompilerServices.CallerFilePath] string source = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", file));
}

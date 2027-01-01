using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>
/// v0.56: steps that play at the same time, Swap Cards, peeks the others notice, what a refused card says, what a tap
/// moves before the server has answered, and dropping a card at a chosen place. The games are written in code, so what
/// the AI writes is what is tried.
/// </summary>
public class OnTheMoveTests
{
    private const int Red = -1, Blue = -2;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Cells by number: Stock 0, Middle 1, Red_hand 2, Blue_hand 3, Red_pass 4, Blue_pass 5.</summary>
    private static string Code(string rules, string moves = "", string buttons = "") => $$"""
        game("Moves")

        Red = Player("Red", sits=bottom)
        Blue = Player("Blue", sits=top)

        board(rows=2, columns=3)
        Stock = Cell(row=1, column=1, label="Stock", sees=nobody)
        Middle = Cell(row=1, column=2, label="Middle", sees=everyone, layout="row", reorder=True, take="any")
        Red_hand = Cell(row=1, column=3, label="Red hand", sees=[Red], layout="fan", take="any")
        Blue_hand = Cell(row=2, column=1, label="Blue hand", sees=[Blue], layout="fan", take="any")
        Red_pass = Cell(row=2, column=2, label="Red pass", sees=[Red])
        Blue_pass = Cell(row=2, column=3, label="Blue pass", sees=[Blue])

        deck = standard_52(starts_at=Stock)

        {{moves}}

        game.Lead = Choice("Hearts", "Diamonds", "Clubs", "Spades", start="Hearts")
        game.Picked = Cards()
        game.Number = Number(start=7, seen_by=nobody)
        game.Shown = Number(start=7)

        Seats = Table(key="Player", columns={"Player": "player", "Hand": "cell", "Pass": "cell"}, rows=[
            {"Player": Red, "Hand": Red_hand, "Pass": Red_pass},
            {"Player": Blue, "Hand": Blue_hand, "Pass": Blue_pass},
        ])

        Go = PlayerAction("Go", shown_to=[Red, Blue])
        {{buttons}}

        {{rules}}
        """;

    private static JsonObject Game(string code)
    {
        var read = CodeReader.Read(code);
        Assert.Empty(read.Problems.Select(p => p.ToString()));
        return read.Game;
    }

    private static Room Play(string code)
    {
        var room = new Room("moves") { Random = new Random(3) };
        room.AddUser(new User("red", true, "Red"));
        room.AddUser(new User("blue", false, "Blue"));
        Assert.Empty(room.LoadGame(Game(code).Deserialize<global::CreateGame>(Json)!));
        room.AssignPlayerToUser("red", Red);
        room.AssignPlayerToUser("blue", Blue);
        room.Started = true;
        return room;
    }

    private static void Deal(Room room, int cell, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var card = room.Grid[0].Cards[0];
            room.Grid[0].Cards.RemoveAt(0);
            room.Grid[cell].Cards.Add(card);
        }
    }

    private static void Press(Room room, string user = "red") =>
        room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(t => t.Name == "Go").Id, user);

    private static List<int> Ids(Room room, int cell) => room.Grid[cell].Cards.Select(c => c.Id).ToList();

    [Fact]
    public void Steps_at_the_same_time_are_one_step_on_the_table()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Moves"
                move_cards(Stock, Middle)
                with at_the_same_time():
                    move_cards(Red_hand, Blue_hand)
                    move_cards(Blue_hand, Red_hand, count=1)
                move_cards(Stock, Middle)
            """));
        Deal(room, 2, 3);
        Deal(room, 3, 3);
        Press(room);

        var steps = room.PendingMotions.Where(m => m.Kind == CardMotionKindEnum.Move).Select(m => m.Step).ToList();
        Assert.Equal(4, steps.Count);
        Assert.Equal(steps[1], steps[2]);
        Assert.Equal(3, steps.Distinct().Count());
    }

    [Fact]
    public void Every_row_of_a_block_at_the_same_time_is_one_step_and_the_rules_run_in_order()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Everybody passes"
                for seat in at_the_same_time(Seats):
                    move_cards(seat.Hand, seat.next.Pass, count=3)
            """));
        Deal(room, 2, 3);
        Deal(room, 3, 3);
        var (red, blue) = (Ids(room, 2), Ids(room, 3));
        Press(room);

        Assert.Single(room.PendingMotions.Select(m => m.Step).Distinct());
        Assert.Equal(red, Ids(room, 5));
        Assert.Equal(blue, Ids(room, 4));
        // What each viewer is told is one table after the one step
        Assert.Single(room.GetTransferSteps("red"));
    }

    /// <summary>The debugger's step back puts a copy of the run in place: the block it was in goes on as one.</summary>
    [Fact]
    public void A_step_back_keeps_a_block_at_the_same_time_together()
    {
        var run = new RunState("red", "Go") { Together = new object(), LastTogether = (new object(), "for", new object()) };
        var copy = run.Copy();
        Assert.Same(run.Together, copy.Together);
        Assert.Equal(run.LastTogether, copy.LastTogether);
    }

    [Fact]
    public void Without_the_word_every_row_is_a_step_of_its_own()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Everybody passes"
                for seat in Seats:
                    move_cards(seat.Hand, seat.next.Pass, count=3)
            """));
        Deal(room, 2, 3);
        Deal(room, 3, 3);
        Press(room);
        Assert.Equal(2, room.PendingMotions.Select(m => m.Step).Distinct().Count());
    }

    [Fact]
    public void Swapped_cards_take_each_others_very_place()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Swaps"
                swap_cards(Red_hand, Blue_hand)
                swap_cards(game.Picked, Middle)
            """));
        Deal(room, 1, 1);
        Deal(room, 2, 4);
        Deal(room, 3, 4);
        var (row, red, blue) = (Ids(room, 1), Ids(room, 2), Ids(room, 3));
        var picked = room.Variables.Single(v => v.Name == "Picked");
        room.VariableValues.Set(picked.Id, Card_Game_Engine.Engine.Variables.VariableStore.GameOwner, $"{red[2]}@2");
        Press(room);

        Assert.Equal(new[] { blue[0], red[1], row[0], red[3] }, Ids(room, 2));
        Assert.Equal(new[] { red[0], blue[1], blue[2], blue[3] }, Ids(room, 3));
        Assert.Equal(new[] { red[2] }, Ids(room, 1));
        Assert.All(room.PendingMotions, m => Assert.True(m.Swap));
        Assert.Equal(2, room.PendingMotions.Select(m => m.Step).Distinct().Count());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData(", others_notice=no", false)]
    public void The_others_see_that_somebody_looked_unless_the_maker_keeps_it_secret(string setting, bool seen)
    {
        var room = Play(Code($"""
            @when(Go)
            def go():
                "Red looks"
                change_visibility(Blue_pass, visible_to=who_did_it{setting})
            """));
        Deal(room, 5, 1);
        room.AddUser(new User("watcher", false, "Watcher"));
        Press(room);

        Assert.Contains(room.GetTransferMotions("red"), m => m.Kind == CardMotionKindEnum.Flip);
        var watcher = room.GetTransferMotions("watcher");
        Assert.Equal(seen, watcher.Any(m => m.Kind == CardMotionKindEnum.Peek));
        Assert.All(watcher, m => Assert.True(m.Card == null || m.Card.Id == 0)); // that, never what
    }

    /// <summary>Which of the hidden cards a condition picked would tell what they are: an eye on the cell, once.</summary>
    [Theory]
    [InlineData("Blue_hand, which=this.Rank > 0", 1, true)]
    [InlineData("Blue_hand", 3, false)]
    [InlineData("Blue_pass", 1, false)]
    public void Which_cards_were_looked_at_is_told_only_when_all_of_them_were(string at, int peeks, bool cellOnly)
    {
        var room = Play(Code($"""
            @when(Go)
            def go():
                "Red looks"
                change_visibility({at}, visible_to=who_did_it)
            """));
        Deal(room, 3, 3);
        Deal(room, 5, 3);
        room.AddUser(new User("watcher", false, "Watcher"));
        Press(room);
        var told = room.GetTransferMotions("watcher").Where(m => m.Kind == CardMotionKindEnum.Peek).ToList();
        Assert.Equal(peeks, told.Count);
        Assert.All(told, m => Assert.Equal(cellOnly, m.Index == null));
    }

    /// <summary>Of a pile only the top card shows: looking under it is an eye on the pile.</summary>
    [Fact]
    public void A_look_under_a_pile_is_an_eye_on_the_pile()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Red looks"
                change_visibility(Blue_pass, which=this != Blue_pass.top, visible_to=who_did_it)
            """));
        Deal(room, 5, 3);
        room.AddUser(new User("watcher", false, "Watcher"));
        Press(room);
        Assert.Null(Assert.Single(room.GetTransferMotions("watcher"), m => m.Kind == CardMotionKindEnum.Peek).Index);
    }

    [Theory]
    [InlineData("no", "0")]
    [InlineData("No", "0")]
    [InlineData("False", "0")]
    [InlineData("Yes", "1")]
    [InlineData("True", "1")]
    public void Yes_and_no_are_read_however_they_are_written(string word, string value)
    {
        var game = Game(Code($"@when(Go)\ndef go():\n    \"Looks\"\n    change_visibility(Middle, visible_to=who_did_it, others_notice={word})"));
        var set = game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray().SingleOrDefault(p => (int)p!["id"]! == (int)ActionParameterEnum.OthersNotice);
        Assert.Equal(value, (string?)set?["value"] ?? "1"); // (yes is what counts when nothing is said)
    }

    [Fact]
    public void A_choice_there_is_not_is_noticed()
    {
        var game = Game(Code("@when(Go)\ndef go():\n    \"Looks\"\n    change_visibility(Middle, visible_to=who_did_it, others_notice=no)"));
        var set = game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray().Single(p => (int)p!["id"]! == (int)ActionParameterEnum.OthersNotice)!;
        List<string> Said() => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).Where(m => m.Contains("none of its choices")).ToList();
        Assert.Empty(Said());
        set["value"] = "Never";
        Assert.Contains("\"Never\"", Assert.Single(Said()));
    }

    [Fact]
    public void One_card_of_each_side_stays_one_card()
    {
        var game = Game(Code("@when(Go)\ndef go():\n    \"Swaps\"\n    swap_cards(game.Picked, Middle, count=1)"));
        Assert.Contains("count=1", CodeWriter.Write(game));
    }

    private const string Follow = """
        hand_moves = [
            Move(allow, player_ids=[row.Player], cells=[row.Hand], each=Seats, direction=take_from,
                 when=this.Suit == game.Lead, reason=f"Play {game.Lead}"),
            Move(allow, player_ids=[row.Player], cells=[Middle], each=Seats, direction=drop_onto, visibilities=[1]),
        ]
        """;

    [Fact]
    public void A_card_that_does_not_fit_says_the_makers_words_and_only_to_who_sees_it()
    {
        var room = Play(Code("", Follow));
        Deal(room, 2, 20);
        Deal(room, 3, 20);
        room.VariableValues.Set(room.Variables.Single(v => v.Name == "Lead").Id, Card_Game_Engine.Engine.Variables.VariableStore.GameOwner,
            room.Variables.Single(v => v.Name == "Lead").Options.Single(o => o.Name == "Clubs").Id.ToString());

        var refused = Assert.Single(Refusals.For(room, Red));
        Assert.Equal("Play Clubs", refused.Text);
        Assert.Equal(room.Grid[2].Cards.Select((card, i) => (card, i)).Where(x => x.card.Suit != (int)SuitEnum.Clubs).Select(x => x.i),
            refused.Cards.Where(c => c.Cell == 2).Select(c => c.Index).Order());
        Assert.DoesNotContain(refused.Cards, c => c.Cell == 3);
    }

    [Fact]
    public void A_pick_says_why_it_does_not_take_a_card()
    {
        var room = Play(Code("", "hand_moves = nobody", """
            Lay = PlayerAction("Lay", shown_to=[row.Player], each=Seats, starts_with=click,
                picks=[Pick(game.Picked, from_cells=[row.Hand], which=this.Suit == game.Lead, reason="Follow suit")])
            """));
        Deal(room, 2, 20);
        var refused = Assert.Single(Refusals.For(room, Red));
        Assert.Equal("Follow suit", refused.Text);
        Assert.Equal(room.Grid[2].Cards.Count(c => c.Suit != (int)SuitEnum.Hearts), refused.Cards.Count);
    }

    /// <summary>A reason that speaks of the card itself is kept from who can't see it; the others are read as they are.</summary>
    [Theory]
    [InlineData("reason=f\"No {this.Name}\"", false)]
    [InlineData("reason=\"Not now\"", true)]
    public void A_reason_never_names_a_hidden_card(string reason, bool told)
    {
        var room = Play(Code("", $"""
            hand_moves = [
                Move(allow, player_ids=[Red], cells=[Blue_hand], direction=take_from, when=this.Rank == 20, {reason}),
                Move(allow, player_ids=[Red], cells=[Middle], direction=drop_onto, visibilities=[1]),
            ]
            """));
        Deal(room, 3, 2);
        var card = room.Grid[3].Cards[0];
        var why = MovePermissionEngine.Reasons(room, Red)!.Invoke(room.Grid[3], card);
        Assert.Equal(told, why == "Not now");
        Assert.DoesNotContain(card.Name, why ?? "");
    }

    /// <summary>What pressing Go would move first, as Red's own screen is told before anything is pressed.</summary>
    private static EarlyMove? Early(string steps, Action<Room>? first = null)
    {
        var room = Play(Code($"""
            @when(Go)
            def go():
                "Tries"
                {steps}
            """));
        Deal(room, 2, 3);
        Deal(room, 3, 3);
        Deal(room, 5, 2);
        first?.Invoke(room);
        var before = JsonSerializer.Serialize(room.GetTransferGrid("red"));
        var moment = Rehearsal.Of(room, "red")!;
        var found = room.Rehearsal.For(moment, Red, null, () => false, int.MaxValue);
        Assert.Equal(before, JsonSerializer.Serialize(room.GetTransferGrid("red"))); // a try changes nothing
        Assert.Empty(room.PendingMotions);
        return found.SingleOrDefault(m => m.ActionId == room.ManualTriggers.Single(t => t.Name == "Go").Id);
    }

    [Fact]
    public void A_button_that_draws_a_card_moves_it_before_the_answer() =>
        Assert.Equal(new CardWay(0, 0, 2), Assert.Single(Early("move_cards(Stock, Red_hand)")!.Cards));

    [Fact]
    public void Me_is_the_player_who_taps() =>
        Assert.Equal(new CardWay(0, 0, 2), Assert.Single(Early("move_cards(Stock, me.Hand)")!.Cards));

    /// <summary>"You lied!": where the pile goes would tell what the card is, and so would saying nothing only when it is true.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void What_a_hidden_card_decides_is_never_told_whichever_card_it_is(int rank) =>
        Assert.Null(Early("if Blue_pass.top.Rank == 5:\n        move_cards(Blue_pass, Red_hand)\n    else:\n        move_cards(Blue_pass, Blue_hand)",
            room => (room.Grid[5].Cards[0], room.Grid[0].Cards[3]) = (room.Grid[0].Cards.First(c => c.FaceValue == rank), room.Grid[5].Cards[0])));

    [Fact]
    public void What_a_variable_decides_is_told_only_to_who_reads_it()
    {
        const string steps = "if game.{0} > 5:\n        move_cards(Stock, Middle)\n    else:\n        move_cards(Stock, Red_hand)";
        Assert.Null(Early(string.Format(steps, "Number")));
        Assert.Equal(new CardWay(0, 0, 1), Assert.Single(Early(string.Format(steps, "Shown"))!.Cards));
        // What the tap sets by itself is no secret
        Assert.Equal(new CardWay(0, 0, 1), Assert.Single(Early("game.Number = 9\n    " + string.Format(steps, "Number"))!.Cards));
    }

    /// <summary>That a button is shown while a value isn't this one doesn't say which it is; that it is this one does.</summary>
    [Theory]
    [InlineData("game.Number == 7", true)]
    [InlineData("not game.Number == 3", false)]
    [InlineData("not game.Secret", true)]
    public void A_shown_button_tells_a_value_only_when_it_names_it(string shown, bool told)
    {
        var value = shown.Contains("Secret") ? "game.Secret" : "game.Number > 5";
        var room = Play(Code($"""
            @when(Try)
            def tries():
                "Tries"
                if {value}:
                    move_cards(Stock, Middle)
                else:
                    move_cards(Stock, Red_hand)
            """, "", $"""
            game.Secret = YesNo(No, seen_by=nobody)
            Try = PlayerAction("Try", shown_to=[Red], shown_when={shown})
            """));
        var early = room.Rehearsal.For(Rehearsal.Of(room, "red")!, Red, null, () => false, int.MaxValue);
        Assert.Equal(told, early.Any(m => m.Cards.Count > 0));
    }

    /// <summary>What the cards are worth hangs on an option chosen before the game: the try works with the same values.</summary>
    [Theory]
    [InlineData("Yes", 1)]
    [InlineData("No", 2)]
    public void A_try_knows_what_the_cards_are_worth_in_this_game(string option, int to)
    {
        var game = Game(Code("""
            @when(Go)
            def go():
                "Tries"
                if Middle.top.Worth > 5:
                    move_cards(Stock, Middle)
                else:
                    move_cards(Stock, Red_hand)
            """, "", """
            game.Strong = YesNo(No, ask_at_start=True)
            card.Worth = Number(9 if game.Strong else 1)
            """));
        var room = new Room("moves") { Random = new Random(3) };
        room.AddUser(new User("red", true, "Red"));
        Assert.Empty(room.LoadGame(game.Deserialize<global::CreateGame>(Json)!));
        room.AssignPlayerToUser("red", Red);
        Assert.Null(room.SetOption(room.Variables.Single(v => v.Name == "Strong").Id, option));
        room.Restart();
        room.Started = true;
        Deal(room, 1, 1);
        var early = room.Rehearsal.For(Rehearsal.Of(room, "red")!, Red, null, () => false, int.MaxValue);
        Assert.Equal(to, early.Single(m => m.Cards.Count > 0).Cards.Single().To);
    }

    /// <summary>A second pick among the other's hidden cards that doesn't light up: where it would fit isn't told either.</summary>
    [Theory]
    [InlineData("which=this.Rank == 5, glow=False", false)]
    [InlineData("glow=False", true)]
    public void Where_a_card_may_be_dropped_gives_no_hidden_card_away(string second, bool told)
    {
        var room = Play(Code("", "hand_moves = nobody", $"""
            game.Other = Cards()
            Hit = PlayerAction("Hit", shown_to=[Red], starts_with=click,
                picks=[Pick(game.Picked, from_cells=[Red_hand]), Pick(game.Other, from_cells=[Blue_hand], {second})])
            """));
        Deal(room, 2, 2);
        Deal(room, 3, 20);
        var early = room.Rehearsal.For(Rehearsal.Of(room, "red")!, Red, null, () => false, int.MaxValue);
        Assert.Equal(told ? 40 : 0, early.Sum(e => e.Drops.Count));
        Assert.All(early.SelectMany(e => e.Drops), drop => Assert.False(drop.Shown));
    }

    /// <summary>Shown big or picked up on the way: a card two hands give together is seen by who saw it there, not by the other.</summary>
    [Theory]
    [InlineData("[Red_hand, Blue_hand]", "shown_big", 2)]
    [InlineData("[Red_hand, Blue_hand]", "picks_up", 2)]
    [InlineData("[Red_hand, Middle]", "shown_big", 2)]
    [InlineData("[Red_hand, Middle]", "picks_up", 1)] // the one that goes round passes over the open table, the other is taken along
    [InlineData("[Middle, Red_hand]", "picks_up", 2)] // the open card goes round
    public void A_card_on_its_way_shows_its_face_to_who_may_see_it(string from, string travels, int hiddenFromBlue)
    {
        var room = Play(Code($"""
            @when(Go)
            def go():
                "Collects"
                move_cards({from}, Stock, count=all, travels={travels})
            """));
        Deal(room, 1, 2);
        Deal(room, 2, 2);
        Deal(room, 3, 2);
        Press(room);
        var red = room.PendingMotions.Single(m => m.From == 2).CardIds;
        var told = room.GetTransferMotions("blue").Where(m => m.From == 2).SelectMany(m => m.Faces!).ToList();
        Assert.Equal(red.Count, told.Count);
        Assert.Equal(hiddenFromBlue, told.Count(face => face.Id == 0));
        Assert.DoesNotContain(room.GetTransferMotions("red").Where(m => m.From == 3).SelectMany(m => m.Faces!), face => face.Id != 0);
    }

    /// <summary>Of an open pile everybody sees the top card only: one taken from under it doesn't show its face on the way to a hand.</summary>
    [Theory]
    [InlineData("shown_big")]
    [InlineData("picks_up")]
    public void A_card_from_under_the_top_one_is_not_shown_on_its_way(string travels)
    {
        var room = Play(Code($"""
            @when(Go)
            def go():
                "Takes the third card"
                move_cards(game.Picked, Red_hand, travels={travels})
            """).Replace("layout=\"row\", reorder=True, take=\"any\")", "take=\"any\")"));
        Deal(room, 1, 4);
        room.AddUser(new User("watcher", false, "Watcher"));
        var (top, third) = (Ids(room, 1)[0], Ids(room, 1)[2]);
        foreach (var (card, told) in new[] { (third, false), (top, true) })
        {
            room.PendingMotions.Clear();
            room.VariableValues.Set(room.Variables.Single(v => v.Name == "Picked").Id, 0, $"{card}@1");
            Press(room);
            Assert.All(new[] { "blue", "watcher" }, who => Assert.Equal(told, room.GetTransferMotions(who).Single(m => m.From == 1).Faces!.Single().Id != 0));
            Assert.Equal(card, room.GetTransferMotions("red").Single(m => m.From == 1).Card!.Id);
        }
    }

    /// <summary>A whole pile turned over: nobody is told which cards lie under its top card, before or after.</summary>
    [Fact]
    public void A_pile_turned_over_tells_only_its_top_card()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "The pile turns"
                change_visibility(Stock, visible_to=everyone)
            """));
        Press(room);
        var told = room.GetTransferMotions("blue").Where(m => m.Kind == CardMotionKindEnum.Flip).ToList();
        Assert.Equal(52, told.Count);
        Assert.Equal(room.Grid[0].Cards[0].Id, Assert.Single(told, m => m.Card != null).Card!.Id);
    }

    /// <summary>The cards of a pick lie in several cells: the first one picked goes round, and the table is told which it is.</summary>
    [Fact]
    public void The_first_card_picks_up_the_others_also_when_they_were_picked()
    {
        var room = Play(Code("""
            @when(Go)
            def go():
                "Collects"
                move_cards(game.Picked, Stock, travels=picks_up)
            """));
        Deal(room, 1, 2);
        Deal(room, 2, 3);
        var (row, red) = (Ids(room, 1), Ids(room, 2));
        room.VariableValues.Set(room.Variables.Single(v => v.Name == "Picked").Id, Card_Game_Engine.Engine.Variables.VariableStore.GameOwner,
            $"{red[1]}@2,{row[0]}@1,{row[1]}@1,{red[2]}@2");
        Press(room);
        var motions = room.GetTransferMotions("blue");
        var picker = Assert.Single(motions, m => m.Picker != null);
        Assert.Equal(red[1], picker.Faces![picker.Picker!.Value].Id);
        Assert.Equal(0, motions.Where(m => m.From == 2 && m != picker).SelectMany(m => m.Faces!).Max(face => face.Id));
        Assert.All(motions.Where(m => m.From == 1).SelectMany(m => m.Faces!), face => Assert.NotEqual(0, face.Id));
    }

    [Theory]
    [InlineData("shuffle(Stock); move_cards(Stock, Red_hand)")] // chance decides
    [InlineData("game.Number = Stock.top.Rank; if game.Number > 5:;     move_cards(Stock, Red_hand); else:;     move_cards(Stock, Middle)")] // what a hidden card is, by way of a value
    [InlineData("if Stock.top.Rank > 5:;     game.Lead = \"Clubs\";     move_cards(Stock, Middle); else:;     game.Lead = \"Clubs\";     move_cards(Stock, Red_hand)")]
    [InlineData("sort_cards(Blue_hand, by=this.Rank); move_cards(Blue_hand, Middle)")]
    [InlineData("move_cards(Blue_hand, Middle, which=this.Rank > 7)")] // it would show which cards Blue holds
    [InlineData("game.Lead = Stock.top.Suit")] // nothing moves
    public void What_hangs_on_chance_or_on_hidden_cards_does_not_start_early(string steps)
    {
        var early = Early(steps.Replace("; ", "\n    "));
        Assert.True(early == null || early.Cards.Count == 0, JsonSerializer.Serialize(early));
    }

    [Fact]
    public void A_dragged_card_lies_where_it_was_dropped()
    {
        var room = Play(Code("", Follow));
        Deal(room, 1, 3);
        Deal(room, 2, 20);
        var row = Ids(room, 1);
        var place = room.Grid[2].Cards.FindIndex(c => c.Suit == (int)SuitEnum.Hearts);
        var card = room.Grid[2].Cards[place];
        room.RuleService.ProcessActions(new() { BotService.HandMove(2, 1, 1, card.Id, 1) }, "red");
        Assert.Equal(new[] { row[0], card.Id, row[1], row[2] }, Ids(room, 1));
    }

    [Fact]
    public void Code_and_file_say_the_same_both_ways()
    {
        var code = Code("""
            @when(Go)
            def go():
                "Moves"
                with at_the_same_time():
                    move_cards(Stock, Middle, leaves=burns, travels=picks_up, lands=slams_down)
                    swap_cards(Red_hand, Blue_hand, count=2)
                for seat in at_the_same_time(Seats.where(lambda seat: seat.Player == Red)):
                    move_cards(seat.Hand, seat.next.Pass)
                change_visibility(Middle, visible_to=who_did_it, others_notice=no)
            """, Follow);
        var game = Game(code);
        var actions = game["rules"]![0]!["actions"]!.AsArray();
        Assert.True((bool)actions[0]!["atOnce"]!);
        Assert.Null(actions[0]!["each"]);
        Assert.True((bool)actions[1]!["atOnce"]!);
        Assert.Equal("Seats", (string)actions[1]!["each"]!);
        Assert.Equal("Play {game.Lead}", (string)game["permissions"]!["entries"]![0]!["reason"]!);

        var written = CodeWriter.Write(game);
        Assert.Contains("with at_the_same_time():", written);
        Assert.Contains("for seat in at_the_same_time(Seats.where(lambda seat: seat.Player == Red)):", written);
        Assert.Contains("leaves=burns, travels=picks_up, lands=slams_down", written);
        Assert.Contains("others_notice=no", written);
        Assert.Contains("reason=f\"Play {game.Lead}\"", written);
        var again = CodeReader.Read(written);
        Assert.Empty(again.Problems);
        Assert.Equal(game["rules"]!.ToJsonString(), again.Game["rules"]!.ToJsonString());
        Assert.Equal(game["permissions"]!.ToJsonString(), again.Game["permissions"]!.ToJsonString());
    }

    [Fact]
    public void A_condition_on_a_part_without_rows_is_an_if_in_code()
    {
        var game = Game(Code("""
            @when(Go)
            def go():
                "Moves"
                with at_the_same_time():
                    move_cards(Stock, Middle)
            """));
        game["rules"]![0]!["actions"]![0]!["where"] = "game.Shown > 5";
        Assert.Contains(GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!), c => c.Message.Contains("has a where, but no rows"));
        var written = CodeWriter.Write(game);
        Assert.Contains("    if game.Shown > 5:\n        with at_the_same_time():\n            move_cards(", written.Replace("\r", ""));
        Assert.Empty(CodeReader.Read(written).Problems);
    }

    [Theory]
    [InlineData("with something():\n        move_cards(Stock, Middle)")]
    [InlineData("for seat in at_the_same_time():\n        move_cards(Stock, Middle)")]
    public void Another_with_is_refused_with_the_right_words(string step)
    {
        var read = CodeReader.Read(Code($"@when(Go)\ndef go():\n    \"Moves\"\n    {step}"));
        Assert.Contains(read.Problems, p => p.Message.Contains("at_the_same_time"));
    }

    private static List<string> Checks(string rules, string moves = "") =>
        GameChecker.Check(Game(Code(rules, moves)).Deserialize<global::CreateGame>(Json)!).Select(c => c.Message).ToList();

    [Fact]
    public void The_checker_says_what_cannot_play_together()
    {
        var bad = Checks("""
            @when(Go)
            def go():
                "Moves"
                with at_the_same_time():
                    move_cards(Stock, Middle)
                    move_cards(Middle, Red_hand)
            """);
        Assert.Contains(bad, m => m.Contains("at the same time") && m.Contains("\"Middle\""));

        var good = Checks("""
            @when(Go)
            def go():
                "Moves"
                for seat in at_the_same_time(Seats):
                    move_cards(seat.Hand, seat.next.Pass)
            """);
        Assert.DoesNotContain(good, m => m.Contains("at the same time"));
        Assert.Contains(Checks("""
            @when(Go)
            def go():
                "Swaps"
                swap_cards(Middle, Middle)
            """), m => m.Contains("Swap Cards has 1 on both sides"));
    }

    [Fact]
    public void The_checker_says_when_nobody_reads_a_reason()
    {
        Assert.DoesNotContain(Checks("", Follow), m => m.Contains("nobody ever reads"));
        Assert.Contains(Checks("", Follow.Replace("when=this.Suit == game.Lead, ", "")), m => m.Contains("nobody ever reads"));
        Assert.Contains(Checks("", Follow.Replace("{game.Lead}", "{game.Leed}")), m => m.Contains("Leed"));
    }

    [Fact]
    public void A_way_to_play_can_change_looks_same_time_and_words()
    {
        var game = Game(Code("""
            @when(Go)
            def go():
                "Moves"
                for seat in Seats:
                    move_cards(seat.Hand, seat.next.Pass)
            """, Follow));
        var other = Game(Code("""
            @when(Go)
            def go():
                "Moves"
                for seat in at_the_same_time(Seats):
                    move_cards(seat.Hand, seat.next.Pass, leaves=burns)
            """, Follow.Replace("Play {", "Now {")));
        var changes = VariantMerge.Diff(game, other);
        game = changes.Game; // (its rules have ids now)
        game["variants"] = new JsonArray(new JsonObject { ["id"] = "v", ["name"] = "V", ["changes"] = changes.Changes!.DeepClone() });
        var made = VariantMerge.Resolve(game, "v");
        Assert.Empty(made.Problems);
        Assert.Contains("\"atOnce\":true", made.Game!["rules"]!.ToJsonString());
        Assert.Contains("Now {game.Lead}", made.Game["permissions"]!.ToJsonString());
        Assert.Contains("\"value\":\"3\"", made.Game["rules"]!.ToJsonString());
    }
}

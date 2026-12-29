using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Boards;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.61: the last card of a messy pile lies in the middle, or anywhere in its cell: at one spot for everybody.</summary>
public class LastCardTests
{
    private const string Code = """
        game("Spots")
        Ann = Player("Ann")
        Ben = Player("Ben")

        board(rows=1, columns=6)
        Stock = Cell(row=1, column=1, sees=everyone)
        Field = Cell(row=1, column=2, wide=2, sees=everyone, layout="scatter", last_card="anywhere")
        Dark = Cell(row=1, column=4, sees=nobody, layout="scatter", last_card="anywhere")
        Usual = Cell(row=1, column=5, sees=everyone, layout="scatter")
        Away = Cell(row=1, column=6, sees=everyone)

        deck = Deck([Card("2", "Hearts"), Card("3", "Hearts"), Card("4", "Hearts"), Card("5", "Hearts"), Card("6", "Hearts"), Card("7", "Hearts")], starts_at=Stock)

        Lay = PlayerAction("One card to the field")
        Hide = PlayerAction("One card to the dark")
        Lay_as_usual = PlayerAction("One card to the usual pile")
        Take = PlayerAction("The last card of the field goes away")
        Bring = PlayerAction("And comes back")
        Low_first = PlayerAction("Sorts the field, the highest on top")
        High_first = PlayerAction("Sorts the field, the lowest on top")
        Sort_the_dark = PlayerAction("Sorts the dark")
        Shuffle_the_dark = PlayerAction("Shuffles the dark")

        @when(Lay)
        def lays():
            "One more"
            move_cards(Stock, Field)

        @when(Hide)
        def hides():
            "One more"
            move_cards(Stock, Dark)

        @when(Lay_as_usual)
        def lays_as_usual():
            "One more"
            move_cards(Stock, Usual)

        @when(Take)
        def takes():
            "Gone"
            move_cards(Field, Away)

        @when(Bring)
        def brings():
            "Back"
            move_cards(Away, Field)

        @when(Low_first)
        def low_first():
            "The highest on top"
            sort_cards(Field, this.Rank)

        @when(High_first)
        def high_first():
            "The lowest on top"
            sort_cards(Field, this.Rank, direction=high_to_low)

        @when(Sort_the_dark)
        def sorts_the_dark():
            "In order"
            sort_cards(Dark, this.Rank)

        @when(Shuffle_the_dark)
        def shuffles_the_dark():
            "Shuffled"
            shuffle(Dark)
        """;

    private const int Field = 1, Dark = 3, Usual = 4;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static global::CreateGame File(string code)
    {
        var read = CodeReader.Read(code);
        Assert.True(read.Problems.Count == 0, string.Join("\n", read.Problems.Select(p => p.ToString())));
        return read.Game!.Deserialize<global::CreateGame>(Json)!;
    }

    private static Room Table(string code = Code)
    {
        var room = new Room("spots") { Random = new Random(7) };
        foreach (var user in new[] { "ann", "ben", "watcher" }) room.AddUser(new User(user, user == "ann", user));
        room.LoadGame(File(code));
        room.AssignPlayerToUser("ann", room.Players[0].Id);
        room.AssignPlayerToUser("ben", room.Players[1].Id);
        room.RuleService.FireTriggerIfFound(0);
        return room;
    }

    private static void Press(Room room, params string[] buttons)
    {
        foreach (var name in buttons) room.RuleService.FireTriggerIfFound(room.ManualTriggers.Single(b => b.Name == name.Replace('_', ' ')).Id, "ann");
    }

    /// <summary>Where a cell's cards lie as someone is told, the last one first.</summary>
    private static List<CardSpot?> Spots(Room room, int cell, string viewer = "ann") => room.GetTransferGrid(viewer)[cell].Cards!.Select(c => c.At).ToList();

    [Fact]
    public void In_the_middle_nothing_is_told()
    {
        var room = Table();
        Press(room, "Lay_as_usual", "Lay_as_usual");
        var cell = room.GetTransferGrid("ann")[Usual];
        Assert.Equal(2, cell.Cards!.Count);
        Assert.Null(cell.LastCard);
        var told = JsonSerializer.Serialize(cell, Json);
        Assert.DoesNotContain("\"at\"", told);
        Assert.DoesNotContain("lastCard", told);
    }

    [Fact]
    public void Everybody_sees_the_card_at_the_same_spot_until_another_one_comes()
    {
        var room = Table();
        Press(room, "Lay");
        Assert.Equal("anywhere", room.GetTransferGrid("watcher")[Field].LastCard);
        var first = Spots(room, Field).Single();
        Assert.NotNull(first);
        Assert.All(new[] { first.Value.X, first.Value.Y }, share => Assert.InRange(share, 0, 1));
        Assert.All(new[] { "ann", "ben", "watcher", "ann" }, viewer => Assert.Equal(first, Spots(room, Field, viewer).Single()));

        // Something else happens on the table: it stays. Another card lands: that one lies somewhere else, the first stays under it
        Press(room, "Lay_as_usual");
        Assert.Equal(first, Spots(room, Field).Single());
        Press(room, "Lay");
        var now = Spots(room, Field);
        Assert.Equal(first, now[1]);
        Assert.NotEqual(first, now[0]);
        Assert.Equal(now, Spots(room, Field, "ben"));
    }

    [Fact]
    public void A_card_that_becomes_the_last_one_again_lies_somewhere_else()
    {
        var room = Table();
        Press(room, "Lay", "Lay");
        var (top, under) = (Spots(room, Field)[0], Spots(room, Field)[1]);
        Press(room, "Take");
        Assert.NotEqual(under, Spots(room, Field).Single());
        Press(room, "Bring");
        Assert.NotEqual(top, Spots(room, Field)[0]);
    }

    [Fact]
    public void Sorting_moves_only_the_card_that_comes_to_the_top()
    {
        var room = Table();
        Press(room, "Lay", "Lay", "Lay", "Low_first");
        var before = room.GetTransferGrid("ann")[Field].Cards!;
        Press(room, "Low_first"); // the same one stays the last
        Assert.Equal(before.Select(c => (c.Id, c.At)), room.GetTransferGrid("ann")[Field].Cards!.Select(c => (c.Id, c.At)));
        Press(room, "High_first");
        var after = room.GetTransferGrid("ann")[Field].Cards!;
        Assert.NotEqual(before[0].Id, after[0].Id);
        Assert.NotEqual(before.Single(c => c.Id == after[0].Id).At, after[0].At);
        foreach (var card in after.Skip(1)) Assert.Equal(before.Single(c => c.Id == card.Id).At, card.At);
    }

    [Fact]
    public void An_undo_brings_the_same_spots_back()
    {
        var room = Table();
        Press(room, "Lay", "Lay");
        var (was, spots) = (GameState.Capture(room), Spots(room, Field));
        Press(room, "Take", "Lay");
        Assert.NotEqual(spots, Spots(room, Field));
        was.Restore(room);
        Assert.Equal(spots, Spots(room, Field));
        Press(room, "Lay");
        was.Restore(room); // (what was saved never changed)
        Assert.Equal(spots, Spots(room, Field));
    }

    [Fact]
    public void Cards_nobody_sees_all_get_new_spots_when_they_are_put_in_order()
    {
        var room = Table();
        Press(room, "Hide", "Hide", "Hide", "Sort_the_dark");
        var order = room.Grid[Dark].Cards.Select(c => c.Id).ToList();
        var before = Spots(room, Dark);
        Assert.All(room.GetTransferGrid("ann")[Dark].Cards!, card => Assert.Equal(0, card.Id));

        // The order is what it was, but no spot says so
        Press(room, "Sort_the_dark");
        Assert.Equal(order, room.Grid[Dark].Cards.Select(c => c.Id));
        Assert.Empty(before.Intersect(Spots(room, Dark)));
        before = Spots(room, Dark);
        Press(room, "Shuffle_the_dark");
        Assert.Empty(before.Intersect(Spots(room, Dark)));
        Assert.Equal(Spots(room, Dark), Spots(room, Dark, "watcher"));
    }

    [Fact]
    public void Each_step_of_an_update_has_the_spots_and_the_games_own_luck_stays_as_it_was()
    {
        var room = Table();
        room.Table.Sent();
        Press(room, "Lay");
        var step = room.GetTransferSteps("ben").Single(s => s.Cells.Any(c => c.Id == Field));
        Assert.Equal(Spots(room, Field), step.Cells.Single(c => c.Id == Field).Cards!.Select(c => c.At));
        Assert.Equal(new Random(7).Next(), room.Random.Next());
    }

    /// <summary>Cards nobody sees until they light up (a target to hit): a clock that waits for cards on the move must not wait for them.</summary>
    private const string Lights = """
        game("Lights")
        Ann = Player("Ann")

        board(rows=1, columns=2)
        Field = Cell(row=1, column=1, wide=2, sees=everyone, layout="scatter", last_card="anywhere")

        card_columns(rank=Column("Number", options=[Option("One", number=1), Option("Two", number=2), Option("Three", number=3)]), suit=Column("Kind", options=[Option("Lamp", number=1)]), color=Column(off=True))
        deck = Deck([Card("One", "Lamp"), Card("Two", "Lamp"), Card("Three", "Lamp")], starts_at=Field)
        pictures(behind="none", show_name=False)
        card.Light = Number(0)
        on_card(this.Light, look=hue, when=this.Light > 0, travel=instant, duration=0)

        Low = PlayerAction("The highest on top")
        High = PlayerAction("The lowest on top")
        All_on = PlayerAction("All are seen")

        @when(Low)
        def low():
            "Sorted, and the last one lights up"
            with at_the_same_time():
                sort_cards(Field, this.Number)
                set_variable(card.Light, at_positions=Field, value=1 * (this.Number == 3))

        @when(High)
        def high():
            "Sorted, and the last one lights up"
            with at_the_same_time():
                sort_cards(Field, this.Number, direction=high_to_low)
                set_variable(card.Light, at_positions=Field, value=1 * (this.Number == 1))

        @when(All_on)
        def all_on():
            "All of them"
            set_variable(card.Light, at_positions=Field, value=1)
        """;

    [Fact]
    public void Cards_nobody_sees_change_their_order_in_no_time()
    {
        var room = new Room("lights") { Random = new Random(7) };
        room.AddUser(new User("ann", true, "Ann"));
        room.LoadGame(File(Lights));
        room.AssignPlayerToUser("ann", room.Players[0].Id);
        room.RuleService.FireTriggerIfFound(0);
        double Time(string button)
        {
            room.Table.Sent();
            Press(room, button);
            return MotionTiming.EstimateMs(new(), room.GetTransferSteps("ann"), null);
        }

        // One light goes out and another card, now the last one, lights up: nothing on the table to wait for
        Assert.Equal((0, 0), (Time("Low"), Time("High")));
        Assert.Equal(1, room.GetTransferGrid("ann")[Field - 1].Cards!.Count(c => !c.ShowsNothing(room.Pictures)));
        Assert.Equal(0, Time("All_on"));
        Assert.Equal(MotionTiming.SortMs, Time("Low")); // all three were seen: this one is watched
    }

    [Fact]
    public void The_code_form_keeps_it_and_the_checker_knows_where_it_belongs()
    {
        var file = File(Code);
        Assert.Equal("anywhere", file.Grid[Field].LastCard);
        Assert.Contains("layout=\"scatter\", last_card=\"anywhere\"", CodeWriter.Write(CodeReader.Read(Code).Game!));

        List<string> Told(string code) => GameChecker.Check(File(code)).Select(c => $"{c.Severity} {c.Message}").Where(m => m.Contains("last card") || m.Contains("lastCard")).ToList();
        Assert.Empty(Told(Code));
        var code = Code.ReplaceLineEndings("\n"); // (a checkout on Windows may write this file with others)
        Assert.Contains("only the layout scatter", Assert.Single(Told(code.Replace("layout=\"scatter\", last_card=\"anywhere\")\nDark", "last_card=\"anywhere\")\nDark"))));
        Assert.Contains("it can be middle or anywhere", Assert.Single(Told(code.Replace("last_card=\"anywhere\")\nDark", "last_card=\"left\")\nDark"))));
    }

    /// <summary>The cell moves, a way to play sets it alone, the board gets another look: the choice goes along, and goes where it has no meaning.</summary>
    [Fact]
    public void It_goes_along_when_the_board_changes()
    {
        JsonObject Board(string field) => (JsonObject)JsonNode.Parse($$"""
            {"width": 3, "height": 1, "startingPosition": 2, "startingDeck": [], "players": [{"id": -1, "role": "Ann", "perspective": 0}],
             "grid": {"0": {"id": 0, "visibility": 2, "visibleTo": [], "visibleToTeams": [], "label": "Field", "layout": "scatter"{{field}} } } }
            """)!;
        var thrown = Board(", \"lastCard\": \"anywhere\"");
        string? Said(JsonNode? game, string cell = "0") => game!["grid"]![cell]?["lastCard"]?.ToString();

        Assert.Equal("anywhere", Said(CellMoves.Apply((JsonObject)thrown.DeepClone(), new Dictionary<int, int> { [0] = 1, [1] = 0 }).Game, "1"));

        var way = VariantMerge.Diff(Board(""), thrown).Changes;
        Assert.Contains("lastCard", way.ToJsonString());
        Assert.Equal("anywhere", Said(VariantMerge.Apply(Board(""), way).Game));

        Assert.Equal("anywhere", Said(BoardChanges.Apply((JsonObject)thrown.DeepClone(), JsonNode.Parse("""{"cells": [{"cell": "Field", "wide": 2}]}""")).Board));
        Assert.Null(Said(BoardChanges.Apply((JsonObject)thrown.DeepClone(), JsonNode.Parse("""{"cells": [{"cell": "Field", "cards": "fan"}]}""")).Board));
    }

    private const string Tapping = """

        game.Touched = Cards(seen_by=nobody)
        game.Place = Cell(seen_by=nobody)
        Touch = PlayerAction("Click a card of the field", shown_to=[Ann], starts_with=click, picks=[Pick(game.Touched, from_cells=[Field], which=this.Rank > 2)])
        Beside = PlayerAction("Click beside it", shown_to=[Ann], starts_with=click, picks=[Pick(game.Place, from_cells=[Field, Away])])
        """;

    [Fact]
    public void A_click_beside_the_cards_or_on_an_empty_cell_can_start_an_action_too()
    {
        var code = Code + Tapping + """


            @when(Touch)
            def touched():
                "The card goes away"
                move_cards(game.Touched, Away)

            @when(Beside)
            def beside():
                "One lands where the click was"
                move_cards(Stock, game.Place)
            """;
        Assert.DoesNotContain(GameChecker.Check(File(code)), c => c.Severity == CheckSeverityEnum.Error);
        var room = Table(code);
        int ann = room.Players[0].Id, touch = room.ManualTriggers.Single(b => b.Name == "Touch").Id, beside = room.ManualTriggers.Single(b => b.Name == "Beside").Id;
        string Clicked(int cell, int? index) => PickEngine.Click(room, ann, cell, index, null, null, false) is { Outcome: PickOutcomeEnum.Done } done ? done.Action!.Name : "nothing";

        // Both cells are empty: only the action that takes a cell can start
        var starts = PickEngine.View(room, ann)!.Starts;
        Assert.Equal((beside, 0), (Assert.Single(starts).ActionId, starts[0].Cards.Count));
        Assert.Equal(new[] { Field, 5 }, starts[0].Cells);
        Assert.Equal(("Beside", "nothing"), (Clicked(Field, null), Clicked(Usual, null)));

        // The 2 is no card for Touch, so a click on it is one on its cell; the 3 is, and it comes first
        Press(room, "Lay");
        Assert.Equal("2", CardName(room.Grid[Field].Cards[0]));
        Assert.Equal("Beside", Clicked(Field, 0));
        Press(room, "Lay");
        Assert.Equal(("Touch", "Beside", "Beside"), (Clicked(Field, 0), Clicked(Field, 1), Clicked(Field, null)));
        Assert.Equal(new[] { touch, beside }, PickEngine.View(room, ann)!.Starts.Select(s => s.ActionId));
        Assert.Null(PickEngine.View(room, room.Players[1].Id)!.Starts.FirstOrDefault());
    }

    private static string CardName(Card card) => card.Name.Split(' ')[0];
}

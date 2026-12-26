using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Tests.Effects;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Variables;

/// <summary>v0.59: Ask with cards ("choose one"): the answer is one of the cards; a hidden one stays hidden.</summary>
public class CardChoiceTests
{
    private static Action Ask(string cards, params (P, string)[] more) =>
        EffectTests.Do(ActionEnum.Ask, new (P, string)[] { (P.Variable, "4"), (P.Cards, cards), (P.Player, "Seat 1") }.Concat(more).ToArray());

    private static Action ToTable => EffectTests.Do(ActionEnum.MoveCard, (P.FromPosition, "game.Attacker"), (P.ToPosition, "2"));

    /// <summary>Two cards in seat 2's hand, one in seat 1's, one on the table; people sit on both seats.</summary>
    private static Room Table()
    {
        var room = new TestGame(EffectTests.Small).Room;
        room.Started = true;
        void Lay(int to, int count)
        {
            room.Grid[to].Cards.AddRange(room.Grid[3].Cards.Take(count));
            room.Grid[3].Cards.RemoveRange(0, count);
        }
        Lay(2, 1); Lay(1, 2); Lay(0, 1);
        return room;
    }

    private static string? Chosen(Room room) => room.VariableValues.Get(4, VariableStore.GameOwner);

    [Fact]
    public void The_rules_wait_and_go_on_with_the_card_that_was_chosen()
    {
        var room = Table();
        var second = room.Grid[1].Cards[1].Id;
        room.RuleService.ProcessActions(new() { Ask("1"), ToTable });
        Assert.Equal(new List<int> { -1 }, room.RuleService.Asking!.Waiting);
        Assert.Single(room.Grid[2].Cards);
        Assert.NotNull(room.RuleService.Answer(-1, "3"));
        Assert.NotNull(room.RuleService.Answer(-1, second.ToString() + "@1"));
        Assert.NotNull(room.RuleService.Answer(-2, "1"));
        Assert.Null(room.RuleService.Answer(-1, "2"));
        Assert.Null(room.RuleService.Asking);
        Assert.Contains(room.Grid[2].Cards, c => c.Id == second);
        Assert.Single(room.Grid[1].Cards);
    }

    [Fact]
    public void Nobody_is_asked_when_there_is_no_card()
    {
        var room = Table();
        room.VariableValues.Set(4, VariableStore.GameOwner, CardLists.Store(new[] { new Card_Game_Engine.Engine.Picks.PickedCard(room.Grid[2].Cards[0].Id, 2) }));
        room.RuleService.ProcessActions(new() { Ask("3") });
        Assert.Null(room.RuleService.Asking);
        Assert.Equal("", Chosen(room));
    }

    [Fact]
    public void Only_who_may_see_a_card_gets_its_face()
    {
        var room = Table();
        var faces = room.Grid[1].Cards.Select(c => c.Id).ToList();
        room.RuleService.ProcessActions(new() { Ask("1, 2") });
        List<OfferedCardView> Seen(int? viewer) => CardChoice.View(room, room.RuleService.Asking!, viewer)!;
        Assert.Equal(new[] { false, false, true }, Seen(-1).Select(c => c.Card.IsFaceUp));
        Assert.Equal(new[] { false, false, true }, Seen(null).Select(c => c.Card.IsFaceUp));
        Assert.Equal(new[] { true, true, true }, Seen(-2).Select(c => c.Card.IsFaceUp));
        // a back tells nothing of the card, in what is sent too
        var sent = JsonSerializer.Serialize(Seen(-1));
        Assert.DoesNotContain(faces, id => sent.Contains($"\"Id\":{id},"));
        // the rule shows them to who chooses, and to nobody else
        room = Table();
        room.RuleService.ProcessActions(new() { Ask("1", (P.VisibleTo, "-1")) });
        Assert.All(CardChoice.View(room, room.RuleService.Asking!, -1)!, c => Assert.True(c.Card.IsFaceUp));
        Assert.All(CardChoice.View(room, room.RuleService.Asking!, null)!, c => Assert.False(c.Card.IsFaceUp));
    }

    [Fact]
    public void A_bot_has_every_card_to_choose_and_takes_the_default_when_it_does_not_think()
    {
        var room = Table();
        var second = room.Grid[1].Cards[1].Id;
        room.VariableValues.Set(4, VariableStore.GameOwner, CardLists.Store(new[] { new Card_Game_Engine.Engine.Picks.PickedCard(second, 1) }));
        room.RuleService.ProcessActions(new() { Ask("1", (P.Default, "game.Attacker")) });
        Assert.Equal(new[] { "1", "2" }, SeatOptions.Of(room, -1, new Random(1)).Select(o => o.Answer));
        room.Bots.Add(new BotSeat(-1));
        room.BotsAnswerAtRandom = false;
        foreach (var bot in room.Bots) Assert.False(bot.ThinksAboutAnswers);
        room.RuleService.AnswerBots();
        Assert.Equal(second, CardLists.Read(Chosen(room)).Single().CardId);
    }

    [Fact]
    public void Who_chooses_from_an_open_pile_looks_through_it_and_the_others_see_its_top_card()
    {
        var room = Table();
        (room.Grid[1].Layout, room.Grid[1].Visibility) = (Card_Game_Engine.Engine.Cells.CellLayoutEnum.Pile, GridItemVisibility.Visible);
        room.Memory = new SeatMemory(room);
        room.CardShows!.Refresh();
        room.VariableValues.Set(1, room.Grid[1].Cards[1].Id, "1");
        room.RuleService.ProcessActions(new() { Ask("1") });
        List<OfferedCardView> Seen(int? viewer) => CardChoice.View(room, room.RuleService.Asking!, viewer)!;
        Assert.Equal(new[] { true, true }, Seen(-1).Select(c => c.Card.IsFaceUp));
        Assert.Equal(new[] { true, false }, Seen(-2).Select(c => c.Card.IsFaceUp));
        Assert.Equal(new[] { true, false }, Seen(null).Select(c => c.Card.IsFaceUp));
        Assert.Equal(new[] { true, false }, new[] { -1, -2 }.Select(seat => room.Memory!.Knows(seat, room.Grid[1].Cards[1].Id)));
        // and a card from inside it shows its value as it is now
        Assert.Equal(new double?[] { 3, 1 }, Seen(-1).Select(c => c.Card.Shows!.Single().Number));
    }

    [Fact]
    public void The_default_is_worked_out_for_who_is_asked()
    {
        var room = Table();
        // Seat 2 acts, seat 1 is asked: "me" is seat 1
        var action = EffectTests.Do(ActionEnum.Ask, (P.Variable, "4"), (P.Cards, "1, 0"), (P.Player, "Seat 1"), (P.Default, "from(if(me = \"Seat 1\", 0, 1))"));
        room.RuleService.ProcessActions(new() { action }, BotSeat.UserIdFor(-2));
        Assert.Equal("3", room.RuleService.Asking!.Defaults[-1]);
    }

    [Fact]
    public void A_thinking_bot_knows_the_cards_it_was_shown_and_no_card_comes_twice()
    {
        var room = Table();
        room.Memory = new SeatMemory(room);
        room.RuleService.ProcessActions(new() { Ask("1", (P.VisibleTo, "-1")) });
        var offered = room.RuleService.Asking!.Cards!.Select(c => c.CardId).ToList();
        var pretend = new PretendGame(room, new Random(1));
        for (var i = 0; i < 10; i++)
        {
            GameState.Capture(room).Restore(pretend.Room);
            Guess.Deal(pretend.Room, -1, room.Memory, new Random(i));
            Assert.Equal(offered, pretend.Room.RuleService.Asking!.Cards!.Select(c => c.CardId));
        }

        // shown one of the two: that one stays, the other is never the same card
        room = Table();
        room.Memory = new SeatMemory(room);
        room.RuleService.ProcessActions(new() { Ask("1") });
        offered = room.RuleService.Asking!.Cards!.Select(c => c.CardId).ToList();
        room.Memory.Learn(offered[0], new[] { -1 });
        pretend = new PretendGame(room, new Random(1));
        for (var i = 0; i < 20; i++)
        {
            GameState.Capture(room).Restore(pretend.Room);
            Guess.Deal(pretend.Room, -1, room.Memory, new Random(i));
            var guessed = pretend.Room.RuleService.Asking!.Cards!.Select(c => c.CardId).ToList();
            Assert.Equal(offered[0], guessed[0]);
            Assert.NotEqual(offered[0], guessed[1]);
        }
    }

    [Theory]
    [InlineData("99", "99")]
    [InlineData("game.Atacker", "Atacker")]
    public void The_checker_says_when_the_cards_are_nowhere(string cards, string says)
    {
        var said = GameChecker.Check(Game("4", cards).Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!)
            .Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();
        Assert.Contains(said, m => m.Contains(says));
    }

    [Fact]
    public void The_checker_says_when_the_answer_goes_into_a_pick()
    {
        var game = Game("4", "0");
        game["manualTriggers"] = new JsonArray(new JsonObject
        {
            ["id"] = -1, ["name"] = "Burn", ["picks"] = new JsonArray(new JsonObject { ["variable"] = 4, ["from"] = new JsonArray("0") }),
        });
        game["rules"]![0]!["triggers"] = new JsonArray(new JsonObject { ["id"] = -1, ["parameters"] = new JsonArray() });
        var said = GameChecker.Check(game.Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!).Select(c => c.Message).ToList();
        Assert.Contains(said, m => m.Contains("Ask puts the answer in Attacker, which is a pick"));
    }

    private static JsonObject Game(string variable, string? cards)
    {
        var game = (JsonObject)JsonNode.Parse(EffectTests.Small)!;
        var settings = new JsonArray(new JsonObject { ["id"] = (int)P.Variable, ["value"] = variable }, new JsonObject { ["id"] = (int)P.Player, ["value"] = "Seat 1" });
        if (cards != null) settings.Add(new JsonObject { ["id"] = (int)P.Cards, ["value"] = cards });
        if (cards != null) settings.Add(new JsonObject { ["id"] = (int)P.VisibleTo, ["value"] = "-1" });
        game["rules"] = new JsonArray(new JsonObject
        {
            ["name"] = "choose", ["description"] = "Choose", ["triggers"] = new JsonArray(new JsonObject { ["id"] = 0, ["parameters"] = new JsonArray() }),
            ["actions"] = new JsonArray(new JsonObject { ["id"] = (int)ActionEnum.Ask, ["parameters"] = settings }),
        });
        return game;
    }

    [Fact]
    public void The_code_form_keeps_it()
    {
        var game = Game("4", "0, 2");
        var code = CodeWriter.Write(game.ToJsonString());
        Assert.Contains("ask(", code);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems) + code);
        var back = read.Game["rules"]![0]!["actions"]![0]!["parameters"]!.AsArray().ToDictionary(p => (int)p!["id"]!, p => $"{p!["value"]}");
        Assert.Equal(("4", "0,2", "-1"), (back[(int)P.Variable], back[(int)P.Cards].Replace(" ", ""), back[(int)P.VisibleTo]));
        Assert.Equal(code, CodeWriter.Write(read.Game));
    }

    [Theory]
    [InlineData("4", null, "needs Cards to choose from")]
    [InlineData("2", "0", "needs a Cards variable")]
    [InlineData("4", "0", null)]
    public void The_checker_says_when_cards_and_variable_do_not_fit(string variable, string? cards, string? says)
    {
        var said = GameChecker.Check(Game(variable, cards).Deserialize<global::CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!)
            .Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();
        if (says == null) Assert.Empty(said);
        else Assert.Contains(said, m => m.Contains(says));
    }
}

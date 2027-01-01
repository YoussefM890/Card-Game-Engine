using Card_Game_Engine.Tests.Expressions;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.47: rule steps and lists. Change List has the same steps for every list (a Player list, a Cards variable), and
/// Move Cards, Change Visibility and Set Variable take cards a formula answers with (me.Hand.cards.where(...)).
/// </summary>
public class ListStepTests
{
    // Cell 0: three cards; cell 1: two. The button runs the given steps.
    private static TestGame Pressed(string actions)
    {
        var json = TypedGame.Json(rules: $$"""
            {"description": "Go", "triggers": [{"id": -1, "parameters": []}], "actions": [{{actions}}], "rules": []}
            """).Replace("\"rules\": [{\"description\"", "\"manualTriggers\": [{\"id\": -1, \"name\": \"Go\", \"visibleTo\": [-1]}], \"rules\": [{\"description\"");
        var game = new TestGame(json);
        foreach (var card in new[] { "7 of Hearts", "5 of Hearts", "7 of Spades" }) game.Place(card, 0);
        foreach (var card in new[] { "9 of Clubs", "8 of Hearts" }) game.Place(card, 1);
        game.Room.RuleService.FireTriggerIfFound(-1);
        return game;
    }

    private static string SetTaken(string value) =>
        $$"""{"id": 6, "parameters": [{"id": 12, "value": "5"}, {"id": 9, "value": "{{value}}"}]}""";

    private static string Change(string variable, int operation, string items = "") =>
        $$"""{"id": 9, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 15, "value": "{{operation}}"}, {"id": 16, "value": "{{items}}"}]}""";

    private static string[] Taken(TestGame game) =>
        game.Eval("game.Taken.map(c => c.name)").Items!.Select(i => i.ToString()).ToArray();

    [Fact]
    public void Move_Cards_moves_the_cards_a_formula_picks()
    {
        var game = Pressed("""{"id": 2, "parameters": [{"id": 1, "value": "cell(0).cards.where(c => c.rank = 7)"}, {"id": 2, "value": "4"}]}""");

        Assert.Equal(new[] { "5 of Hearts" }, game.Room.Grid[0].Cards.Select(c => c.Name));
        Assert.Equal(2, game.Room.Grid[4].Cards.Count);
        Assert.All(game.Room.Grid[4].Cards, c => Assert.Equal(7, c.FaceValue));
    }

    [Fact]
    public void Set_Variable_keeps_the_cards_a_formula_picks_with_where_they_lie()
    {
        var game = Pressed(SetTaken("cell(0).cards.where(c => c.suit = Hearts)"));

        Assert.Equal(2, game.Eval("game.Taken.count").AsNumber());
        Assert.True(game.Eval("game.Taken.all(c => c.cell = cell(0))").AsBool());
    }

    [Fact]
    public void Change_List_adds_removes_and_empties_cards()
    {
        var added = Pressed(SetTaken("0") + "," + Change("5", 2, "1"));
        Assert.Equal(5, added.Eval("game.Taken.count").AsNumber());

        var removed = Pressed(SetTaken("0, 1") + "," + Change("5", 1, "game.Taken.where(c => c.suit = Hearts)"));
        Assert.Equal(new[] { "7 of Spades", "9 of Clubs" }, Taken(removed).OrderBy(n => n).ToArray());

        var atStart = Pressed(SetTaken("1") + "," + Change("5", 6, "cell(0).cards.first"));
        Assert.Equal(3, atStart.Eval("game.Taken.count").AsNumber());
        Assert.Equal(atStart.Eval("cell(0).cards.first.name").ToString(), Taken(atStart)[0]);

        var emptied = Pressed(SetTaken("0") + "," + Change("5", 5));
        Assert.Equal(0, emptied.Eval("game.Taken.count").AsNumber());
    }

    [Fact]
    public void Change_List_with_a_change_it_does_not_know_leaves_the_list_as_it_was() =>
        Assert.Equal(3, Pressed(SetTaken("0") + "," + Change("5", 9)).Eval("game.Taken.count").AsNumber());

    [Fact]
    public void Change_List_reverses_cards_and_an_item_already_there_is_not_added_twice()
    {
        var game = Pressed(SetTaken("0") + "," + Change("5", 2, "0"));
        Assert.Equal(3, game.Eval("game.Taken.count").AsNumber());

        var before = Taken(Pressed(SetTaken("0")));
        var reversed = Taken(Pressed(SetTaken("0") + "," + Change("5", 0)));
        Assert.Equal(before.Reverse(), reversed);
    }

    [Fact]
    public void Change_List_still_changes_a_player_list()
    {
        var removed = Pressed(Change("4", 1, "South"));
        Assert.Equal("West", removed.Shown("Order"));

        var atStart = Pressed(Change("4", 1, "South") + "," + Change("4", 6, "South"));
        Assert.Equal("South, West", atStart.Shown("Order"));
    }
}

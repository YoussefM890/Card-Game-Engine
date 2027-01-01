using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.63: a deck nobody shuffles is said, once, as a tip that points at the Deck page. Never where there is nothing to shuffle
/// (named cards, a board that is set up, cards that are all the same), where chance has a part in it, or where it can't be told.
/// </summary>
public class ShuffleCheckTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private const string Start = "{\"id\": 0}";
    private const string Shuffle = """{"id": 3, "parameters": [{"id": 5, "value": "0"}]}""";

    /// <summary>One card from the pile (cell 0) to each of two hands.</summary>
    private const string Deal = """{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 8, "value": "6,7"}, {"id": 0, "value": "5"}]}""";

    private const string SixCards = """{"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}, {"value": 5, "suit": 2}, {"value": 6, "suit": 2}, {"value": 7, "suit": 2}""";
    private const string Nobody = """{"denyByDefault": true, "entries": []}""";

    private static string Rule(string actions, string trigger = Start) => $$"""{"id": 1, "triggers": [{{trigger}}], "actions": [{{actions}}]}""";

    private static string Move(string from, string to, string more = "") =>
        $$"""{"id": 2, "parameters": [{"id": 1, "value": "{{from}}"}, {"id": 2, "value": "{{to}}"}{{more}}]}""";

    /// <summary>Two players and 4 × 4 cells; the pile is cell 0 and the hands (6, 7) are seen by their own player only.</summary>
    private static List<GameCheck> Said(string rules, string cards = SixCards, string permissions = Nobody, string more = "", string pile = "") =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>($$"""
            {
              "width": 4, "height": 4, "startingPosition": 0,
              "grid": {"0": {"id": 0, "visibility": 3{{pile}} }, "6": {"id": 6, "visibility": 4, "visibleTo": [1]}, "7": {"id": 7, "visibility": 4, "visibleTo": [2]} },
              "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
              "startingDeck": [{{cards}}], "permissions": {{permissions}}, "rules": [{{rules}}]{{more}}
            }
            """, Json)!).Where(c => c.Message.Contains("Nothing shuffles the deck")).ToList();

    [Fact]
    public void A_deck_that_is_dealt_and_never_shuffled_is_a_tip_on_the_deck()
    {
        var said = Assert.Single(Said(Rule(Deal)));
        Assert.StartsWith("Nothing shuffles the deck, so every game starts with the same cards.", said.Message);
        Assert.Equal((CheckSeverityEnum.Tip, "/startingDeck", GameCheck.Shuffle), (said.Severity, said.At, said.Fix));
        Assert.Contains("Shuffle Deck at cell 0", said.Message);
    }

    [Fact]
    public void A_shuffle_anywhere_settles_it()
    {
        Assert.Empty(Said(Rule($"{Shuffle}, {Deal}")));
        // In an inner rule, in a repeated block, in another rule, and later on
        Assert.Empty(Said(Rule($$"""{"rule": {"id": 2, "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "1 = 1"}] }], "actions": [{{Shuffle}}]} }, {{Deal}}""")));
        Assert.Empty(Said(Rule($$"""{"each": "Piles", "actions": [{{Shuffle.Replace("\"0\"", "\"row.Pile\"")}}]}, {{Deal}}"""),
            more: """, "tables": [{"name": "Piles", "columns": [{"name": "Pile", "type": "cell"}], "rows": [{"Pile": 0}, {"Pile": 9}]}]"""));
        Assert.Empty(Said(Rule(Deal) + ", " + Rule(Shuffle, """{"id": -1}"""), more: """, "manualTriggers": [{"id": -1, "name": "Shuffle", "visibleTo": [1]}]"""));
    }

    [Fact]
    public void Shuffling_a_cell_the_cards_never_come_to_does_not() =>
        Assert.Single(Said(Rule("""{"id": 3, "parameters": [{"id": 5, "value": "12"}]}, """ + Deal)));

    [Fact]
    public void A_pile_that_is_shuffled_somewhere_else_is_shuffled()
    {
        var all = """, {"id": 0, "value": "0"}""";
        var there = """{"id": 3, "parameters": [{"id": 5, "value": "9"}]}, """;
        var dealt = Deal.Replace("\"id\": 1, \"value\": \"0\"", "\"id\": 1, \"value\": \"9\"");
        Assert.Empty(Said(Rule(Move("0", "9", all) + ", " + there + dealt)));
        Assert.Single(Said(Rule(Move("0", "9", all) + ", " + dealt)));
    }

    [Fact]
    public void Cards_that_are_all_the_same_have_nothing_to_shuffle() =>
        Assert.Empty(Said(Rule(Deal), cards: string.Join(", ", Enumerable.Repeat("""{"value": 2, "suit": 1, "name": "Coin"}""", 12))));

    [Fact]
    public void Named_cards_and_a_board_that_is_set_up_are_as_they_were_meant()
    {
        Assert.Empty(Said(Rule(Move("0", "9", """, {"id": 23, "value": "this.Rank = 3"}"""))));
        // One card each to twelve places everybody sees (chess); three such places are cards on a table
        var places = """{"id": 2, "parameters": [{"id": 1, "value": "0"}, {"id": 8, "value": "CELLS"}]}""";
        Assert.Empty(Said(Rule(places.Replace("CELLS", "1,2,3,4,5,8,9,10,11,12,13,14"))));
        Assert.Single(Said(Rule(places.Replace("CELLS", "1,2,3"))));
    }

    [Fact]
    public void Chance_that_says_which_card_or_where_to_is_as_good()
    {
        Assert.Empty(Said(Rule(Move("cell(0).cards.random", "9"))));
        Assert.Empty(Said(Rule(Move("0", "random(8, 12)"))));
        const string spot = """, "variables": [{"id": 1, "name": "Spot", "type": 0, "scope": 0, "initialValue": "random(8, 12)"}]""";
        Assert.Empty(Said(Rule(Move("0", "cell(game.Spot)")), more: spot));
        Assert.Single(Said(Rule(Move("0", "9")), more: spot)); // a die beside it changes nothing about the deck
    }

    [Fact]
    public void Who_begins_by_chance_still_gets_the_same_cards()
    {
        const string turn = """, "variables": [{"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "game.players.random"}], "tables": [{"name": "Seats", "key": "Player", "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}], "rows": [{"Player": "North", "Hand": 6}, {"Player": "South", "Hand": 7}]}]""";
        Assert.Single(Said(Rule(Move("0", "game.Turn.Hand") + """, {"id": 13, "parameters": [{"id": 5, "value": "tables.Seats.Hand"}, {"id": 24, "value": "this.Rank"}]}"""), more: turn));
    }

    [Fact]
    public void By_hand_only_where_a_player_gets_whatever_lies_on_top()
    {
        Assert.Single(Said("", permissions: "null"));
        Assert.Single(Said("", permissions: """{"denyByDefault": true, "entries": [{"effect": 0, "direction": 2, "cells": [0, 6]}]}"""));
        Assert.Empty(Said("", permissions: """{"denyByDefault": true, "entries": [{"effect": 0, "direction": 2, "cells": [6]}]}"""));
        Assert.Empty(Said("", permissions: "null", pile: """, "layout": "fan", "take": "any" """));
        // The named cards are put in their places first: the pile is no pile to draw from
        Assert.Empty(Said(Rule(Move("0", "9", """, {"id": 23, "value": "this.Rank = 3"}""")), permissions: "null"));
    }

    [Fact]
    public void A_click_on_the_pile_takes_its_top_card()
    {
        static string Draw(string which) => $$""", "variables": [{"id": 5, "name": "Drawn", "type": 5, "scope": 0}], "manualTriggers": [{"id": -1, "name": "Draw", "startsWith": 1, "visibleTo": [1, 2], "picks": [{"variable": 5, "from": [0]{{which}} }]}]""";
        var rule = Rule(Move("game.Drawn", "6"), """{"id": -1}""");
        Assert.Single(Said(rule, more: Draw("")));
        Assert.Empty(Said(rule, more: Draw(""", "which": "this.Rank = 3" """)));
    }

    [Fact]
    public void One_way_to_play_that_shuffles_is_enough_and_a_missing_one_is_said_once()
    {
        const string way = """, "variants": [{"id": "quick", "name": "Quick", "changes": CHANGES}]""";
        var said = Assert.Single(Said(Rule(Deal), more: way.Replace("CHANGES", """{"allowUndo": true}""")));
        Assert.Equal("/startingDeck", said.At);
        var shuffled = way.Replace("CHANGES", $$"""{"rules": [{{Rule($"{Shuffle}, {Deal}")}}]}""");
        Assert.Empty(Said(Rule(Deal), more: shuffled));
    }
}

using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;
using Xunit;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.50 (PO finding 20): one reading of a formula for colours, hover and Go to, made by the engine with the same
/// member lists the list as you type offers.
/// </summary>
public class FormulaReadingTests
{
    private static JsonObject Game() => JsonNode.Parse("""
        {
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "variables": [
            {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 2, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 3, "name": "Phase", "type": 2, "scope": 0, "initialValue": "1", "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "Playing"}]},
            {"id": 4, "name": "Cost", "type": 0, "scope": 3, "initialValue": "1"}
          ],
          "tables": [
            {"name": "Seats", "key": "Player", "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}],
             "rows": [{"Player": "North", "Hand": "0"}, {"Player": "South", "Hand": "1"}]},
            {"name": "Lanes", "columns": [{"name": "Lane", "type": "cell"}, {"name": "Side", "type": "player"}],
             "rows": [{"Lane": "2", "Side": "North"}]}
          ],
          "functions": [{"name": "best", "inputs": [{"name": "x", "type": "number"}], "formula": "x + 1"}]
        }
        """)!.AsObject();

    private static List<(string Text, string Kind, string? Of)> Read(string text, string? table = null) =>
        NameCompletion.Read(Game(), text, table).Select(p => (text[p.Start..p.End], p.Kind, p.Of)).ToList();

    [Fact]
    public void Row_is_read_against_the_parts_own_table()
    {
        // Finding 16: Lanes has no Hand; Seats has. In a part for each row of Lanes, row.Lane is Lanes' and row.Hand nothing
        Assert.Contains(("Lane", "column", "Lanes"), Read("row.Lane.cards.count > 0", "Lanes"));
        Assert.DoesNotContain(Read("row.Hand.cards.count > 0", "Lanes"), p => p.Text == "Hand");
        Assert.Contains(("Hand", "column", "Seats"), Read("row.Hand.cards.count > 0", "Seats"));
        // Outside a part for each row, row is nothing
        Assert.Empty(Read("row.Lane > 0"));
    }

    [Fact]
    public void A_name_where_it_cant_be_gets_no_colour()
    {
        // Finding 18: top right after row. means nothing (a row has columns); the cell's top after row.Lane. does
        var wrong = Read("-row.top.lane.cost", "Lanes");
        Assert.DoesNotContain(wrong, p => p.Text is "top" or "lane" or "cost");
        var right = Read("-row.Lane.top.Cost", "Lanes");
        Assert.Contains(right, p => p.Text == "Cost" && p.Kind == "card");
        // The path takes its last name's colour, the language's words on it too
        Assert.Contains(("Lane", "card", "Lanes"), right);
        Assert.Contains(("top", "card", null), right);
    }

    [Fact]
    public void Each_name_gets_its_owner_and_a_path_its_last_names()
    {
        var parts = Read("game.Turn.Score + me.Score + best(2) > 0 and game.Phase = Playing and North.Score > 0 and this.Cost > 1");
        Assert.Contains(("game", "value", null), parts);
        Assert.Contains(("Turn", "player", null), parts); // leads to Score, a player's
        Assert.Contains(("best", "function", null), parts);
        Assert.Contains(("Playing", "value", "Phase"), parts);
        Assert.Contains(("North", "value", null), parts);
        Assert.Contains(("Cost", "card", null), parts);
        Assert.Equal(3, parts.Count(p => p.Text == "Score" && p.Kind == "player"));
        Assert.Contains(("Phase", "game", null), parts);
    }

    [Fact]
    public void Go_to_says_what_it_opens()
    {
        var parts = NameCompletion.Read(Game(), "row.Lane.top.Cost > game.Phase.count", "Lanes");
        Assert.Contains(parts, p => p.Thing == "column" && p.Of == "Lanes");
        Assert.Contains(parts, p => p.Thing == "variable");
        Assert.Empty(NameCompletion.Read(Game(), "(((", "Lanes"));
    }

    [Theory]
    // PO finding 21: each name as the game writes it; only capitals change
    [InlineData("game.turn = north", null, "game.Turn = North")]
    [InlineData("Game.PHASE = bidding and me.score > 0", null, "game.Phase = Bidding and me.Score > 0")]
    [InlineData("row.lane.top.cost + BEST(2)", "Lanes", "row.Lane.top.Cost + best(2)")]
    [InlineData("me.Scor + game.round", null, "me.Scor + game.round")] // what it can't place stays as written
    [InlineData("\"north\" = game.turn", null, "\"north\" = game.Turn")] // a quoted word is left
    public void A_name_is_written_as_the_game_writes_it(string text, string? table, string spelled) =>
        Assert.Equal(spelled, NameCompletion.Spell(Game(), text, table));

    /// <summary>v0.59: hit in an effect's box is the app's effect, not the game's choice of the same name; elsewhere it is the choice.</summary>
    [Fact]
    public void A_word_of_the_list_a_box_takes_is_no_choice_of_the_game()
    {
        var game = (JsonObject)JsonNode.Parse("""
            {"variables": [{"id": 1, "name": "Move", "type": 2, "options": [{"id": 1, "name": "Hit"}, {"id": 2, "name": "None"}]}],
             "rules": [{"triggers": [], "rules": [], "actions": [
                {"id": 30, "parameters": []},
                {"id": 7, "parameters": [{"id": 50, "value": "if(game.move = hit, hit, none)"}]}]}]}
            """)!;
        Assert.Equal("if(game.Move = Hit, hit, none)", NameCompletion.Spell(game, "if(game.move = hit, hit, none)", takes: "effect"));
        Assert.Equal("if(game.Move = Hit, Hit, None)", NameCompletion.Spell(game, "if(game.move = hit, hit, none)"));
    }

    [Fact]
    public void A_whole_game_is_spelled()
    {
        var game = Game();
        game["rules"] = JsonNode.Parse("""
            [{"each": "Lanes", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "row.lane.top.cost > game.turn.score"}]}], "actions": [], "rules": []}]
            """);
        Assert.Equal(1, NameCompletion.SpellGame(game));
        Assert.Equal("row.Lane.top.Cost > game.Turn.Score", game["rules"]![0]!["triggers"]![0]!["parameters"]![0]!["value"]!.ToString());
    }
}

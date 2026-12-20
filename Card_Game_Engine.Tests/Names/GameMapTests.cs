using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Tests.Names;

/// <summary>v0.53 (n-formula-graph): the Game map and what each offered word leads to.</summary>
public class GameMapTests
{
    /// <summary>A small lane game like the PO's Frontline (own names): a keyed Seats table and an unkeyed Lanes table.</summary>
    private static JsonObject Game(bool sides = false) => JsonNode.Parse($$"""
        {
          "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
          {{(sides ? "\"teams\": [{\"id\": 1, \"name\": \"Reds\"}, {\"id\": 2, \"name\": \"Blues\"}]," : "")}}
          "variables": [
            {"id": 1, "name": "Turn", "type": 3, "scope": 0},
            {"id": 2, "name": "Round", "type": 0, "scope": 0},
            {"id": 3, "name": "Morale", "type": 0, "scope": 1},
            {"id": 4, "name": "Strength", "type": 0, "scope": 3}
          ],
          "tables": [
            {"name": "Seats", "key": "Who", "columns": [{"name": "Who", "type": "player"}, {"name": "Hand", "type": "cell"},
              {"name": "Rival", "type": "player"}]},
            {"name": "Lanes", "columns": [{"name": "Owner_Seat", "type": "player"}, {"name": "Lane", "type": "cell"},
              {"name": "Bonus", "type": "number"}]}
          ]
        }
        """)!.AsObject();

    private static GameMapNode Node(List<GameMapNode> map, string id) => map.Single(n => n.Id == id);

    [Fact]
    public void Every_thing_of_the_game_is_on_the_map_in_order()
    {
        var map = GameMap.Of(Game());
        var ids = map.Select(n => n.Id).ToList();
        Assert.Equal(new[] { "game", "player", "cell", "card", "tables", "row:Seats", "list:row:Seats", "row:Lanes", "list:row:Lanes" },
            ids.Take(9));
        Assert.DoesNotContain("team", ids);
        Assert.Contains("team", GameMap.Of(Game(sides: true)).Select(n => n.Id));
    }

    [Fact]
    public void A_thing_leads_on_and_a_value_ends()
    {
        var map = GameMap.Of(Game());
        var game = Node(map, "game");
        Assert.Equal("player", game.Ways.Single(w => w.Word == "Turn").To);
        Assert.Contains(game.Values, v => v.Word == "Round");
        var cell = Node(map, "cell");
        Assert.Equal("card", cell.Ways.Single(w => w.Word == "top").To);
        Assert.Equal("list:card", cell.Ways.Single(w => w.Word == "cards").To);
        Assert.Contains(cell.Values, v => v.Word == "count");
        Assert.Contains(Node(map, "card").Values, v => v.Word == "Strength");
    }

    [Fact]
    public void A_keyed_tables_columns_are_marked_on_the_key_thing_and_ways_back_are_marked()
    {
        var map = GameMap.Of(Game());
        var hand = Node(map, "player").Ways.Single(w => w.Word == "Hand");
        Assert.Equal(("cell", "Seats"), (hand.To, hand.Key));
        Assert.True(Node(map, "card").Ways.Single(w => w.Word == "cell").Back);
        Assert.False(Node(map, "cell").Ways.Single(w => w.Word == "top").Back);
    }

    [Fact]
    public void Tables_lead_to_their_rows_and_find_gives_one_row()
    {
        var map = GameMap.Of(Game());
        Assert.Equal("list:row:Lanes", Node(map, "tables").Ways.Single(w => w.Word == "Lanes").To);
        var lanes = Node(map, "list:row:Lanes");
        Assert.Equal("row:Lanes", lanes.Ways.Single(w => w.Word == "find").To);
        Assert.Equal("list:row:Lanes", lanes.Ways.Single(w => w.Word == "where").To);
        var row = Node(map, "row:Lanes");
        Assert.Equal("cell", row.Ways.Single(w => w.Word == "Lane").To);
        Assert.Contains(row.Values, v => v.Word == "Bonus");
    }

    [Fact]
    public void Where_a_thing_is_reached_from()
    {
        var map = GameMap.Of(Game());
        var player = Node(map, "player");
        Assert.Contains(player.From, f => f.From == null && f.Word == "me");
        Assert.Contains(player.From, f => f.From == "game" && f.Word == "Turn");
        Assert.Contains(Node(map, "row:Lanes").From, f => f.From == null && f.Word.StartsWith("row (for each row of Lanes"));
    }

    [Fact]
    public void A_new_column_is_on_the_map_at_once()
    {
        var game = Game();
        game["tables"]![1]!["columns"]!.AsArray().Add(JsonNode.Parse("""{"name": "Facing", "type": "cell"}"""));
        Assert.Equal("cell", Node(GameMap.Of(game), "row:Lanes").Ways.Single(w => w.Word == "Facing").To);
    }

    [Fact]
    public void What_the_list_offers_says_where_each_word_leads()
    {
        var items = NameCompletion.At(Game(), "game.Turn.", 10).Items;
        Assert.Equal("cell", items.Single(i => i.Text == "Hand").Leads);
        Assert.Null(items.Single(i => i.Text == "Morale").Leads);
        Assert.Equal("cell", NameCompletion.At(Game(), "lane.", 5, locals: new[] { "lane:Lanes" }).Items.Single(i => i.Text == "Lane").Leads);
        Assert.Equal("row:Lanes", NameCompletion.At(Game(), "tables.Lanes.", 13).Items.Single(i => i.Text == "find").Leads);
        // The start words the Map begins with: game and tables lead on, me is a player
        var start = NameCompletion.At(Game(), "", 0, open: true).Items;
        Assert.Equal("game", start.Single(i => i.Text == "game").Leads);
        Assert.Equal("tables", start.Single(i => i.Text == "tables").Leads);
        Assert.Equal("player", start.Single(i => i.Text == "me").Leads);
    }

    [Fact]
    public void A_variable_from_a_Variable_column_goes_on_to_of_and_a_row_does_not_offer_of()
    {
        var game = Game();
        ((JsonArray)((JsonObject)game["tables"]![1]!)["columns"]!).Add(new JsonObject { ["name"] = "Hurt", ["type"] = "variable", ["of"] = "player number" });
        var row = NameCompletion.At(game, "lane.", 5, locals: new[] { "lane:Lanes" }).Items;
        Assert.DoesNotContain(row, i => i.Text == "of");
        Assert.Equal("variable", row.Single(i => i.Text == "Hurt").Leads);
        var hurt = NameCompletion.At(game, "lane.Hurt.", 10, locals: new[] { "lane:Lanes" }).Items;
        Assert.True(hurt.Single(i => i.Text == "of").Call);
        // On the map it is a value of the row (its note says .of)
        Assert.Contains(Node(GameMap.Of(game), "row:Lanes").Values, v => v.Word == "Hurt");
    }

    [Fact]
    public void Every_way_leads_where_its_formula_does()
    {
        var game = Game();
        var schema = NameCompletion.SchemaOf(game, out _, out _);
        foreach (var way in Node(GameMap.Of(game), "game").Ways.Where(w => !w.Call))
            Assert.Equal(way.To, NameCompletion.LeadKey(Expression.TypeOf($"game.{way.Word}", schema)));
    }
}

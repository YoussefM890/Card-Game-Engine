using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Tests.Names;

/// <summary>v0.50 (n-formula-autocomplete): what a formula field offers where the caret is.</summary>
public class NameCompletionTests
{
    private static JsonObject Game() => JsonNode.Parse("""
        {
          "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
          "variables": [
            {"id": 1, "name": "Round", "type": 0, "scope": 0},
            {"id": 2, "name": "Phase", "type": 2, "scope": 0, "options": [{"id": 0, "name": "Bidding"}, {"id": 1, "name": "Playing"}]},
            {"id": 3, "name": "Score", "type": 0, "scope": 1, "shownAs": "Points"},
            {"id": 4, "name": "Points", "type": 0, "scope": 3},
            {"id": 5, "name": "Played", "type": 5, "scope": 0}
          ],
          "tables": [{"name": "Seats", "key": "Who", "columns": [{"name": "Who", "type": "player"}, {"name": "Hand", "type": "cell"}]}],
          "functions": [{"name": "Trick_Points", "formula": "1"}]
        }
        """)!.AsObject();

    private static List<string> At(string text, int? caret = null, string? table = null) =>
        NameCompletion.At(Game(), text, caret ?? text.Length, table).Items.Select(i => i.Text).ToList();

    [Fact]
    public void After_game_the_games_variables_and_its_lists()
    {
        var found = At("game.");
        Assert.Contains("Round", found);
        Assert.Contains("Phase", found);
        Assert.Contains("players", found);
        Assert.DoesNotContain("Score", found); // a player's
    }

    /// <summary>v0.61: after a cell the ways from it, and in their brackets the directions and how far.</summary>
    [Fact]
    public void A_cell_offers_where_it_leads()
    {
        foreach (var way in new[] { "up", "down_left", "go", "path", "row", "exists", "top" }) Assert.Contains(way, At("cell(4)."));
        Assert.Contains("up", At("me.Hand.up(2)."));
        Assert.Contains("first", At("me.Hand.path(up)."));
        Assert.Contains("top", At("me.Hand.path(up, until c => c."));
        Assert.Equal(new[] { "until c => ", "while c => ", "edge" }, At("me.Hand.down("));
        Assert.Contains("left", At("me.Hand.path(up, "));
        Assert.Contains("around", At("me.Hand.path("));
        Assert.DoesNotContain("around", At("me.Hand.go("));
        Assert.Contains("left", At("me.Hand.path(up, le"));
        Assert.Contains("game", At("me.Hand.go(ga")); // a direction can come from a variable
        Assert.Empty(At("me.Hand.cards.take("));
    }

    [Fact]
    public void What_is_typed_narrows_it_and_the_range_is_the_word()
    {
        var answer = NameCompletion.At(Game(), "game.Ro + 1", 7);
        Assert.Equal(new[] { "Round" }, answer.Items.Select(i => i.Text));
        Assert.Equal((5, 7), (answer.From, answer.To));
    }

    [Fact]
    public void After_a_player_its_variables_and_the_columns_found_by_it()
    {
        var found = At("me.");
        Assert.Contains("Score", found);
        Assert.Contains("Hand", found);
        Assert.Contains("team", found);
        Assert.Contains("Score", At("North."));
        Assert.Contains("Score", At("\"North\"."));
        Assert.Contains("Score", At("game.Phase = Bidding and game.players.first."));
    }

    [Fact]
    public void After_a_list_its_words_and_every_items_names()
    {
        var found = At("game.players.");
        Assert.Contains("count", found);
        Assert.Contains("where", found);
        Assert.Contains("Score", found);
        Assert.True(NameCompletion.At(Game(), "game.players.whe", 16).Items.Single().Call);
    }

    [Fact]
    public void A_card_its_own_values_and_a_lambdas_item()
    {
        Assert.Contains("Points", At("game.Played.first."));
        Assert.Contains("Rank", At("this."));
        Assert.Contains("Points", At("game.Played.where(c => c."));
        Assert.Contains("Points", At("total(c => c."));
    }

    [Fact]
    public void Tables_rows_and_columns()
    {
        Assert.Equal(new[] { "Seats" }, At("tables."));
        var row = At("row.", table: "Seats");
        Assert.Contains("Hand", row);
        Assert.Contains("next", row);
        Assert.Contains("Hand", At("tables.Seats.at(0)."));
        Assert.Contains("top", At("row.Hand.", table: "Seats"));
        Assert.Contains("Points", At("row.Hand.top.", table: "Seats"));
        Assert.Contains("Points", At("cell(3).top."));
    }

    [Fact]
    public void Find_and_where_offer_the_columns_where_a_value_is_named()
    {
        Assert.Contains("Hand", At("tables.Seats.find("));
        Assert.Contains("Hand", At("tables.Seats.find(Ha"));
        Assert.Contains("Hand", At("tables.Seats.where(Hand = 3, "));
        Assert.DoesNotContain("count", At("tables.Seats.find("));
        Assert.Empty(At("tables.Seats.find(Hand = "));
    }

    [Fact]
    public void A_new_word_offers_the_games_words_functions_players_and_choices()
    {
        Assert.Contains("game", At("ga"));
        Assert.Contains("Trick_Points", At("Tri"));
        Assert.Contains("North", At("No"));
        Assert.Contains("Bidding", At("game.Phase = Bi"));
        Assert.Contains("max", At("ma"));
    }

    [Fact]
    public void Nothing_inside_quotes_on_a_space_or_for_what_cant_be_read()
    {
        Assert.Empty(At("game.Phase = \"Bi"));
        Assert.Empty(At("game.Round + "));
        Assert.Empty(At("12"));
        Assert.Empty(At("game.Round."));   // a number has nothing after a dot
        Assert.Empty(At("game.Round"));    // written in full
    }

    [Fact]
    public void A_variables_note_says_what_it_is_and_how_it_is_shown()
    {
        var score = NameCompletion.At(Game(), "me.Sc", 5).Items.Single(i => i.Text == "Score");
        Assert.Contains("player variable", score.Note);
        Assert.Contains("shown as Points", score.Note);
    }

    [Fact]
    public void An_empty_field_offers_what_a_name_starts_with_and_the_parts_row_first()
    {
        Assert.Equal("game", At("").First());
        Assert.Contains("me", At("   "));
        Assert.Equal("row", At("", table: "Seats").First());
        // After a space nothing opens by itself; asked for (Ctrl+Space) it does
        Assert.Empty(At("game.Round + "));
        var asked = NameCompletion.At(Game(), "game.Round + ", 13, open: true).Items.Select(i => i.Text).ToList();
        Assert.Contains("Trick_Points", asked);
    }

    [Fact]
    public void After_a_functions_input_what_its_type_has()
    {
        var game = Game();
        game["functions"] = JsonNode.Parse("""[{"name": "Aces", "inputs": [{"name": "hand", "type": "list of card"}], "formula": "1"}]""");
        var found = NameCompletion.At(game, "hand.", 5, locals: new[] { "hand" }).Items.Select(i => i.Text).ToList();
        Assert.Contains("count", found);
        Assert.Contains("first", found);
    }

    // v0.53: nothing after a dot is said, with the reason, not silently
    [Theory]
    [InlineData("game.Round.", "A number has nothing after a dot.")]
    [InlineData("cards(cell(11)).", "cards(cell(11)) is a number: how many cards. For the cards write cell(11).cards")]
    [InlineData("game.Round = 1 and (game.Round = 2).", "A yes/no has nothing after a dot.")]
    public void A_plain_value_followed_by_a_dot_says_why_nothing_is_offered(string text, string why)
    {
        var answer = NameCompletion.At(Game(), text, text.Length);
        Assert.Empty(answer.Items);
        Assert.Equal(why, answer.Why);
    }

    [Fact]
    public void Nothing_is_said_when_something_is_offered()
    {
        Assert.Null(NameCompletion.At(Game(), "game.", 5).Why);
        Assert.Null(NameCompletion.At(Game(), "cell(11).", 9).Why);
    }
}

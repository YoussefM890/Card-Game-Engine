using Card_Game_Engine.Engine.Appearance;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>
/// A game's own card pictures (v0.36): the room keeps the ones that really are pictures, a card names its picture
/// with face "pic:id", and nothing about a picture reaches the rules.
/// </summary>
public class CardPicturesTests
{
    private const string Svg = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciLz4=";

    /// <summary>A two-card game with these pictures; SVG in the text stands for a small SVG picture.</summary>
    private static string Game(string pictures) => """
        {"width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}],
         "startingDeck": [{"value": 12, "suit": 4, "face": "pic:queen"}, {"value": 2, "suit": 1}],
         "pictures": PICTURES}
        """.Replace("PICTURES", pictures).Replace("SVG", Svg);

    private static global::CreateGame Parse(string json) => System.Text.Json.JsonSerializer.Deserialize<global::CreateGame>(
        json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Fact]
    public void A_game_keeps_its_pictures_and_a_card_names_the_one_it_shows()
    {
        var game = new TestGame(Game("""
            {"fit": "stretch", "background": "#102030", "back": "back",
             "items": {"queen": "SVG", "back": "assets/cards/mau/back.svg"}}
            """));
        var pictures = game.Room.Pictures!;
        Assert.Equal("stretch", pictures.Fit);
        Assert.Equal("#102030", pictures.Background);
        Assert.Equal("back", pictures.Back);
        Assert.Equal(new[] { "back", "queen" }, pictures.Items.Keys.OrderBy(k => k));
        Assert.Equal("pic:queen", game.Room.Grid[0].Cards.First(c => c.Name == "Queen of Spades").Face);
        // The other card keeps its standard picture, and the queen is still a Queen of Spades to the rules
        Assert.Equal("std:2:1", game.Room.Grid[0].Cards.First(c => c.Name == "2 of Hearts").Face);
        game.Place("Queen of Spades", 1);
        Assert.True(game.Eval("cell(1).top.Rank = Queen and cell(1).top.Suit = Spades").AsBool());
    }

    [Fact]
    public void Anything_that_is_not_a_picture_is_left_out_and_the_host_is_told()
    {
        var room = new Card_Game_Engine.Models.Global.Classes.Room("test");
        var game = Parse(Game("""
            {"fit": "sideways", "background": "red; background-image: url(x)", "back": "tracker",
             "items": {"queen": "SVG", "tracker": "https://example.com/a.png", "page": "data:text/html;base64,PGI+",
                       "Bad Id": "SVG", "up": "assets/cards/../../secret.svg"}}
            """));
        var problems = room.LoadGame(game);
        Assert.Contains(problems, p => p.Contains("4 card pictures were left out"));
        Assert.Equal(new[] { "queen" }, room.Pictures!.Items.Keys);
        Assert.Equal("fit", room.Pictures.Fit);
        Assert.Null(room.Pictures.Background);
        Assert.Null(room.Pictures.Back);
        // The saved game (what a restart and the host's reload use) holds the cleaned pictures too
        Assert.Same(room.Pictures, room.SavedGame!.Pictures);
    }

    [Fact]
    public void A_game_without_usable_pictures_has_none()
    {
        Assert.Null(new TestGame(Game("""{"items": {}}""")).Room.Pictures);
        Assert.Null(new TestGame(Game("null")).Room.Pictures);
        var tooBig = "data:image/png;base64," + new string('A', GamePictures.MaxPictureLength);
        var room = new Card_Game_Engine.Models.Global.Classes.Room("test");
        Assert.Contains(room.LoadGame(Parse(Game("""{"items": {"big": "BIG"}}""".Replace("BIG", tooBig)))),
            p => p.Contains("1 card picture was left out"));
        Assert.Null(room.Pictures);
    }
}

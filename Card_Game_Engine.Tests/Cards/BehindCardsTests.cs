using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>v0.57: what is behind what a card shows, for the whole game, for one card and for the back.</summary>
public class BehindCardsTests
{
    private const string Svg = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciLz4=";

    private const string Deck = """[{"value": 12, "suit": 4, "face": "pic:queen", "behind": "none"}, {"value": 2, "suit": 1, "behind": "#FDF3D8"}, {"value": 3, "suit": 1}]""";

    /// <summary>Two seats, one open cell and one nobody sees into; SVG in the text stands for a small picture.</summary>
    private static string Game(string pictures, string deck = Deck) => """
        {"name": "Ghosts", "width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
         "startingDeck": DECK, "grid": {"0": {"visibility": 1}, "1": {"visibility": 2}}, "pictures": PICTURES}
        """.Replace("DECK", deck).Replace("PICTURES", pictures).Replace("SVG", Svg);

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void A_card_says_what_is_behind_it_only_where_its_face_is_seen()
    {
        var game = new TestGame(Game("null", Deck.Replace("#FDF3D8", "blue")));
        Card Card(string name) => game.Room.Grid.SelectMany(c => c.Cards).First(c => c.Name == name);
        Assert.Equal("none", Card("Queen of Spades").Behind);
        Assert.Null(Card("2 of Hearts").Behind); // no color: as the game says
        Assert.Null(Card("3 of Hearts").Behind);

        Assert.Equal("none", CardTransfer.Of(Card("Queen of Spades")).Behind);
        Assert.Contains("\"behind\":\"none\"", JsonSerializer.Serialize(CardTransfer.Of(Card("Queen of Spades")), Web));
        Assert.DoesNotContain("behind", JsonSerializer.Serialize(CardTransfer.Of(Card("3 of Hearts")), Web));
        Assert.DoesNotContain("behind", JsonSerializer.Serialize(CardTransfer.FaceDown(), Web));

        // a cell's copy (what a step or an undo shows) has it too
        Assert.Equal("none", game.Room.Grid[0].DeepCopy().Cards.First(c => c.Name == "Queen of Spades").Behind);
    }

    [Theory]
    [InlineData("""{"behind": "none"}""", "none", null, null)]
    [InlineData("""{"items": {}, "behind": "#102030"}""", "#102030", null, null)]
    [InlineData("""{"back": "none"}""", null, "none", null)]
    [InlineData("""{"items": {"moon": "SVG"}, "back": "moon", "backBehind": "none"}""", null, "moon", "none")]
    [InlineData("""{"items": {"none": "SVG"}, "back": "none", "behind": "card"}""", null, "none", null)]
    public void A_game_keeps_what_is_behind_its_cards_also_without_pictures(string pictures, string? background, string? back, string? behindBack)
    {
        var kept = new TestGame(Game(pictures)).Room.Pictures!;
        Assert.Equal((background, back, behindBack), (kept.Behind, kept.Back, kept.BackBehind));
    }

    [Theory]
    [InlineData("""{"behind": "card"}""")]
    [InlineData("""{"behind": "url(x)", "back": "moon", "backBehind": "none"}""")]
    public void The_usual_card_is_nothing_to_keep(string pictures) => Assert.Null(new TestGame(Game(pictures)).Room.Pictures);

    [Fact]
    public void A_color_from_before_stays_behind_the_games_own_pictures_only()
    {
        // (v0.57 has "behind" for every card; the browser keeps the two apart: card-visuals.ts, behindFace)
        var kept = new TestGame(Game("""{"items": {"moon": "SVG"}, "background": "#102030"}""")).Room.Pictures!;
        Assert.Equal(("#102030", null), (kept.Background, kept.Behind));
        Assert.Null(new TestGame(Game("""{"background": "#102030"}""")).Room.Pictures); // no picture it could be behind
    }

    [Fact]
    public void The_checker_names_what_cannot_be_behind_a_card()
    {
        List<GameCheck> Check(string json) => GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, Web)!);
        Assert.DoesNotContain(Check(Game("""{"behind": "none", "back": "none"}""")), c => c.Message.Contains("behind"));
        var wrong = Check(Game("""{"behind": "blue", "backBehind": "glass"}""", Deck.Replace("#FDF3D8", "paper").Replace("\"none\"", "\"paper\"")))
            .Where(c => c.Message.Contains("behind it")).ToList();
        Assert.All(wrong, c => Assert.Equal(CheckSeverityEnum.Warning, c.Severity));
        Assert.Collection(wrong,
            c => Assert.StartsWith("Every card of the game has \"blue\" behind it", c.Message),
            c => Assert.StartsWith("The game's card back has \"glass\" behind it", c.Message),
            c => Assert.StartsWith("The card \"Queen of Spades\" (and 1 more) has \"paper\" behind it", c.Message));
    }

    [Fact]
    public void The_code_form_says_it_and_reads_it_back()
    {
        var game = JsonNode.Parse(Game("""{"items": {"queen": "SVG"}, "back": "queen", "behind": "none", "backBehind": "card"}"""))!.AsObject();
        var code = CodeWriter.Write(game);
        Assert.Contains("face=\"pic:queen\", behind=\"none\")", code);
        Assert.Contains("behind=\"#FDF3D8\")", code);
        var back = CodeReader.Read(code);
        Assert.True(back.Ok, string.Join("\n", back.Problems));
        Assert.True(JsonNode.DeepEquals(game["pictures"], back.Game["pictures"]));
        Assert.Equal(new[] { "none", "#FDF3D8", null }, back.Game["startingDeck"]!.AsArray().Select(c => c!["behind"]?.ToString()));

        // a bare name and Python's None are "none" too
        var loose = CodeReader.Read(code.Replace("behind=\"none\"", "behind=None").Replace("behind=\"none\"", "behind=none"));
        Assert.True(loose.Ok, string.Join("\n", loose.Problems));
        Assert.Equal("none", loose.Game["startingDeck"]![0]!["behind"]?.ToString());
        Assert.Equal("none", loose.Game["pictures"]!["behind"]?.ToString());

        // a usual deck with one see-through card is listed, never written as standard_52(...)
        var usual = JsonNode.Parse(Game("null", """[{"value": 1, "suit": 1}, {"value": 2, "suit": 1, "behind": "none"}]"""))!.AsObject();
        Assert.Contains("behind=\"none\"", CodeWriter.Write(usual));
    }

    [Fact]
    public void An_AI_changes_what_is_behind_the_cards_and_never_their_pictures()
    {
        var unseen = new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false };
        var game = JsonNode.Parse(Game("""{"items": {"queen": "SVG", "moon": "SVG"}, "fit": "fill", "back": "moon", "behind": "none"}"""))!.AsObject();
        var seen = CodeWriter.Write(game, unseen);
        Assert.Contains("pictures(behind=\"none\")", seen);
        Assert.DoesNotContain("moon", seen);
        Assert.DoesNotContain("pictures(", CodeWriter.Write(JsonNode.Parse(Game("""{"items": {"queen": "SVG"}, "fit": "fill"}"""))!.AsObject(), unseen));

        void Has(CodeChangeResult made, string? background, string? back)
        {
            Assert.True(made.Ok, string.Join("\n", made.Problems.Select(p => p.Message)));
            var pictures = made.File!["pictures"]!;
            Assert.Equal((background, back, "fill", 2), (pictures["behind"]?.ToString(), pictures["back"]?.ToString(), pictures["fit"]?.ToString(), pictures["items"]!.AsObject().Count));
        }

        Has(CodeChanges.Apply(game, "pictures(behind=\"#102030\")"), "#102030", "moon");
        Has(CodeChanges.Apply(game, "pictures(behind=\"none\", back=\"none\")"), "none", "none");
        Has(CodeChanges.Apply(game, seen), "none", "moon");
        Has(CodeChanges.Apply(game, seen.Replace("pictures(behind=\"none\")", "")), null, "moon");
    }

    [Fact]
    public void A_way_to_play_may_have_other_cards_behind()
    {
        var game = JsonNode.Parse(Game("null"))!.AsObject();
        var other = (JsonObject)game.DeepClone();
        other["pictures"] = new JsonObject { ["behind"] = "none" };
        other["startingDeck"]![2]!["behind"] = "card";
        var changes = Card_Game_Engine.Engine.Variants.VariantMerge.Diff(game, other, null).Changes!;
        var laid = Card_Game_Engine.Engine.Variants.VariantMerge.Apply(game, changes).Game!;
        Assert.Equal("none", laid["pictures"]!["behind"]?.ToString());
        Assert.Equal("card", laid["startingDeck"]![2]!["behind"]?.ToString());
    }

    [Theory]
    [InlineData("behind", "none")]
    [InlineData("backBehind", "#fdf3d8")]
    [InlineData("back", "none")]
    public void A_way_to_play_with_other_cards_behind_keeps_the_games_pictures(string setting, string value)
    {
        var game = JsonNode.Parse(Game("""{"back": "wave", "fit": "fill", "items": {"queen": "SVG", "wave": "SVG"}}"""))!.AsObject();
        var other = (JsonObject)game.DeepClone();
        other["pictures"]![setting] = value;
        var changes = Card_Game_Engine.Engine.Variants.VariantMerge.Diff(game, other, null).Changes!;
        Assert.DoesNotContain("svg", changes.ToJsonString()); // the pictures stay in the game: they aren't written again
        var laid = Card_Game_Engine.Engine.Variants.VariantMerge.Apply(game, changes).Game!["pictures"]!;
        Assert.Equal(value, (string?)laid[setting]);
        Assert.Equal(("fill", 2), ((string?)laid["fit"], laid["items"]!.AsObject().Count));
    }
}

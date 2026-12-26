using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Cards;

/// <summary>v0.57: a card's name that rules, messages and the builder use, but that isn't written on the card.</summary>
public class HiddenNamesTests
{
    private const string Svg = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciLz4=";

    /// <summary>Two ghosts of their own, one with a picture, and a 3 of Hearts.</summary>
    private const string Deck = """
        [{"value": 1, "suit": 5, "name": "Grey Ghost", "face": "none", "showName": false}, {"value": 2, "suit": 5, "name": "Green Ghost", "showName": true},
         {"value": 3, "suit": 5, "name": "Moon", "face": "pic:moon"}, {"value": 3, "suit": 1}]
        """;

    private static string Game(string pictures, string deck = Deck, string more = "") => """
        {"name": "Ghosts", "width": 2, "height": 1, "startingPosition": 0, "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
         "startingDeck": DECK, "grid": {"0": {"visibility": 1}, "1": {"visibility": 2}}, "pictures": PICTURESMORE}
        """.Replace("DECK", deck).Replace("PICTURES", pictures).Replace("MORE", more).Replace("SVG", Svg);

    private static JsonObject Node(string game) => JsonNode.Parse(game)!.AsObject();

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void A_card_tells_players_that_its_name_is_not_written_and_still_tells_the_name()
    {
        var room = new TestGame(Game("null")).Room;
        Card Named(string name) => room.Grid[0].Cards.First(c => c.Name == name);
        Assert.Equal((false, true, null), (Named("Grey Ghost").ShowName, Named("Green Ghost").ShowName, Named("Moon").ShowName));
        var told = JsonSerializer.Serialize(CardTransfer.Of(Named("Grey Ghost")), Web);
        Assert.Contains("\"showName\":false", told);
        Assert.Contains("\"name\":\"Grey Ghost\"", told);
        Assert.DoesNotContain("showName", JsonSerializer.Serialize(CardTransfer.Of(Named("Moon")), Web));
        Assert.DoesNotContain("showName", JsonSerializer.Serialize(CardTransfer.FaceDown(), Web));
        Assert.False(room.Grid[0].DeepCopy().Cards.First(c => c.Name == "Grey Ghost").ShowName);
        Assert.Null(room.Pictures); // nothing said for all the cards: as every game before
    }

    [Theory]
    [InlineData("""{"showName": false}""", false)]
    [InlineData("""{"behind": "none", "showName": false}""", false)]
    [InlineData("""{"behind": "none", "showName": true}""", null)] // shown is the usual: not kept
    public void A_game_says_it_for_all_its_cards_also_without_pictures(string pictures, bool? kept) =>
        Assert.Equal(kept, new TestGame(Game(pictures)).Room.Pictures!.ShowName);

    [Fact]
    public void Shown_names_alone_are_nothing_to_keep() => Assert.Null(new TestGame(Game("""{"showName": true}""")).Room.Pictures);

    [Fact]
    public void The_code_form_says_it_and_reads_it_back()
    {
        var game = Node(Game("""{"items": {"moon": "SVG"}, "showName": false}"""));
        var code = CodeWriter.Write(game);
        Assert.Contains("name=\"Grey Ghost\", face=\"none\", show_name=False)", code);
        Assert.Contains("name=\"Green Ghost\", show_name=True)", code);
        var back = CodeReader.Read(code);
        Assert.True(back.Ok, string.Join("\n", back.Problems));
        Assert.True(JsonNode.DeepEquals(game["pictures"], back.Game["pictures"]));
        Assert.True(JsonNode.DeepEquals(game["startingDeck"], back.Game["startingDeck"]));

        // a usual deck with one such card is listed, never written as standard_52(...)
        Assert.Contains("show_name=False", CodeWriter.Write(Node(Game("null", """[{"value": 1, "suit": 1}, {"value": 2, "suit": 1, "showName": false}]"""))));
    }

    [Fact]
    public void An_AI_that_sees_no_pictures_reads_and_changes_it_and_the_pictures_stay()
    {
        var game = Node(Game("""{"items": {"moon": "SVG"}, "fit": "fill", "showName": false}"""));
        var seen = CodeWriter.Write(game, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false });
        Assert.Contains("pictures(show_name=False)", seen);

        void Has(string code, bool? shown, string? behind)
        {
            var made = CodeChanges.Apply(game, code);
            Assert.True(made.Ok, string.Join("\n", made.Problems.Select(p => p.Message)));
            var pictures = made.File!["pictures"]!;
            Assert.Equal((shown, behind, "fill", 1), ((bool?)pictures["showName"], (string?)pictures["behind"], (string?)pictures["fit"], pictures["items"]!.AsObject().Count));
        }

        Has(seen, false, null);
        Has("pictures(behind=\"none\", show_name=False)", false, "none");
        Has("pictures(behind=\"none\")", null, "none");
    }

    [Fact]
    public void A_way_to_play_may_hide_the_names()
    {
        var game = Node(Game("""{"items": {"moon": "SVG"}, "fit": "fill"}"""));
        var other = (JsonObject)game.DeepClone();
        other["pictures"]!["showName"] = false;
        other["startingDeck"]![0]!["showName"] = true;
        other["startingDeck"]![2]!["showName"] = false;
        var changes = VariantMerge.Diff(game, other, null).Changes!;
        Assert.DoesNotContain("svg", changes.ToJsonString());
        var laid = VariantMerge.Apply(game, changes).Game!;
        Assert.Equal((false, 1), ((bool?)laid["pictures"]!["showName"], laid["pictures"]!["items"]!.AsObject().Count));
        Assert.Equal(new bool?[] { true, true, false, null }, laid["startingDeck"]!.AsArray().Select(c => (bool?)c!["showName"]));
    }

    private static List<string> Empty(string game) =>
        GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(game, Web)!)
            .Where(c => c.Message.Contains("shows nothing at all")).Select(c =>
            {
                Assert.Equal(CheckSeverityEnum.Tip, c.Severity);
                Assert.StartsWith("/startingDeck/", c.At);
                return c.Message;
            }).ToList();

    [Fact]
    public void The_checker_gives_a_tip_when_a_card_shows_nothing_at_all()
    {
        // Only the grey ghost: the green one shows its name, the moon its picture, the 3 its rank and suit
        var one = Assert.Single(Empty(Game("null")));
        Assert.StartsWith("The card \"Grey Ghost\" shows nothing at all", one);
        Assert.Contains("only an empty card", one);
        Assert.Contains("nobody sees it on the table", Assert.Single(Empty(Game("""{"behind": "none"}"""))));
        // For all the cards: those that say otherwise, or show something else, are left out. A picture nobody has shows nothing
        Assert.StartsWith("The card \"Grey Ghost\" shows", Assert.Single(Empty(Game("""{"showName": false}"""))));
        Assert.StartsWith("The card \"Grey Ghost\" (and 1 more) shows", Assert.Single(Empty(Game("""{"showName": false, "items": {"sun": "SVG"}}"""))));
        // Seen and unseen ones are told apart
        Assert.Equal(2, Empty(Game("null", """[{"value": 1, "suit": 5, "name": "A", "showName": false, "behind": "none"}, {"value": 2, "suit": 5, "name": "B", "showName": false}]""")).Count);
        Assert.Empty(Empty(Game("""{"behind": "none"}""", Deck.Replace(", \"showName\": false", ""))));
    }

    [Theory]
    [InlineData("""{"id": 1, "value": "this.Power"}""", 0)] // every card shows a number
    [InlineData("""{"id": 1, "value": "this.Power", "when": "this.Power > 1"}""", 1)] // one ghost has none to show
    [InlineData("""{"id": 1, "look": "frozen", "when": "this.Power > 5"}""", 2)] // a state it isn't in yet
    public void A_card_with_a_value_on_it_is_no_empty_card(string show, int empty)
    {
        var tips = Empty(Game("null", """[{"value": 1, "suit": 5, "name": "Weak", "showName": false}, {"value": 2, "suit": 5, "name": "Strong", "showName": false, "values": {"9": "3"}}]""",
            """, "variables": [{"id": 9, "name": "Power", "type": 0, "scope": 3, "initialValue": "1", "visibility": {"audiences": [0]}}], "cardShows": [SHOW]""".Replace("SHOW", show)));
        Assert.Equal(empty, tips.Sum(tip => tip.Contains("(and 1 more)") ? 2 : 1));
    }
}

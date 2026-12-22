using System.Text.Json;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Tests.Running;

/// <summary>
/// v0.54 (PO's testing round 1, item 10): inside a button's rule, "me" in an inner rule's condition is the player who
/// pressed, as in the rule's steps. Before, the inner rules were decided without anyone acting, so
/// "if me == Player_1" never held and nothing moved (an AI's War: bots 0 of 20).
/// </summary>
public class MeInInnerRulesTests
{
    internal const string Code = """
        game("Who pressed")
        Player_1 = Player("Bottom")
        Player_2 = Player("Top", sits=top)
        board(rows=3, columns=3)
        P2_Hand = Cell(row=1, column=1, label="P2 Hand", sees=[Player_2])
        Pile = Cell(row=2, column=2, label="Pile", sees=everyone)
        P1_Hand = Cell(row=3, column=3, label="P1 Hand", sees=[Player_1])
        deck = standard_52(starts_at=P1_Hand)
        hand_moves = nobody

        Play = PlayerAction("Play your top card", shown_to=[Player_1, Player_2],
            available_when=(me == Player_1 and cards(P1_Hand) > 0) or (me == Player_2 and cards(P2_Hand) > 0))

        @when(game_starts)
        def deal():
            move_cards(P1_Hand, P2_Hand, count=26)

        @when(Play)
        def play():
            "Each player plays from their own hand"
            if me == Player_1:
                move_cards(P1_Hand, Pile)
            if me == Player_2:
                move_cards(P2_Hand, Pile)

        @when(cards(Pile) >= 20)
        def done():
            end_game(title="Done", text="Twenty cards played")

        always("Each hand only gives its own", cards(P1_Hand) + cards(P2_Hand) + cards(Pile) == 52 and cards(P1_Hand) <= 26 and cards(P2_Hand) <= 26)
        """;

    [Fact]
    public void Me_in_a_button_rule_s_inner_rule_is_the_player_who_pressed()
    {
        var read = CodeReader.Read(Code);
        Assert.True(read.Ok, string.Join("\n", read.Problems));
        var game = JsonSerializer.Deserialize<CreateGame>(read.Game.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var report = Simulator.Run(game, new SimulationOptions(Games: 20, MaxMoves: 2000, TimeLimitSeconds: 60, VaryOptions: false));
        Assert.Equal(20, report.Finished);
        Assert.All(report.Tests, t => Assert.True(t.Passed, $"test \"{t.Name}\" failed"));
        Assert.DoesNotContain(report.Problems, p => p.Text.Contains("\"me\" has no meaning"));
    }

    /// <summary>Where nobody acts (Game Start), "me" in a condition is an error at its rule; under a button it is not.</summary>
    [Fact]
    public void Me_in_a_condition_where_nobody_acts_is_an_error()
    {
        var code = Code.Replace("""
            def deal():
                move_cards(P1_Hand, P2_Hand, count=26)
            """, """
            def deal():
                move_cards(P1_Hand, P2_Hand, count=26)
                if me == Player_1:
                    move_cards(P1_Hand, Pile)
            """);
        Assert.NotEqual(Code, code);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems));
        var game = JsonSerializer.Deserialize<CreateGame>(read.Game.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var said = Card_Game_Engine.Engine.Checks.GameChecker.Check(game).Where(c => c.Message.Contains("nobody acts here")).ToList();
        var one = Assert.Single(said);
        Assert.Equal(Card_Game_Engine.Engine.Checks.CheckSeverityEnum.Error, one.Severity);
        Assert.StartsWith("Rule 1.1", one.Message);
        Assert.NotNull(one.At);

        var fine = JsonSerializer.Deserialize<CreateGame>(CodeReader.Read(Code).Game.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.DoesNotContain(Card_Game_Engine.Engine.Checks.GameChecker.Check(fine), c => c.Message.Contains("nobody acts here"));
    }

    /// <summary>The list as you type offers "me" in a rule someone starts, not in one the game starts.</summary>
    [Fact]
    public void The_list_as_you_type_offers_me_only_where_someone_acts()
    {
        var game = System.Text.Json.Nodes.JsonNode.Parse(CodeReader.Read(Code).Game.ToJsonString())!.AsObject();
        bool Offers(string[]? words) => Card_Game_Engine.Engine.Names.NameCompletion.At(game, "", 0, words: words).Items.Any(i => i.Text == "me");
        Assert.True(Offers(null));            // a button's condition, a permission
        Assert.True(Offers(new[] { "acts" })); // a rule a button starts
        Assert.True(Offers(new[] { "moved" })); // Card Moved
        Assert.False(Offers(Array.Empty<string>())); // Game Start, a condition
    }
}

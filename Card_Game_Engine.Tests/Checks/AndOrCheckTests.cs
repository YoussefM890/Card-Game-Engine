using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>v0.54 (PO's testing round 1, item 11): and with or at one level without brackets is a warning at the formula.</summary>
public class AndOrCheckTests
{
    [Theory]
    [InlineData("a and b or c", true)]
    [InlineData("a or b and c", true)]
    [InlineData("(a and b) or c", false)]
    [InlineData("a and (b or c)", false)]
    [InlineData("a and b and c", false)]
    [InlineData("a or b or c", false)]
    [InlineData("if(a and b or c, 1, 2)", true)]
    [InlineData("\"x and y or z\" = game.Phase", false)]
    public void Mixing_and_with_or_is_found_where_brackets_do_not_settle_it(string formula, bool mixed) =>
        Assert.Equal(mixed, Expression.MixesAndOr(formula));

    [Fact]
    public void The_or_is_found_where_it_is_written()
    {
        var text = "(x or y) and a and b or c";
        var one = Assert.Single(Expression.MixedOrs(text));
        Assert.Equal(text.LastIndexOf(" or ", StringComparison.Ordinal) + 1, one.Start);
    }

    private static string Game(string condition) => Running.MeInInnerRulesTests.Code.Replace("available_when=(me == Player_1 and cards(P1_Hand) > 0) or (me == Player_2 and cards(P2_Hand) > 0)", $"available_when={condition}");

    [Fact]
    public void The_checker_warns_at_the_formula_and_brackets_settle_it()
    {
        List<GameCheck> Checks(string condition)
        {
            var read = CodeReader.Read(Game(condition));
            Assert.True(read.Ok, string.Join("\n", read.Problems));
            var game = JsonSerializer.Deserialize<global::CreateGame>(read.Game.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            return GameChecker.Check(game).Where(c => c.Message.Contains("mixes and with or")).ToList();
        }

        var warning = Assert.Single(Checks("me == Player_1 and cards(P1_Hand) > 0 or cards(P2_Hand) > 0"));
        Assert.Equal(CheckSeverityEnum.Warning, warning.Severity);
        Assert.True(warning.Markable);
        Assert.StartsWith("/manualTriggers/0", warning.At);
        Assert.Empty(Checks("(me == Player_1 and cards(P1_Hand) > 0) or cards(P2_Hand) > 0"));
        Assert.Empty(Checks("me == Player_1 and (cards(P1_Hand) > 0 or cards(P2_Hand) > 0)"));
    }

    [Fact]
    public void The_builder_reads_the_or_as_mixed()
    {
        var game = System.Text.Json.Nodes.JsonNode.Parse(CodeReader.Read(Game("me == Player_1")).Game.ToJsonString())!.AsObject();
        var parts = NameCompletion.Read(game, "me = Player 1 and game.Phase = 1 or me = Player 2");
        var or = Assert.Single(parts, p => p.Kind == "mixed");
        Assert.Equal("or", "me = Player 1 and game.Phase = 1 or me = Player 2"[or.Start..or.End]);
        Assert.DoesNotContain(NameCompletion.Read(game, "(me = Player 1 and game.Phase = 1) or me = Player 2"), p => p.Kind == "mixed");
    }
}

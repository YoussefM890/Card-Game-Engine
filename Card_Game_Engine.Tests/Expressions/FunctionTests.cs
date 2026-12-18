namespace Card_Game_Engine.Tests.Expressions;

/// <summary>odd(), even() and mod() (v0.30): "round is odd" used to need game.Round / 2 * 2 &lt; game.Round.</summary>
public class FunctionTests
{
    private static readonly TestGame Game = new("""
        {"width": 1, "height": 1, "players": [{"id": -1, "role": "Seat 1"}]}
        """);

    [Theory]
    [InlineData("odd(3)", true)]
    [InlineData("odd(4)", false)]
    [InlineData("even(0)", true)]
    [InlineData("odd(-3)", true)]
    [InlineData("even(7 + 1)", true)]
    public void Odd_and_even(string formula, bool expected) => Assert.Equal(expected, Game.Eval(formula).AsBool());

    [Theory]
    [InlineData("mod(7, 4)", 3)]
    [InlineData("mod(8, 4)", 0)]
    [InlineData("mod(-1, 4)", 3)]
    public void Mod_is_never_negative(string formula, int expected) =>
        Assert.Equal(expected, Game.Eval(formula).AsNumber());

    [Fact]
    public void Mod_by_zero_explains_itself() =>
        Assert.Contains("zero", Assert.Throws<Card_Game_Engine.Engine.Expressions.ExpressionException>(
            () => Game.Eval("mod(5, 0)")).Message);
}

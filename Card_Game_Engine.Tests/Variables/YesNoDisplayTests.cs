using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Variables;

/// <summary>v0.46: the game log showed "Set Ready to No" for a rule that sets it to Yes (the written word).</summary>
public class YesNoDisplayTests
{
    [Theory]
    [InlineData("true", "Yes")]
    [InlineData("Yes", "Yes")]
    [InlineData("on", "Yes")]
    [InlineData("1", "Yes")]
    [InlineData("false", "No")]
    [InlineData("No", "No")]
    [InlineData("", "No")]
    public void A_yes_no_value_shows_as_written_or_stored(string value, string shown)
    {
        var def = new VariableDefinition { Id = 1, Name = "Ready", Type = VariableTypeEnum.Boolean };
        Assert.Equal(shown, VariableValues.Display(def, value, new List<Player>()));
    }
}

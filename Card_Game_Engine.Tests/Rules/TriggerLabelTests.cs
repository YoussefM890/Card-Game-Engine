using Card_Game_Engine.Engine;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>v0.50: how the builder names a trigger's boxes and reads its sentence.</summary>
public class TriggerLabelTests
{
    [Fact]
    public void Card_Moved_names_both_boxes_in_the_plural_because_each_takes_several_cells()
    {
        var parameters = EngineRegistry.GetTrigger((int)TriggerEnum.CardMoved)!.Definition.Parameters;
        Assert.Equal("From Positions", parameters.Single(p => p.Key == "fromPosition").Display);
        Assert.Equal("To Positions", parameters.Single(p => p.Key == "toPosition").Display);
    }

    [Fact]
    public void The_Variable_trigger_has_a_sentence_so_the_builder_can_say_Turn_is_Player_1()
    {
        var definition = EngineRegistry.GetTrigger((int)TriggerEnum.Variable)!.Definition;
        Assert.Contains("{variable}", definition.Sentence);
        Assert.Contains("is {equalTo}", definition.Sentence);
        // every box the sentence names exists
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(definition.Sentence!, @"\{(\w+)\}"))
            Assert.Contains(definition.Parameters, p => p.Key == m.Groups[1].Value);
    }
}

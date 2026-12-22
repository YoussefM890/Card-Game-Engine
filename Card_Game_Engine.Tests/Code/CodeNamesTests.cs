using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Code;

namespace Card_Game_Engine.Tests.Code;

/// <summary>v0.54: every action, trigger, setting and choice has one code name, by one rule, and none collide.</summary>
public class CodeNamesTests
{
    private static readonly EngineCatalog Catalog = EngineRegistry.Catalog;

    [Theory]
    [InlineData("availableWhen", "available_when")]
    [InlineData("DoubleClick", "double_click")]
    [InlineData("AtEnd", "at_end")]
    [InlineData("fromPosition", "from_position")]
    [InlineData("visibleToTeams", "visible_to_teams")]
    [InlineData("OwnersTeam", "owners_team")]
    [InlineData("allowUndo", "allow_undo")]
    public void A_property_name_is_written_in_snake_case(string name, string code)
    {
        Assert.Equal(code, CodeNames.Snake(name));
        Assert.Equal(char.ToLowerInvariant(name[0]) + name[1..], CodeNames.Camel(code));
    }

    [Fact]
    public void Every_action_and_trigger_has_one_code_name_and_none_collide()
    {
        foreach (var group in new IEnumerable<ElementDefinition>[] { Catalog.Actions, Catalog.Triggers })
        {
            var list = group.ToList();
            foreach (var element in list)
            {
                var code = CodeNames.Of(element);
                Assert.True(CodeNames.IsIdentifier(code), $"{element.Key}: \"{code}\" is not a name code can use");
                var others = list.Where(e => e != element).SelectMany(CodeNames.Spellings).ToHashSet();
                Assert.False(CodeNames.Spellings(element).Any(others.Contains), $"{element.Key}: a spelling of it names another one too");
            }
        }
    }

    [Fact]
    public void Every_setting_and_choice_has_one_code_name_and_none_collide()
    {
        foreach (var element in Catalog.Actions.Concat<ElementDefinition>(Catalog.Triggers))
        {
            foreach (var parameter in element.Parameters)
            {
                var code = CodeNames.Of(parameter);
                Assert.True(CodeNames.IsIdentifier(code), $"{element.Key}.{parameter.Key}: \"{code}\"");
                var others = element.Parameters.Where(p => p != parameter).SelectMany(CodeNames.Spellings).ToHashSet();
                Assert.False(CodeNames.Spellings(parameter).Any(others.Contains), $"{element.Key}.{parameter.Key} collides");

                foreach (var option in parameter.Options)
                {
                    Assert.True(CodeNames.IsIdentifier(CodeNames.Of(option)), $"{element.Key}.{parameter.Key}: {option.Display}");
                    var siblings = parameter.Options.Where(o => o != option).SelectMany(CodeNames.Spellings).ToHashSet();
                    Assert.False(CodeNames.Spellings(option).Any(siblings.Contains), $"{element.Key}.{parameter.Key}: {option.Display} collides");
                }
            }
        }
    }

    [Fact]
    public void The_plan_s_names_read_as_planned()
    {
        Assert.Equal("move_cards", CodeNames.Of(CodeNames.Action("move_cards")!));
        Assert.Equal("move_cards", CodeNames.Of(CodeNames.Action("move_card")!)); // the Key's spelling is taken too
        Assert.Equal("game_starts", CodeNames.Of(CodeNames.Trigger("game_start")!));
        Assert.Equal("count", CodeNames.Of(CodeNames.Parameter(CodeNames.Action("move_cards")!, "card_count")!));
        var style = CodeNames.Parameter(CodeNames.Action("show_message")!, "style")!;
        Assert.Equal("big_in_the_middle", CodeNames.Of(CodeNames.Option(style, "big_in_the_middle")!));
        Assert.Equal(Card_Game_Engine.Models.CreateGame.Classes.ActionStartEnum.DoubleClick,
            CodeNames.Member<Card_Game_Engine.Models.CreateGame.Classes.ActionStartEnum>("double_click"));
    }

    [Fact]
    public void Every_enum_of_the_game_file_has_code_names_that_do_not_collide()
    {
        var types = typeof(CreateGame).Assembly.GetTypes().Where(t => t.IsEnum && t.Namespace?.StartsWith("Card_Game_Engine") == true);
        foreach (var type in types)
        {
            var names = Enum.GetValues(type).Cast<Enum>().Select(CodeNames.Of).ToList();
            Assert.True(names.All(CodeNames.IsIdentifier), $"{type.Name}: {string.Join(", ", names)}");
            Assert.True(names.Distinct().Count() == Enum.GetValues(type).Cast<Enum>().Select(Convert.ToInt64).Distinct().Count() ||
                        names.Distinct().Count() == names.Count, $"{type.Name} has two members with one code name");
        }
    }
}

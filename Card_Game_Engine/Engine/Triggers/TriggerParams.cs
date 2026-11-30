using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>Parameter definitions shared by several triggers.</summary>
internal static class TriggerParams
{
    private static int Id(P p) => (int)p;
    private static List<int> Ids(params P[] ps) => ps.Select(p => (int)p).ToList();

    /// <summary>The =, &lt;&gt;, &lt;, &gt; comparison parameters. Equal To excludes the others.</summary>
    public static List<ParameterDefinition> Comparators() => new()
    {
        new()
        {
            Id = Id(P.EqualTo), Key = "equalTo", Display = "Equal To =",
            CannotBeUsedWith = Ids(P.LessThan, P.GreaterThan, P.NotEqualTo),
        },
        new()
        {
            Id = Id(P.NotEqualTo), Key = "notEqualTo", Display = "Not Equal To <>",
            CannotBeUsedWith = Ids(P.EqualTo),
        },
        new()
        {
            Id = Id(P.LessThan), Key = "lessThan", Display = "Less Than <",
            CannotBeUsedWith = Ids(P.EqualTo),
        },
        new()
        {
            Id = Id(P.GreaterThan), Key = "greaterThan", Display = "Greater Than >",
            CannotBeUsedWith = Ids(P.EqualTo),
        },
    };

    /// <summary>
    /// On Change (fire when the trigger becomes true) or Continuous (fire after every action while it is true).
    /// </summary>
    public static ParameterDefinition Behavior(string onChange, string continuous,
        TriggerBehaviourOptionEnum defaultBehavior = TriggerBehaviourOptionEnum.OnChange) => new()
    {
        Id = Id(P.TriggerBehavior), Key = "triggerBehavior",
        Display = defaultBehavior == TriggerBehaviourOptionEnum.OnChange
            ? "Trigger Behavior (default is On Change)"
            : "Trigger Behavior (default is Continuous)",
        Type = ParameterTypeEnum.Select,
        Default = ((int)defaultBehavior).ToString(),
        Options = new()
        {
            new("0", "On Change", onChange),
            new("1", "Continuous", continuous),
        },
    };
}

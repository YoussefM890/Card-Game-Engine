namespace Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions;

public enum TriggerBehaviourOptionEnum
{
    OnChange = 0,
    Continuous = 1,

    /// <summary>v0.51, the Variable trigger only: after every action that leaves a new value, with no comparison.</summary>
    WheneverItChanges = 2,
}
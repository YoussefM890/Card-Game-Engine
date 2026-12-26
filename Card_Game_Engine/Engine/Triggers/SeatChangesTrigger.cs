using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using P = Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum;

namespace Card_Game_Engine.Engine.Triggers;

/// <summary>
/// v0.58: a player left during the game, came back, or a bot plays on for them. Fired by name
/// (<see cref="Services.RuleService.TellSeatChanges"/>) with the seat's player as me.
/// </summary>
public class SeatChangesTrigger : ITriggerHandler
{
    public const string Left = "left";
    public const string Back = "back";
    public const string Bot = "bot";

    public TriggerDefinition Definition { get; } = new()
    {
        Id = (int)TriggerEnum.SeatChanges, Key = "seatChanges", Display = "A Seat Changes Hands",
        Sentence = "A seat changes hands[: {what}]",
        Description = "Fires during the game when a player leaves, when somebody plays that seat again, or when the host lets a " +
                      "bot play on for them. \"me\" is the player of that seat. The game waits at an empty seat and tells " +
                      "everyone what happened by itself: a rule is only needed when more must happen (everyone not ready again, a turn passed on).",
        Kind = TriggerKindEnum.Event,
        Parameters = new()
        {
            new()
            {
                Id = (int)P.SeatChange, Key = "what", Display = "What happened",
                Description = "Not set: any of the three.",
                Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new(Left, "the player left", "Nobody plays the seat until they come back or a bot plays on."),
                    new(Back, "a person is back", "The player came back, or someone else sat down there."),
                    new(Bot, "a bot plays on", "The host let a bot play for the player who left."),
                },
            },
        },
    };

    public bool IsSatisfied(Trigger trigger, TriggerContext context) => false;

    public static bool Fits(Trigger trigger, SeatChangeEnum what)
    {
        var wanted = RetrievalUtils.GetStringParameterValue(trigger.Parameters, P.SeatChange);
        return string.IsNullOrWhiteSpace(wanted) || string.Equals(wanted.Trim(), what switch
        {
            SeatChangeEnum.Left => Left,
            SeatChangeEnum.Back => Back,
            _ => Bot,
        }, StringComparison.OrdinalIgnoreCase);
    }
}

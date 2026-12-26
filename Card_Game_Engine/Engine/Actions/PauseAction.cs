using System.Globalization;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// Holds the board still for a moment so players can see what just happened (both battle cards, the card a
/// player drew) before the next step plays. Only the animation pauses: the game itself never waits, and the rules
/// carry on at once.
/// </summary>
public class PauseAction : IActionHandler
{
    public const double DefaultSeconds = 1;
    public const double MaxSeconds = 10;

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.Pause, Key = "pause", Display = "Pause", Sentence = "Pause[ {seconds}] second(s)",
        Description = "Holds the board still so players can see what just happened (e.g. both battle cards) before " +
                      "the next step plays. Only the animation waits; the rules don't.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Seconds, Key = "seconds", Display = "Seconds (default is 1)", Default = "1",
                Description = $"How long the board holds still, up to {MaxSeconds} seconds, e.g. 1.5.",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        if (context.Room.IsPretend) return;
        var text = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Seconds);
        var seconds = double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture,
            out var parsed)
            ? parsed
            : DefaultSeconds;
        context.Room.PendingMotions.Add(new RecordedMotion
        {
            Kind = CardMotionKindEnum.Pause, Step = context.Room.MotionStep,
            Seconds = Math.Clamp(seconds, 0.1, MaxSeconds),
        });
    }
}

using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// Ends the game: everyone sees the win card (title and message, formulas in braces work), buttons and card moves
/// stop, and the host can press Play again (the room rebuilds the game as it was saved and starts it again).
/// </summary>
public class EndGameAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.EndGame, Key = "endGame", Display = "End Game", Sentence = "End the game:[ “{title}”] “{text}”",
        Description = "Ends the game with a win card for everyone (e.g. Victory! / {[Winner]} wins). Buttons and moves " +
                      "stop; the host can press Play again to start over from the saved game.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Value, Key = "text", Holds = ParameterHoldsEnum.Message, Display = "Message",
                Description = "What everyone reads, e.g. Team Gold wins {[Score:Gold]} to {[Score:Shadow]}.",
            },
            new()
            {
                Id = (int)P.Title, Key = "title", Holds = ParameterHoldsEnum.Message, Display = "Title (optional)",
                Description = "A heading, e.g. Victory! (formulas in braces work too).",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var formulas = VariableActionParams.Formulas(context);
        var text = ShowMessageAction.Fill(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value) ?? "", formulas);
        var title = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Title) is { Length: > 0 } t
            ? ShowMessageAction.Fill(t, formulas)
            : null;
        context.Room.End(string.IsNullOrWhiteSpace(title) ? "Game over" : title, text);
    }
}

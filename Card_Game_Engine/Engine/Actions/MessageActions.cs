using System.Text;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>How a game message is shown on the play screen.</summary>
public enum MessageStyleEnum
{
    /// <summary>Small, fades away by itself ("Your turn").</summary>
    Toast = 0,

    /// <summary>Stays at the top of the board until the next banner or until dismissed ("Hearts are broken").</summary>
    Banner = 1,

    /// <summary>Big and centred, stays until dismissed ("You won!", "Game over").</summary>
    Title = 2,
}

/// <summary>
/// A message a rule sends to players. <see cref="PlayerIds"/> null means everyone in the room (spectators too).
/// Messages wait on the room until the next game update is sent, so they arrive with the board they talk about.
/// </summary>
/// Step is the action that sent it: the board shows it once its animation reaches that step.
public record GameMessage(string? Title, string Text, MessageStyleEnum Style, List<int>? PlayerIds, int Step = 0);

/// <summary>
/// Shows a message to players: "Your turn", "War!", "{Current} wins with {[Score:Current]} points".
/// Text and title may hold formulas in braces. Nobody chosen = everyone.
/// </summary>
public class ShowMessageAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ShowMessage, Key = "showMessage", Display = "Show Message", Sentence = "Show[ “{title}”:] “{text}”[ to {players}][ to {teams}][ to {player}]",
        Description = "Shows a message to players: a small toast, a banner, or a big title (game over). " +
                      "Text in {braces} is a formula, e.g. {Current} wins with {[Score:Current]} points.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Value, Key = "text", Display = "Message",
                Description = "What players read. {formula} parts are worked out, e.g. {[Score:me]} or {Current}.",
            },
            new()
            {
                Id = (int)P.Title, Key = "title", Display = "Title (optional)",
                Description = "A heading above the message, e.g. You won! (formulas in braces work too).",
            },
            new()
            {
                Id = (int)P.Style, Key = "style", Display = "Style (default is Toast)", Default = "0",
                Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new("0", "Toast", "Small, fades away by itself"),
                    new("1", "Banner", "Stays at the top until the next banner or until closed"),
                    new("2", "Big title", "Centred and large, stays until closed (game over, you won)"),
                },
            },
            new()
            {
                Id = (int)P.Players, Key = "players", Display = "To players (default everyone)",
                Description = "Ids, names, or me (the player who pressed / moved).",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.PlayersOrMe,
            },
            new()
            {
                Id = (int)P.Teams, Key = "teams", Display = "To teams",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams, Module = Modules.Teams,
            },
            new()
            {
                Id = (int)P.Player, Key = "player", Display = "To player (formula)",
                Description = "One player from a formula, e.g. [Current] or [Dealer].",
            },
        },
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var formulas = VariableActionParams.Formulas(context);
        var text = Fill(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Value) ?? "", formulas);
        var title = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Title) is { Length: > 0 } t
            ? Fill(t, formulas)
            : null;
        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Show Message: the message is empty.");

        var style = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Style) is { } s &&
                    Enum.IsDefined(typeof(MessageStyleEnum), s)
            ? (MessageStyleEnum)s
            : MessageStyleEnum.Toast;

        room.PendingMessages.Add(new GameMessage(title, text, style, Recipients(action, room, context, formulas),
            room.MotionStep));
    }

    /// <summary>The players picked (by list, team or formula), or null for everyone.</summary>
    private static List<int>? Recipients(Action action, Room room, ActionContext context, ExpressionContext formulas)
    {
        var players = VariableActionParams.PlayerIds(
            RetrievalUtils.GetStringParameterValue(action.Parameters, P.Players), room, context);
        var teams = ParsingUtils.CsvToIntList(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Teams));
        var formulaPlayer = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Player);
        if (players == null && teams == null && string.IsNullOrWhiteSpace(formulaPlayer)) return null;

        var result = new HashSet<int>(players ?? new());
        foreach (var team in teams ?? new())
            result.UnionWith(room.Players.Where(p => p.TeamId == team).Select(p => p.Id));
        if (!string.IsNullOrWhiteSpace(formulaPlayer))
        {
            var playerDef = new VariableDefinition { Name = "Player", Type = VariableTypeEnum.Player };
            if (Expression.ValueFor(playerDef, formulaPlayer, formulas) is { Length: > 0 } id)
                result.Add(int.Parse(id));
        }

        return result.ToList();
    }

    private static readonly Regex Braces = new(@"\{([^{}]*)\}");

    /// <summary>Replaces each {formula} with its value as players read it (player names, choice names, Yes/No).</summary>
    public static string Fill(string text, ExpressionContext context) => Braces.Replace(text, m =>
    {
        var formula = m.Groups[1].Value.Trim();
        if (formula.Length == 0) return m.Value;
        try
        {
            var value = Expression.Evaluate(formula, context);
            if (value.Def is { } def)
                return VariableValues.Display(def, value.ToString(), context.Room.Players);
            // A bare player id (from "me") reads as the player's name.
            if (string.Equals(formula, "me", StringComparison.OrdinalIgnoreCase) &&
                context.Room.Players.FirstOrDefault(p => p.Id.ToString() == value.ToString()) is { } player)
                return player.Role;
            return value.ToString();
        }
        catch (ExpressionException e)
        {
            throw new ArgumentException($"Show Message: {{{formula}}}: {e.Message}");
        }
    });
}

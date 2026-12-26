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

    /// <summary>Stays at the top of the board until the next banner or until dismissed ("Pass 3 cards"). An empty banner clears it.</summary>
    Banner = 1,

    /// <summary>Big and centred, stays until dismissed ("You won!", "Game over").</summary>
    Title = 2,

    /// <summary>Very big text in the middle of the table for a moment, then it goes away ("Round 2", "Level 3").</summary>
    Splash = 3,

    /// <summary>
    /// A speech bubble at a player's seat for a moment, as if that player said it ("Chkobba!", "Last card").
    /// Without a speaker (nobody acted and none was given) it is sent as a toast.
    /// </summary>
    Bubble = 4,
}

/// <summary>
/// A message a rule sends to players. <see cref="PlayerIds"/> null means everyone in the room (spectators too).
/// Messages wait on the room until the next game update is sent, so they arrive with the board they talk about.
/// </summary>
/// Step is the action that sent it: the board shows it once its animation reaches that step.
/// SpeakerId is the player a speech bubble belongs to (only set for <see cref="MessageStyleEnum.Bubble"/>).
public record GameMessage(string? Title, string Text, MessageStyleEnum Style, List<int>? PlayerIds, int Step = 0,
    int? SpeakerId = null);

/// <summary>
/// Shows a message to players: "Your turn", "War!", "{game.Current} wins with {game.Current.Score} points".
/// Text and title may hold formulas in braces. Nobody chosen = everyone.
/// </summary>
public class ShowMessageAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ShowMessage, Key = "showMessage", Display = "Show Message", Sentence = "Show[ “{title}”:] “{text}”[ to {players}][ to {teams}][ to {player}][ said by {speaker}]",
        Description = "Shows a message to players: a small toast, a banner, a big title (game over), a splash in the middle of the table " +
                      "or a speech bubble at a player's seat. " +
                      "Text in {braces} is a formula, e.g. {game.Current} wins with {game.Current.Score} points.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Value, Key = "text", Holds = ParameterHoldsEnum.Message, Display = "Message",
                Description = "What players read. {formula} parts are worked out, e.g. {me.Score} or {game.Current}.",
            },
            new()
            {
                Id = (int)P.Title, Key = "title", Holds = ParameterHoldsEnum.Message, Display = "Title (optional)",
                Description = "A heading above the message, e.g. You won! (formulas in braces work too).",
            },
            new()
            {
                Id = (int)P.Style, Key = "style", Display = "Style (default is Toast)", Default = "0",
                Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new("0", "Toast", "Small, fades away by itself"),
                    new("1", "Banner", "Stays at the top until the next banner or until closed; an empty banner clears it"),
                    new("2", "Big title", "Centred and large, stays until closed (game over, you won)"),
                    new("3", "Big, in the middle", "Big text in the middle of the table for a moment, then it goes away (new round, your turn, well done)"),
                    new("4", "Speech bubble", "A bubble at a player's seat for a moment, as if that player said it (Last card!, I pass)"),
                },
            },
            new()
            {
                Id = (int)P.Speaker, Key = "speaker", Display = "Said by (speech bubble)",
                Description = "The player the bubble belongs to: a name, me, or a formula like game.Current. " +
                              "Empty = the player who pressed or moved.",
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
                Description = "One player from a formula, e.g. game.Current or game.Dealer.",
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

        var style = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Style) is { } s &&
                    Enum.IsDefined(typeof(MessageStyleEnum), s)
            ? (MessageStyleEnum)s
            : MessageStyleEnum.Toast;
        // An empty banner is allowed: it clears the banner on the players' screens
        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(title) && style != MessageStyleEnum.Banner)
            throw new ArgumentException("Show Message: the message is empty.");

        int? speaker = null;
        if (style == MessageStyleEnum.Bubble)
        {
            speaker = Speaker(action, room, context, formulas);
            // Nobody to say it (a rule that runs by itself, no speaker given): everyone still reads it, as a toast
            if (speaker == null) style = MessageStyleEnum.Toast;
        }

        room.PendingMessages.Add(new GameMessage(title, text, style, Recipients(action, room, context, formulas),
            room.MotionStep, speaker));
    }

    /// <summary>The player a speech bubble belongs to: the one given (name, me or formula), else the one who acted.</summary>
    private static int? Speaker(Action action, Room room, ActionContext context, ExpressionContext formulas)
    {
        var me = context.UserId != null ? room.GetPlayerIdForUser(context.UserId) : null;
        var given = RetrievalUtils.GetStringParameterValue(action.Parameters, P.Speaker)?.Trim();
        if (string.IsNullOrEmpty(given)) return me;
        if (string.Equals(given, "me", StringComparison.OrdinalIgnoreCase)) return me;

        var playerDef = new VariableDefinition { Name = "Said by", Type = VariableTypeEnum.Player };
        return Expression.ValueFor(playerDef, given, formulas) is { Length: > 0 } id ? int.Parse(id) : null;
    }

    /// <summary>The players picked (by list, team or formula), or null for everyone.</summary>
    private static List<int>? Recipients(Action action, Room room, ActionContext context, ExpressionContext formulas)
    {
        var players = VariableActionParams.PlayerIds(
            RetrievalUtils.GetStringParameterValue(action.Parameters, P.Players), room, context);
        var teams = VariableActionParams.TeamIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Teams), context);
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
                return VariableValues.DisplayWritten(def, value.ToString(), context.Room.Players);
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

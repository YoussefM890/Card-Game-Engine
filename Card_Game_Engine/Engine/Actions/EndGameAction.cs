using Card_Game_Engine.Engine.Running;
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
    public const string Draw = "draw";
    public const string Nobody = "nobody";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.EndGame, Key = "endGame", Display = "End Game", Sentence = "End the game:[ “{title}”] “{text}”[. Who won: {winners}][. Who won: {winningTeams}][. Who won: {noWinner}][. Ending: {ending}]",
        Description = "Ends the game with a win card for everyone (e.g. Victory! / {game.Winner} wins). Buttons and moves " +
                      "stop; the host can press Play again to start over from the saved game.",
        Parameters = new()
        {
            new()
            {
                Id = (int)P.Value, Key = "text", Holds = ParameterHoldsEnum.Message, Display = "Message",
                Description = "What everyone reads, e.g. Team Gold wins {Gold.Score} to {Shadow.Score}.",
            },
            new()
            {
                Id = (int)P.Title, Key = "title", Holds = ParameterHoldsEnum.Message, Display = "Title (optional)",
                Description = "A heading, e.g. Victory! (formulas in braces work too).",
            },
            new()
            {
                Id = (int)P.Winners, Key = "winners", Display = "Who won: players",
                Description = "The players who won: ids, names, me, or a formula giving players (game.Winner, " +
                              "game.players.where(p => p.Score < 100)). Shown on the end card; bots that think ahead play for it.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.PlayersOrMe,
                CannotBeUsedWith = new() { (int)P.WinningTeams, (int)P.NoWinner },
            },
            new()
            {
                Id = (int)P.WinningTeams, Key = "winningTeams", Display = "Who won: teams",
                Description = "The teams that won, when teams play against each other.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams, Module = Modules.Teams,
                CannotBeUsedWith = new() { (int)P.Winners, (int)P.NoWinner },
            },
            new()
            {
                Id = (int)P.NoWinner, Key = "noWinner", Display = "Who won: no one",
                Description = "When there is no winner: a draw (worth half a win to everyone) or nobody (everyone lost).",
                Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new(Draw, "a draw", "Nobody is better than the others: worth half a win to everyone."),
                    new(Nobody, "nobody", "Everyone lost: a game played against the rules, or together."),
                },
                CannotBeUsedWith = new() { (int)P.Winners, (int)P.WinningTeams },
            },
            new()
            {
                Id = (int)P.Ending, Key = "ending", Display = "On the screen",
                WhenLeftOut = "Automatic: confetti for who won, a calm light for the others (nothing when it isn't said who won)",
                Description = "What fills each player's whole screen behind the end card, once. The winners see it, the others a calm light; " +
                              "when it isn't said who won, everybody sees it.",
                Type = ParameterTypeEnum.Select,
                Options = new()
                {
                    new(Endings.Confetti, "Confetti", "Confetti from both sides, for who won."),
                    new(Endings.Fireworks, "Fireworks", "Fireworks over the table, for who won."),
                    new(Endings.Calm, "A calm light", "The same quiet light for everybody, winners too."),
                    new(Endings.None, "Nothing", "Only the end card."),
                },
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
        context.Room.End(string.IsNullOrWhiteSpace(title) ? "Game over" : title, text, Won(action, context),
            RetrievalUtils.GetStringParameterValue(action.Parameters, P.Ending)?.Trim().ToLowerInvariant());
    }

    /// <summary>
    /// "Who won: no one" on a step, null without it. Anything that isn't a draw is nobody, an empty box too: that is
    /// what the builder shows for it (the checker tells).
    /// </summary>
    public static WhoWon? NoOne(Action action)
    {
        var said = action.Parameters.FirstOrDefault(p => p.Id == (int)P.NoWinner);
        if (said == null) return null;
        return System.Text.RegularExpressions.Regex.IsMatch(said.Value ?? "", @"(^|[\s_])draw\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            ? WhoWon.Draw
            : WhoWon.Nobody;
    }

    /// <summary>
    /// v0.58: who won, as the step says it. A formula that finds no player means nobody won. One that doesn't work is
    /// told to the host and the game still ends: it only isn't said who won.
    /// </summary>
    private static WhoWon Won(Action action, ActionContext context)
    {
        try
        {
            if (NoOne(action) is { } noOne) return noOne;

            var room = context.Room;
            var teams = VariableActionParams.TeamIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.WinningTeams), context)
                ?.Distinct().ToList();
            var players = VariableActionParams.PlayerIds(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Winners), room, context);
            if (teams == null && players == null) return WhoWon.NotSaid;
            if (teams is { Count: > 0 })
                return new WhoWon(WhoWonEnum.Teams, room.Players.Where(p => p.TeamId is { } t && teams.Contains(t)).Select(p => p.Id).ToList(), teams);
            var winners = room.Players.Select(p => p.Id).Where(id => players?.Contains(id) == true).ToList();
            return winners.Count == 0 ? WhoWon.Nobody : new WhoWon(WhoWonEnum.Players, winners, Array.Empty<int>());
        }
        catch (Exception e) when (e is ArgumentException or Card_Game_Engine.Engine.Expressions.ExpressionException)
        {
            context.Room.ReportRuleProblem("End Game: who won", e.Message);
            return WhoWon.NotSaid;
        }
    }
}

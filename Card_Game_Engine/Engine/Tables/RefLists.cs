using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>
/// What a list of cells, players or teams stands for right now (v0.45): its numbers, plus what the parts written
/// as text work out to ("me.Hand", "game.Dealer", "tables.Seats.at(1).Player"). A list of numbers only is given back as it
/// is. A part that can't be worked out is told to the host once and adds nothing, so the game goes on.
/// </summary>
public static class RefLists
{
    /// <summary>Whether the list names anything: an empty list means "every cell" or "every player" where it is read.</summary>
    public static bool Names(RefList list) => list.Count > 0 || list.Texts.Count > 0;

    public static IReadOnlyList<int> Cells(RefList list, ExpressionContext context, string where)
    {
        if (list.Texts.Count == 0) return list;
        var result = new List<int>(list);
        var count = context.State.Grid.Count;
        foreach (var text in list.Texts)
        {
            try
            {
                foreach (var cell in PickCells.Cells(text, context, where, nothingYet: true))
                {
                    if (cell >= 0 && cell < count) result.Add(cell);
                    else context.Room.ReportFormulaProblem(where, text, $"It gives cell {cell}, which is outside the board.");
                }
            }
            catch (ArgumentException e)
            {
                context.Room.ReportFormulaProblem(where, text, e.Message);
            }
        }

        return result;
    }

    public static IReadOnlyList<int> Players(RefList list, ExpressionContext context, string where)
    {
        if (list.Texts.Count == 0) return list;
        var result = new List<int>(list);
        foreach (var text in list.Texts)
        {
            try
            {
                result.AddRange(PlayersOf(text, context));
            }
            catch (NothingYetException)
            {
            }
            catch (Exception e) when (e is ArgumentException or ExpressionException)
            {
                context.Room.ReportFormulaProblem(where, text, e.Message);
            }
        }

        return result;
    }

    public static IReadOnlyList<int> Teams(RefList list, ExpressionContext context, string where)
    {
        if (list.Texts.Count == 0) return list;
        var result = new List<int>(list);
        foreach (var text in list.Texts)
        {
            try
            {
                result.AddRange(TeamsOf(text, context));
            }
            catch (NothingYetException)
            {
            }
            catch (Exception e) when (e is ArgumentException or ExpressionException)
            {
                context.Room.ReportFormulaProblem(where, text, e.Message);
            }
        }

        return result;
    }

    /// <summary>
    /// The players one written part names: "me", an id, a role, or a formula that gives players (a Player or
    /// Player list variable, a table's column). Throws with a readable message.
    /// </summary>
    /// <param name="teams">v0.63: where a list of players takes teams too: a part that names one (or gives one) adds it here.</param>
    public static List<int> PlayersOf(string part, ExpressionContext context, List<int>? teams = null)
    {
        part = part.Trim();
        var room = context.Room;
        if (string.Equals(part, "me", StringComparison.OrdinalIgnoreCase))
            return new() { context.Me ?? throw new ArgumentException("\"me\" has no meaning here: nobody acted.") };
        if (TableCells.PlayerOf(part, room.Players) is { } named) return new() { named.Id };
        if (IsTeam(part)) return new();
        if (!Expression.LooksLikeFormula(part)) throw new ArgumentException($"\"{part}\" is not a player.");

        var players = new List<int>();
        foreach (var value in Expression.EvaluateMany(part, context))
        // (a Player list variable holds its players with commas between; one holding nobody adds nobody)
        foreach (var one in value.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (TableCells.PlayerOf(one, room.Players) is { } player) players.Add(player.Id);
            else if (!IsTeam(one)) throw new ArgumentException($"{part} gives \"{one}\", which is not a player.");
        }

        return players;

        bool IsTeam(string text)
        {
            if (teams == null || TableCells.TeamOf(text, room.Teams) is not { } team) return false;
            teams.Add(team.Id);
            return true;
        }
    }

    /// <summary>
    /// The teams one written part names: an id, a team's name, or a formula that gives a team. A player where a
    /// team goes means that player's team ("Tricks Won of game.Player" for a variable kept per team), as me.Score
    /// already reads it. Throws with a readable message.
    /// </summary>
    public static List<int> TeamsOf(string part, ExpressionContext context)
    {
        part = part.Trim();
        var room = context.Room;
        if (Team(part) is { } named) return new() { named };
        if (!Expression.LooksLikeFormula(part)) throw new ArgumentException($"\"{part}\" is not a team.");

        var teams = new List<int>();
        foreach (var value in Expression.EvaluateMany(part, context))
        foreach (var one in value.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            teams.Add(Team(one) ?? throw new ArgumentException($"{part} gives \"{one}\", which is not a team."));
        return teams;

        int? Team(string text) =>
            TableCells.TeamOf(text, room.Teams)?.Id ?? TableCells.PlayerOf(text, room.Players)?.TeamId;
    }
}

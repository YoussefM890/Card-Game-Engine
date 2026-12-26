using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>
/// v0.59: a cell that is on the table only while it is in use (a vault for one phase, a tray for whoever's turn it is).
/// Looks only: its place stays empty, and its cards, the moves allowed there and who sees them are what they are.
/// </summary>
public static partial class CellShown
{
    [GeneratedRegex(@"(?<![\p{L}\p{N}_.""])me(?![\p{L}\p{N}_""])", RegexOptions.IgnoreCase)]
    private static partial Regex Me();

    /// <summary>
    /// Whether this viewer's board shows the cell now (null: a spectator, who is shown what depends on who looks). A
    /// formula that fails hides nothing, and the host is told once.
    /// </summary>
    public static bool For(Room room, GridItem cell, int? viewer)
    {
        if (cell.ShownWhen is not { } when || viewer == null && Me().IsMatch(when)) return true;
        try
        {
            return Expression.Evaluate(when, new ExpressionContext(room, GameSnapshot.LiveOf(room), viewer)).AsBool();
        }
        catch (NothingYetException)
        {
            return false;
        }
        catch (ExpressionException e)
        {
            room.ReportFormulaProblem($"{(string.IsNullOrWhiteSpace(cell.Label) ? $"Cell {cell.Id}" : cell.Label.Trim())} (shown while)", when, e.Message);
            return true;
        }
    }
}

using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// v0.61: a starting value that is a formula (random(1, 6), players() * 100, game.players.random). A card variable's always could
/// be one (<see cref="CardValueTable"/>); this is the same for the game's, the players' and the teams' values. A plain value is
/// read as it always was: only what is none of the variable's own values is a formula.
/// </summary>
public static class StartValues
{
    /// <summary>Whether a variable starts with a formula.</summary>
    public static bool IsFormula(VariableDefinition def, IReadOnlyList<Player> players)
    {
        if (def.Scope == VariableScopeEnum.Card || def.Type == VariableTypeEnum.Cards || !Expression.LooksLikeFormula(def.InitialValue)) return false;
        try
        {
            VariableValues.Start(def, players);
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    /// <summary>
    /// Works them out, in the order of the variables, each once for every one who has a value (owner: that player or team; me too,
    /// for a player's). Every plain start value is there already, so a formula may read them, and the formulas before it.
    /// </summary>
    /// <param name="starting">The game starts now. Before (in the lobby) chance is not asked: what needs it shows as if nothing was said.</param>
    public static void WorkOut(Room room, bool starting)
    {
        foreach (var def in room.Variables)
        {
            // (an option starts with what the host chose)
            if (Asking.IsOption(def) || !IsFormula(def, room.Players)) continue;
            foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
            {
                try
                {
                    var about = new ExpressionContext(room, GameSnapshot.LiveOf(room), def.Scope == VariableScopeEnum.Player ? owner : null).ForOwner(def, owner);
                    room.VariableValues.Set(def.Id, owner, Expression.ValueFor(def, def.InitialValue, starting ? about.Drawing() : about));
                }
                catch (ArgumentException e)
                {
                    if (starting) room.ReportRuleProblem($"The starting value of {def.Name.Trim()}", e.Message);
                }
            }
        }
    }
}

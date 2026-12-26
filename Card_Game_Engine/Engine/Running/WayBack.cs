using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// v0.59: where a question's Back leads: to the table as it was before the button or move that led to the question, or to the
/// question before it. It is for the player whose button or move it was, and only while nobody can gain by it. So it is gone
/// for the rest of the event as soon as
/// <list type="bullet">
/// <item>a step did anything but ask this player alone, or set a value the others don't see;</item>
/// <item>anybody was shown a card they didn't see before (by the move itself, or by the question);</item>
/// <item>something was read that this player can't see: that this question comes, or what it says, may tell it;</item>
/// <item>chance was used, or an answer was not the player's own (their time was up).</item>
/// </list>
/// Meanwhile the others still read the values as they were (<see cref="Room.StillReads"/>): an answer that may be taken back is
/// told to nobody. Where it would show on their boards all the same (a cell or button shown only then, a number on a card), or a
/// message reads it, it is final. RuleService.WayBack.cs keeps to all this.
/// </summary>
/// <param name="Player">Whose button or move it was.</param>
/// <param name="To">Where Back leads now.</param>
/// <param name="Start">The game as the others know it: before the button or move, or before the last answer that was final.</param>
/// <param name="Faces">Who saw which card then.</param>
/// <param name="Known">Values the player can't read but gave themselves since (variable, owner).</param>
public sealed record WayBack(int Player, GameState To, GameState Start, HashSet<(int Player, int Card)> Faces, HashSet<(int, int)> Known)
{
    /// <summary>The player has answered a question since the button or move.</summary>
    public bool Answered { get; init; }

    /// <summary>Who sees which card on the board now.</summary>
    public static HashSet<(int Player, int Card)> FacesOn(Room room) => room.Grid
        .SelectMany(cell => cell.Cards.Take(CellLayouts.ShowsSeveral(cell.Layout) ? CellLayouts.ShownCount(cell.Layout) : 1)
            .SelectMany(card => room.PlayersWhoSee(card, cell).Select(player => (player, card.Id)))).ToHashSet();
}

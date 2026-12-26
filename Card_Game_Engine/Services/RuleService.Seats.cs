using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Services;

public partial class RuleService
{
    /// <summary>
    /// v0.58: tells the rules which seats changed hands since the last time ("A seat changes hands"), the player as me.
    /// While they wait (for an answer, or in the debugger) nothing is told; it is once they are done. Not a move of
    /// anyone: Undo doesn't take it back by itself.
    /// </summary>
    public void TellSeatChanges()
    {
        while (Current == null && _room.Seats.NextChange() is var (player, what))
        {
            if (!_room.Started || _room.Ended || _room.GetPlayer(player) is not { } seat) continue;
            var rules = _room.Rules.Where(r => r.Triggers.Any(t => SeatTriggerFits(t, what))).ToList();
            if (rules.Count == 0) continue;
            _room.Debugger?.Save(_room);
            var run = new RunState(SeatUser.IdFor(player), what switch
            {
                SeatChangeEnum.Left => $"{seat.Role}'s player left",
                SeatChangeEnum.Back => $"{seat.Role} is played by a person again",
                _ => $"A bot plays on for {seat.Role}",
            });
            var live = GameSnapshot.LiveOf(_room);
            var context = new TriggerContext(_room, live, live) { IsEventCheck = true, Me = player };
            var families = new Dictionary<string, object>();
            foreach (var rule in rules) run.Queue.AddRange(ActionsOf(rule, context, FamilyGroup(rule, families), run));
            Start(run);
        }
    }

    private static bool SeatTriggerFits(Trigger trigger, SeatChangeEnum what) =>
        trigger.Id == (int)TriggerEnum.SeatChanges && Engine.Triggers.SeatChangesTrigger.Fits(trigger, what);
}

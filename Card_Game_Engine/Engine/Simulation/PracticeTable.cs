using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Simulation;

/// <summary>v0.58: a table nobody sits at, for bots to practise a game outside any room.</summary>
public static class PracticeTable
{
    /// <summary>The game with a bot in every seat, begun.</summary>
    public static Room Of(global::CreateGame game)
    {
        var room = new Room("sim-practice") { Log = new GameLog(1), Observer = new GameResult(0, 0), KeepsMemory = true, Random = new Random(1) };
        room.LoadGame(game);
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return room;
    }
}

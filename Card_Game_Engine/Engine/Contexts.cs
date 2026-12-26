using Card_Game_Engine.Functions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine;

/// <summary>
/// A copy of everything triggers can look at. New kinds of state (variables, teams...) are added here,
/// so trigger handlers and the rule loop never need new signatures.
/// </summary>
public class GameSnapshot
{
    public GameSnapshot(List<GridItem> grid, List<Player> players, VariableStore variables, IReadOnlyList<Timers.RunningTimer> timers)
    {
        Grid = grid;
        Players = players;
        Variables = variables;
        Timers = timers;
    }

    public List<GridItem> Grid { get; }
    public List<Player> Players { get; }
    public VariableStore Variables { get; }

    /// <summary>v0.60: the timers that were started. Time that passes changes none of them, so only a step makes a difference.</summary>
    public IReadOnlyList<Timers.RunningTimer> Timers { get; }

    /// <summary>The live room state (not a copy). Use <see cref="CopyOf"/> to freeze it.</summary>
    public static GameSnapshot LiveOf(Room room) => new(room.Grid, room.Players, room.VariableValues, room.Timers.All);

    /// <summary>The room state as it is now, taken before an action runs, to compare with: nothing in it may be changed.</summary>
    public static GameSnapshot CopyOf(Room room) =>
        new(room.CardContainerService.Frozen(), room.PlayerService.DeepCopy(), room.VariableValues.Frozen(),
            room.Timers.All.Count == 0 ? Array.Empty<Timers.RunningTimer>() : room.Timers.All.ToArray());
}

/// <summary>What a trigger handler gets: the state before and after the action being checked.</summary>
public class TriggerContext
{
    public TriggerContext(Room room, GameSnapshot before, GameSnapshot after)
    {
        Room = room;
        Before = before;
        After = after;
    }

    /// <summary>The room, for definitions that don't change during play (variables, teams, players).</summary>
    public Room Room { get; }

    public GameSnapshot Before { get; }
    public GameSnapshot After { get; }

    /// <summary>v0.58: whether any cell has more or fewer cards than before (the table may go on changing, so it is looked at each time).</summary>
    public bool AnyCellGotOrLost
    {
        get
        {
            if (ReferenceEquals(Before.Grid, After.Grid)) return false;
            for (var i = 0; i < Before.Grid.Count && i < After.Grid.Count; i++)
                if (Before.Grid[i].Cards.Count != After.Grid[i].Cards.Count)
                    return true;
            return false;
        }
    }

    /// <summary>
    /// True when inner rules are checked at the moment of an event (a button, Game Start): nothing has
    /// changed yet, so "on change" conditions are treated as changed.
    /// </summary>
    public bool IsEventCheck { get; init; }

    /// <summary>
    /// v0.54: the player acting (who pressed the button, did the player action or moved the cards), as the steps of the
    /// rule see them: so "me" in an inner rule's condition is the same player as in the rule's steps. Null where
    /// nobody acts (a rule the game starts) and while the top level's own triggers are decided.
    /// </summary>
    public int? Me { get; init; }
}

/// <summary>What an action handler gets: the room to change and who caused the action (null for rules).</summary>
public class ActionContext
{
    public ActionContext(Room room, ActionFunctions functions, string? userId)
    {
        Room = room;
        Functions = functions;
        UserId = userId;
    }

    public Room Room { get; }
    public ActionFunctions Functions { get; }
    public string? UserId { get; }
}

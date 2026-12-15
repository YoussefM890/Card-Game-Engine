namespace Card_Game_Engine.Engine.Simulation;

public enum GameTestKindEnum
{
    /// <summary>Must hold after every event (button, move, Game Start) of every game.</summary>
    Always = 0,

    /// <summary>Must never hold after any event.</summary>
    Never = 1,

    /// <summary>Must hold at least once, in at least one game (e.g. the Jack of Spades reverse happens).</summary>
    Sometimes = 2,

    /// <summary>Must hold when a game ends (End Game).</summary>
    AtEnd = 3,

    /// <summary>Not pass/fail: read at the end of every finished game; the report shows how the values spread.</summary>
    Measure = 4,
}

/// <summary>
/// A check Simulate runs on a game, written by whoever tests it. Kept in the game JSON (<c>tests</c>); the engine
/// ignores it while playing, and the AI never writes or reads it (PO, 2026-12-03).
/// </summary>
public class GameTest
{
    /// <summary>
    /// A number of its own among the game's tests, for a variant to say which one it changes (v0.43). The engine
    /// never reads it; a game without variants needs none.
    /// </summary>
    public int? Id { get; set; }

    /// <summary>
    /// "For each row" (v0.45): the name of a table. When the game is loaded this part is written once for every
    /// row, with the row's values where it names a column ([Hand]). See Engine/Tables/TableOpening.
    /// </summary>
    public string? Each { get; set; }

    public string? Name { get; set; }
    public GameTestKindEnum Kind { get; set; }

    /// <summary>A formula, e.g. <c>cards(60) + cards(72) &lt;= 52</c> or <c>[TeamScore:Team Gold] &gt; [TeamScore:Team Shadow]</c>.</summary>
    public string Formula { get; set; } = "";
}

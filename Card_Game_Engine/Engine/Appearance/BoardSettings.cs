namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// How the table is sized on screen (v0.39). Part of the game, not of a player's own look, and only about space:
/// nothing here changes the rules. Null (or every field at its default) = a board that fills the table
/// (v0.42; before: every square card-shaped, all the same size).
/// </summary>
public class BoardSettings
{
    /// <summary>
    /// The board fills the table: rows and columns get room from what they hold, and every card on the table has
    /// one size (the cells chosen by BiggerCards excepted). On unless the game says false (v0.42; a game without
    /// board settings fills too): each player may still switch it on their own screen.
    /// </summary>
    public bool Fill { get; set; } = true;

    /// <summary>
    /// With Fill: whose cells show their cards bigger, on each player's screen. "mine" (or null): cells only that
    /// player may see (their hand); "group": cells that player may see with others (named players or a team, never
    /// everyone); "none": no cell.
    /// </summary>
    public string? BiggerCards { get; set; }

    /// <summary>How a phone is best held for this game: "any" (or null), "upright" or "side". Only shows a hint.</summary>
    public string? BestHeld { get; set; }

    public static readonly string[] BiggerCardsChoices = { "mine", "group", "none" };
    public static readonly string[] BestHelds = { "any", "upright", "side" };

    /// <summary>A problem for every value that isn't known.</summary>
    public static IEnumerable<string> Problems(BoardSettings? board)
    {
        if (board == null) yield break;
        if (board.BiggerCards != null && !BiggerCardsChoices.Contains(board.BiggerCards))
            yield return $"board bigger cards '{board.BiggerCards}' is not one of mine, group, none";
        if (board.BestHeld != null && !BestHelds.Contains(board.BestHeld))
            yield return $"board best held '{board.BestHeld}' is not one of any, upright, side";
    }
}

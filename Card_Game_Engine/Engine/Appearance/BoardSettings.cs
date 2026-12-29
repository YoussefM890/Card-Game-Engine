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

    /// <summary>
    /// v0.61: how far apart the cells stand, for the whole board: between columns (width) and between rows (height), as
    /// the maker sees the board (a board turned for a seat at the side turns them too). 0: the cells touch; 8 (or null):
    /// the usual gap; a gap shrinks with the squares on a small screen. A gap of some cells only would be said by those
    /// cells and win over this one, so a file without it stays as it is.
    /// </summary>
    public double? GapWidth { get; set; }

    /// <inheritdoc cref="GapWidth"/>
    public double? GapHeight { get; set; }

    /// <summary>
    /// v0.61: with Fill and a gap smaller than the usual one, only the cells whose cards can touch (Pile or Scatter beside Pile
    /// or Scatter) stay close together; hands, other spread-out cells and squares not used take the rest of the table. False:
    /// the whole board stays close together in the middle. Each player may switch it on their own screen.
    /// </summary>
    public bool FreeSpace { get; set; } = true;

    public const double UsualGap = 8, MostGap = 24;

    public static readonly string[] BiggerCardsChoices = { "mine", "group", "none" };
    public static readonly string[] BestHelds = { "any", "upright", "side" };

    /// <summary>The settings as a table is drawn with them: a gap that is too small or too big is the nearest one there is.</summary>
    public static BoardSettings? ForTable(BoardSettings? board)
    {
        if (board == null) return null;
        static double? Within(double? gap) => gap is { } g ? Math.Clamp(g, 0, MostGap) : null;
        var table = (BoardSettings)board.MemberwiseClone();
        (table.GapWidth, table.GapHeight) = (Within(board.GapWidth), Within(board.GapHeight));
        return table;
    }

    /// <summary>A problem for every value that isn't known.</summary>
    public static IEnumerable<string> Problems(BoardSettings? board)
    {
        if (board == null) yield break;
        if (board.BiggerCards != null && !BiggerCardsChoices.Contains(board.BiggerCards))
            yield return $"board bigger cards '{board.BiggerCards}' is not one of mine, group, none";
        if (board.BestHeld != null && !BestHelds.Contains(board.BestHeld))
            yield return $"board best held '{board.BestHeld}' is not one of any, upright, side";
        foreach (var (name, gap) in new[] { ("gap width", board.GapWidth), ("gap height", board.GapHeight) })
            if (gap is < 0 or > MostGap)
                yield return $"board {name} {gap.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} is not between 0 and {MostGap}: " +
                             $"0 lets the cells touch, 2 leaves a thin line, {UsualGap} is the usual gap, 16 a big one";
    }
}

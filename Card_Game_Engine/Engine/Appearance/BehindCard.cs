namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// v0.57: what is drawn behind what a card shows (its picture, its name, its rank and suit): the usual card, nothing (the
/// table shows through) or a color. A deck card says it for itself (<c>behind</c>), the game for every card that doesn't
/// (<see cref="GamePictures.Behind"/>), and for its back (<see cref="GamePictures.BackBehind"/>). Only a look: rules
/// never read it, and it is told only of a card whose face the player sees. With nothing behind it a card on a pile shows the
/// card under it (v0.61, <see cref="Card_Game_Engine.Engine.Cells.SeeThrough"/>).
/// </summary>
public static class BehindCard
{
    /// <summary>The usual card.</summary>
    public const string Card = "card";

    /// <summary>Nothing: the table shows through, or on a pile the card under it.</summary>
    public const string Nothing = "none";

    /// <summary>What it can be, in words.</summary>
    public const string Words = "\"card\" (the usual card), \"none\" (nothing: the table shows through) or a color like \"#2b5d3a\" (a card in that color)";

    public static bool Is(string? text) => text is Card or Nothing || Colors.Is(text);

    /// <summary>What a game may keep: null for anything else (the card is then drawn as the game says).</summary>
    public static string? Clean(string? text) => Is(text?.Trim()) ? text!.Trim() : null;
}

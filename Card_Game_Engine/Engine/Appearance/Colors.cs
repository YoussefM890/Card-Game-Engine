using System.Text.RegularExpressions;

namespace Card_Game_Engine.Engine.Appearance;

/// <summary>The one way a color is written in a game: #rrggbb.</summary>
public static partial class Colors
{
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Pattern();

    public static bool Is(string? text) => text != null && Pattern().IsMatch(text);
}

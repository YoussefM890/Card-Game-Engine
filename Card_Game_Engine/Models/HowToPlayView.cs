namespace Card_Game_Engine.Models;

/// <summary>v0.54: what "How to play" shows: what the game is, and its rules as it has them, in a player's words.</summary>
public sealed record HowToPlayView(string? Description, string? Text)
{
    /// <summary>More than any rule text needs (a pasted book would travel to every phone that opens it).</summary>
    private const int Longest = 12_000;

    /// <summary>A game's words; null when it has neither.</summary>
    public static HowToPlayView? Of(global::CreateGame game)
    {
        var (description, text) = (Clean(game.Description), Clean(game.HowToPlay));
        return description == null && text == null ? null : new(description, text);
    }

    private static string? Clean(string? words) =>
        string.IsNullOrWhiteSpace(words) ? null : words.Length > Longest ? words[..Longest] : words.Trim();
}

namespace Card_Game_Engine.Models.Ai;

/// <summary>
/// One piece of a streamed AI reply: either reply text, or a progress status
/// (e.g. "thinking") that the client can show while no text is coming yet, or "length-limit" after the text.
/// </summary>
public record AiChunk(string? Text = null, string? Status = null)
{
    public static AiChunk FromText(string text) => new(Text: text);
    public static AiChunk Thinking() => new(Status: "thinking");

    /// <summary>The model stopped because it reached the longest reply it may write: the text is not whole.</summary>
    public static AiChunk HitLengthLimit() => new(Status: "length-limit");
}

namespace Card_Game_Engine.Models.Ai;

/// <summary>
/// One piece of a streamed AI reply: either reply text, or a progress status
/// (e.g. "thinking") that the client can show while no text is coming yet.
/// </summary>
public record AiChunk(string? Text = null, string? Status = null)
{
    public static AiChunk FromText(string text) => new(Text: text);
    public static AiChunk Thinking() => new(Status: "thinking");
}

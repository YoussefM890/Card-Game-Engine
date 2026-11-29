namespace Card_Game_Engine.Models.Ai;

public record AiChatRequest
{
    public List<AiChatMessage> Messages { get; init; } = new();
    public string Provider { get; init; } = "gemini";      // an IAiProvider.Id, e.g. "gemini" | "claude"
    public string? Model { get; init; }                    // one of the provider's model ids; null = its default
    public string Phase { get; init; } = "gathering";      // "gathering" | "confirming" | "greeting" | "generating"

    /// <summary>How much to ask before building: "build", "light" (default) or "thorough".</summary>
    public string AskMode { get; init; } = "light";
}

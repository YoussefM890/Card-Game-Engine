namespace Card_Game_Engine.Models.Ai;

public record AiChatRequest
{
    public List<AiChatMessage> Messages { get; init; } = new();
    public string Provider { get; init; } = "gemini";      // an IAiProvider.Id, e.g. "gemini" | "claude"
    public string Phase { get; init; } = "gathering";      // "gathering" | "confirming" | "greeting" | "generating"
}

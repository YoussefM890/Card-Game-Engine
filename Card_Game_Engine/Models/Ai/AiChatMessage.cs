namespace Card_Game_Engine.Models.Ai;

public record AiChatMessage
{
    public string Role { get; init; } = "";    // "user" | "assistant"
    public string Content { get; init; } = "";
}

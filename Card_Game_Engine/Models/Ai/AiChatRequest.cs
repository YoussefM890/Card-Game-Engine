namespace Card_Game_Engine.Models.Ai;

public record AiChatRequest
{
    public List<AiChatMessage> Messages { get; init; } = new();
    public string Provider { get; init; } = "gemini";      // an IAiProvider.Id, e.g. "gemini" | "claude"
    public string? Model { get; init; }                    // one of the provider's model ids; null = its default
    public string Phase { get; init; } = "gathering";      // "gathering" | "confirming" | "greeting" | "generating"

    /// <summary>How much to ask before building: "build", "light" (default) or "thorough".</summary>
    public string AskMode { get; init; } = "light";

    /// <summary>
    /// The user's own API key for the chosen provider (pasted in AI settings, kept in their browser). Used for
    /// this request only: never stored or logged. Null: the server's key, if it has one.
    /// </summary>
    public string? ApiKey { get; init; }

    /// <summary>Without the key, so logging a request never shows it.</summary>
    public override string ToString() =>
        $"AiChatRequest {{ Provider = {Provider}, Model = {Model}, Phase = {Phase}, AskMode = {AskMode}, " +
        $"Messages = {Messages.Count}, ApiKey = {(ApiKey == null ? "none" : "(hidden)")} }}";
}

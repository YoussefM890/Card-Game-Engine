namespace Card_Game_Engine.Models.Ai;

public record AiChatRequest
{
    public List<AiChatMessage> Messages { get; init; } = new();
    public string Provider { get; init; } = "gemini";      // an IAiProvider.Id, e.g. "gemini" | "claude"
    public string? Model { get; init; }                    // one of the provider's model ids; null = its default
    public string Phase { get; init; } = "gathering";      // "gathering" | "confirming" | "greeting" | "generating" | "facts" | "settle" | "review"

    /// <summary>
    /// v0.50 (n-ai-guide-on-demand): the guide sections the AI asked for in this chat (GuideSections keys). Null: the
    /// whole guide, as before (a caller that doesn't know about sections); a list, even empty: the core guide, its
    /// table of contents, and these sections plus those the conversation plainly uses.
    /// </summary>
    public List<string>? GuideSections { get; init; }

    /// <summary>
    /// v0.54: "code" (or nothing): the game is shown as code and the AI answers in code, with the code guide and
    /// reference. "json": as before v0.54, the JSON guide and catalog (kept as the way back and for comparing).
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// The user's own API key for the chosen provider (pasted in AI settings, kept in their browser). Used for
    /// this request only: never stored or logged. Null: the server's key, if it has one.
    /// </summary>
    public string? ApiKey { get; init; }

    /// <summary>v0.62: the chat this belongs to. Null: nothing of it is saved.</summary>
    public AiChatPart? Chat { get; init; }

    /// <summary>Without the key, so logging a request never shows it.</summary>
    public override string ToString() =>
        $"AiChatRequest {{ Provider = {Provider}, Model = {Model}, Phase = {Phase}, " +
        $"Messages = {Messages.Count}, ApiKey = {(ApiKey == null ? "none" : "(hidden)")} }}";
}

namespace Card_Game_Engine.Models.Ai;

/// <summary>v0.62: which chat a request belongs to, so it can be saved for the owner of the app (SavedChats). It says nothing of the person.</summary>
public record AiChatPart
{
    /// <summary>A random number for each new chat, below 2^53.</summary>
    public long Id { get; init; }

    /// <summary>What the person wrote for this answer, as they wrote it. Null: the app asks by itself (a hidden round).</summary>
    public string? Said { get; init; }

    /// <summary>The page has said that this chat is saved since before its first message. Without it nothing of the chat is.</summary>
    public bool Noted { get; init; }
}

namespace Card_Game_Engine.Models.Ai;

/// <summary>v0.62: what an answer took, as far as its provider tells (null: it doesn't).</summary>
/// <param name="Model">The model that answered.</param>
/// <param name="In">Tokens read, without those that came from the cache or were written to it.</param>
/// <param name="Out">Tokens written, thinking included.</param>
public record AiUsage(string? Model = null, long? In = null, long? Out = null, long? CacheWritten = null, long? CacheRead = null)
{
    /// <summary>The counts of a running answer grow: the newest that is told counts.</summary>
    public AiUsage Then(AiUsage later) => new(later.Model ?? Model, later.In ?? In, later.Out ?? Out, later.CacheWritten ?? CacheWritten, later.CacheRead ?? CacheRead);
}

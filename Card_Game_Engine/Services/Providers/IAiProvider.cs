using Card_Game_Engine.Models.Ai;

namespace Card_Game_Engine.Services.Providers;

/// <summary>
/// An AI backend the game-design chat can talk to (Gemini, Claude API, ...).
/// Every non-abstract class implementing this interface is registered automatically at startup
/// (see Program.cs) and offered in the chat's provider list, so adding a provider is just adding a class.
/// </summary>
public interface IAiProvider
{
    /// <summary>Stable id sent by the client to pick this provider (e.g. "gemini").</summary>
    string Id { get; }

    /// <summary>Name shown in the chat's provider list.</summary>
    string Label { get; }

    /// <summary>Position in the provider list; the lowest is the default.</summary>
    int Order { get; }

    /// <summary>
    /// True for providers that call a paid API with a key (Claude API, Gemini). Users can bring their own key;
    /// see <see cref="HasServerKey"/>.
    /// </summary>
    bool TakesUserKey => false;

    /// <summary>The server has its own key for this provider, so users don't need one.</summary>
    bool HasServerKey => false;

    /// <summary>
    /// Models the user can choose between, one marked as the default. Empty (the default implementation)
    /// means the provider uses one fixed model and the chat shows no model choice for it.
    /// </summary>
    Task<IReadOnlyList<AiModel>> GetModelsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<AiModel>>(Array.Empty<AiModel>());

    IAsyncEnumerable<AiChunk> StreamAsync(AiProviderRequest request, CancellationToken ct);
}

/// <param name="Model">The chosen model id (one of GetModelsAsync's), or null for the provider's default.</param>
/// <param name="Temperature">Sampling temperature; providers that have no such option ignore it.</param>
/// <param name="ApiKey">The user's own key for this request (never stored or logged), or null for the server's.</param>
/// <param name="CachedLength">
/// v0.50: how much of the start of <paramref name="SystemPrompt"/> is the same word for word in every request (the
/// instructions, the guide and the catalog): a provider that can be told caches it (Claude); the others cache a
/// repeated start by themselves. 0: none.
/// </param>
public record AiProviderRequest(List<AiChatMessage> Messages, string SystemPrompt, double Temperature, string? Model = null,
    string? ApiKey = null, int CachedLength = 0)
{
    /// <summary>Without the key or the prompt, so logging a request never shows them.</summary>
    public override string ToString() =>
        $"AiProviderRequest {{ Model = {Model}, Messages = {Messages.Count}, ApiKey = {(ApiKey == null ? "none" : "(hidden)")} }}";
}

/// <summary>Picks the key for a request: the user's own, else the server's, else a clear message.</summary>
public static class ApiKeys
{
    public static string Pick(AiProviderRequest request, string? serverKey, string provider) =>
        !string.IsNullOrWhiteSpace(request.ApiKey) ? request.ApiKey.Trim()
        : !string.IsNullOrWhiteSpace(serverKey) ? serverKey
        : throw new HttpRequestException(
            $"{provider}: no API key. Add your own key in AI settings (the gear in this panel), or use \"Use your own AI\".");
}

/// <summary>A model a provider offers. <paramref name="IsDefault"/> marks the one used when none is chosen.</summary>
public record AiModel(string Id, string Label, bool IsDefault = false);

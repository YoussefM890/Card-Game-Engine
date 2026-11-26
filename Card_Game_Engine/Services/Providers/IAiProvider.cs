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

    IAsyncEnumerable<AiChunk> StreamAsync(AiProviderRequest request, CancellationToken ct);
}

/// <param name="Temperature">Sampling temperature; providers that have no such option ignore it.</param>
public record AiProviderRequest(List<AiChatMessage> Messages, string SystemPrompt, double Temperature);

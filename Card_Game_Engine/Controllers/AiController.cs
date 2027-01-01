using System.Text.Json;
using Card_Game_Engine.Models.Ai;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Providers;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// Streams AI replies as Server-Sent Events. Every event is one `data:` line holding JSON,
/// so line breaks inside the text are escaped and never break the SSE framing:
///   data: {"text":"..."}     a piece of the reply (append pieces in order)
///   data: {"status":"thinking"}  the model is working but has no text yet (show progress)
///   data: {"status":"length-limit"}  the model reached its longest reply: the text before it is not whole
///   data: {"error":"..."}    the provider failed; no more text follows (what came before it stays: the answer broke off)
///   data: {"answer":123}     the answer is whole and saved: the number a thumb for it names (ThumbsController)
///   data: [DONE]             end of the stream (always sent last)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AiController : ControllerBase
{
    private readonly AiProxyService _aiProxy;
    private readonly AppCounts _counts;
    private readonly AppSwitches _switches;
    private readonly AppProblems _problems;
    private readonly SavedChats _chats;
    private readonly CallerAddress _caller;

    public AiController(AiProxyService aiProxy, AppCounts counts, AppSwitches switches, AppProblems problems, SavedChats chats, CallerAddress caller)
    {
        (_counts, _switches, _problems, _chats, _caller) = (counts, switches, problems, chats, caller);
        _aiProxy = aiProxy;
    }

    /// <summary>The AI providers this server offers, default first, each with the models it lets the user pick.</summary>
    [HttpGet("providers")]
    public async Task<IEnumerable<object>> Providers(CancellationToken ct)
    {
        // Providers list their models by running their own program (seconds each): ask all of them at once
        var lists = await Task.WhenAll(_aiProxy.Providers.Select(async p =>
        {
            try { return await p.GetModelsAsync(ct); }
            catch (Exception) { return (IReadOnlyList<AiModel>)Array.Empty<AiModel>(); } // a provider that can't list models still works with its default
        }));
        var result = new List<object>();
        foreach (var (p, models) in _aiProxy.Providers.Zip(lists))
        {
            result.Add(new
            {
                id = p.Id,
                label = p.Label,
                takesUserKey = p.TakesUserKey,
                hasServerKey = p.HasServerKey,
                models = models.Select(m => new { id = m.Id, label = m.Label, isDefault = m.IsDefault }),
            });
        }
        return result;
    }

    /// <summary>
    /// The full instructions the built-in chat sends the AI (behaviour, how to ask, guide, catalog), for
    /// "Use your own AI": the user pastes them into their own chat.
    /// </summary>
    [HttpGet("prompt")]
    public string Prompt([FromQuery] string? format = null) =>
        format == "json" ? _aiProxy.BuildSystemPrompt() : _aiProxy.BuildCodePrompt();

    [HttpPost("chat")]
    public async Task Chat([FromBody] AiChatRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        using var running = _counts.ChatRuns();
        // (what the switch turned away was never a chat)
        var provider = _aiProxy.Providers.FirstOrDefault(p => p.Id == request.Provider);
        using var saved = _switches.Now.Ai ? _chats.Begin(request, provider, _caller.Of(HttpContext)) : null;
        try
        {
            if (!_switches.Now.Ai) throw new ArgumentException(AppSwitches.NoAi);
            await foreach (var chunk in _aiProxy.StreamAsync(request, cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested) break;
                saved?.Hears(chunk);

                if (chunk.Text != null)
                    await WriteEventAsync(new { text = chunk.Text }, cancellationToken);
                else if (chunk.Status != null)
                    await WriteEventAsync(new { status = chunk.Status }, cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested) saved?.Stopped(); else saved?.Ended();
            if (saved?.Keep() is { } answer) await WriteEventAsync(new { answer }, cancellationToken);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException && cancellationToken.IsCancellationRequested)
        {
            // Client disconnected — expected, not an error
            saved?.Stopped();
        }
        catch (Exception ex) when (ex is HttpRequestException or ArgumentException or IOException or OperationCanceledException)
        {
            // Provider error or unknown provider — forward to client as an SSE error event
            var error = ex switch
            {
                OperationCanceledException => $"{provider?.Label}: no answer came in time.",
                IOException => ProviderErrors.BrokeOff(provider?.Label ?? request.Provider),
                _ => ex.Message,
            };
            if (_switches.Now.Ai) _problems.Add(AppProblems.Ai, $"{request.Provider} {request.Model}: {error}");
            saved?.Failed(error);
            await WriteEventAsync(new { error }, cancellationToken);
        }

        await Response.WriteAsync("data: [DONE]\n\n", CancellationToken.None);
        await Response.Body.FlushAsync(CancellationToken.None);
    }

    private async Task WriteEventAsync(object payload, CancellationToken cancellationToken)
    {
        await Response.WriteAsync($"data: {JsonSerializer.Serialize(payload)}\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);
    }
}

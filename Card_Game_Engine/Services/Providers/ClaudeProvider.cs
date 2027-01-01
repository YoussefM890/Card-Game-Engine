using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Card_Game_Engine.Models.Ai;

namespace Card_Game_Engine.Services.Providers;

public class ClaudeProvider : IAiProvider
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public ClaudeProvider(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClient = httpClientFactory.CreateClient("AiProxy");
        _config = config;
    }

    public string Id => "claude";
    public string Label => "Claude API";
    public int Order => 20;
    public bool TakesUserKey => true;
    public bool HasServerKey => !string.IsNullOrWhiteSpace(_config["Ai:AnthropicApiKey"]);

    public async IAsyncEnumerable<AiChunk> StreamAsync(
        AiProviderRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var apiKey = ApiKeys.Pick(request, _config["Ai:AnthropicApiKey"], "Claude API");
        var messages = request.Messages;
        // v0.50: the start every request shares is marked cached (prompt caching: it is read at a tenth of the price
        // and sooner), what follows it is sent as it is. Claude Sonnet 5.5 refuses a temperature other than its
        // own (a 400), so none is sent.
        var cached = Math.Clamp(request.CachedLength, 0, request.SystemPrompt.Length);
        var system = new List<object>();
        if (cached > 0)
            system.Add(new { type = "text", text = request.SystemPrompt[..cached], cache_control = new { type = "ephemeral" } });
        if (cached < request.SystemPrompt.Length && request.SystemPrompt[cached..].Trim().Length > 0)
            system.Add(new { type = "text", text = request.SystemPrompt[cached..] });

        var httpRequest = new HttpRequestMessage(HttpMethod.Post,
            "https://api.anthropic.com/v1/messages");
        httpRequest.Headers.Add("x-api-key", apiKey);
        httpRequest.Headers.Add("anthropic-version", "2023-06-01");

        var body = new
        {
            model = "claude-sonnet-5-5",
            max_tokens = 32000,
            stream = true,
            system,
            messages = messages.Select(m => new { role = m.Role, content = m.Content })
        };

        httpRequest.Content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                ProviderErrors.Describe("Claude API", (int)response.StatusCode, errorBody),
                null,
                response.StatusCode);
        }

        // v0.63: an answer is whole when Claude says why it stopped: a stream that just ends broke off
        string? stop = null;
        await foreach (JsonElement? said in AnswerStream.Events(response, Label, ct))
        {
            var type = said.Word("type");
            if (type == "error") throw ProviderErrors.InTheMiddle(Label, said.In("error"));
            if (UsageIn(said, type) is { } usage) yield return AiChunk.Took(usage);
            var delta = said.In("delta");
            if (type == "content_block_delta" && delta.Word("type") == "text_delta" && delta.Word("text") is { Length: > 0 } text) yield return AiChunk.FromText(text);
            if (type == "message_delta") stop = delta.Word("stop_reason") ?? stop;
            if (type == "message_stop") stop ??= "end_turn";
        }

        if (stop == null) throw new HttpRequestException(ProviderErrors.BrokeOff(Label));
        if (stop == "refusal") throw ProviderErrors.Refused(Label, stop);
        if (stop is "max_tokens" or "model_context_window_exceeded") yield return AiChunk.HitLengthLimit();
    }

    /// <summary>
    /// v0.62: the tokens of the answer: "message_start" tells what was read (and the model), each "message_delta" what was written so
    /// far (its counts are totals, not steps). Any of them may be missing.
    /// </summary>
    private static AiUsage? UsageIn(JsonElement? said, string? type)
    {
        var holder = type switch { "message_start" => said.In("message"), "message_delta" => said, _ => null };
        var (model, usage) = (holder.Word("model"), holder.In("usage"));
        return model == null && usage == null ? null
            : new AiUsage(model, usage.Count("input_tokens"), usage.Count("output_tokens"), usage.Count("cache_creation_input_tokens"), usage.Count("cache_read_input_tokens"));
    }
}

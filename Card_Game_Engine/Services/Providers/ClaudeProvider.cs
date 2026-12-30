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

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        // ReadLineAsync returns null at the end of the stream (EndOfStream would block a thread waiting for data).
        string? line;
        while (!ct.IsCancellationRequested && (line = await reader.ReadLineAsync()) != null)
        {
            if (!line.StartsWith("data: ")) continue;

            var data = line["data: ".Length..];
            if (data == "[DONE]") break;

            JsonDocument? doc = null;
            try
            {
                doc = JsonDocument.Parse(data);
            }
            catch (JsonException)
            {
                continue;
            }

            using (doc)
            {
                var root = doc.RootElement;

                if (!root.TryGetProperty("type", out var typeProp)) continue;
                if (UsageIn(root, typeProp.GetString()) is { } usage) yield return AiChunk.Took(usage);
                if (typeProp.GetString() != "content_block_delta") continue;

                if (!root.TryGetProperty("delta", out var delta)) continue;
                if (!delta.TryGetProperty("type", out var deltaTypeProp)) continue;
                if (deltaTypeProp.GetString() != "text_delta") continue;

                if (!delta.TryGetProperty("text", out var textProp)) continue;
                var text = textProp.GetString();
                if (!string.IsNullOrEmpty(text))
                    yield return AiChunk.FromText(text);
            }
        }
    }

    /// <summary>
    /// v0.62: the tokens of the answer: "message_start" tells what was read (and the model), each "message_delta" what was written so
    /// far (its counts are totals, not steps). Any of them may be missing.
    /// </summary>
    private static AiUsage? UsageIn(JsonElement root, string? type)
    {
        var holder = type switch
        {
            "message_start" => root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object ? message : default,
            "message_delta" => root,
            _ => default,
        };
        if (holder.ValueKind != JsonValueKind.Object) return null;
        var model = holder.TryGetProperty("model", out var named) && named.ValueKind == JsonValueKind.String ? named.GetString() : null;
        if (!holder.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object) return model == null ? null : new AiUsage(model);
        long? Count(string name) => usage.TryGetProperty(name, out var count) && count.ValueKind == JsonValueKind.Number && count.TryGetInt64(out var tokens) ? tokens : null;
        return new AiUsage(model, Count("input_tokens"), Count("output_tokens"), Count("cache_creation_input_tokens"), Count("cache_read_input_tokens"));
    }
}

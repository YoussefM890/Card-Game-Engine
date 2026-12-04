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
        var systemPrompt = request.SystemPrompt;
        var temperature = request.Temperature;

        var httpRequest = new HttpRequestMessage(HttpMethod.Post,
            "https://api.anthropic.com/v1/messages");
        httpRequest.Headers.Add("x-api-key", apiKey);
        httpRequest.Headers.Add("anthropic-version", "2023-06-01");

        var body = new
        {
            model = "claude-sonnet-5-5",
            max_tokens = 32000,
            stream = true,
            temperature = temperature,
            system = systemPrompt,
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
}

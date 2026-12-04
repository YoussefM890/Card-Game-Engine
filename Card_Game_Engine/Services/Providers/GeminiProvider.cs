using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Card_Game_Engine.Models.Ai;

namespace Card_Game_Engine.Services.Providers;

public class GeminiProvider : IAiProvider
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public GeminiProvider(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClient = httpClientFactory.CreateClient("AiProxy");
        _config = config;
    }

    public string Id => "gemini";
    public string Label => "Gemini";
    public int Order => 10;
    public bool TakesUserKey => true;
    public bool HasServerKey => !string.IsNullOrWhiteSpace(_config["Ai:GeminiApiKey"]);

    public async IAsyncEnumerable<AiChunk> StreamAsync(
        AiProviderRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var apiKey = ApiKeys.Pick(request, _config["Ai:GeminiApiKey"], "Gemini");
        var messages = request.Messages;
        var systemPrompt = request.SystemPrompt;
        var temperature = request.Temperature;

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/" +
                  $"gemini-3.8-flash:streamGenerateContent?alt=sse";

        var body = new
        {
            contents = messages.Select(m => new
            {
                // CRITICAL: Map "assistant" role to "model" for Gemini (Gemini uses "model" not "assistant")
                role = m.Role == "assistant" ? "model" : m.Role,
                parts = new[] { new { text = m.Content } }
            }),
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            generationConfig = new
            {
                temperature = temperature,
                maxOutputTokens = 32768
            }
        };

        var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        // In a header, not the URL: request URLs end up in logs, and the key may be a user's own.
        httpRequest.Headers.Add("x-goog-api-key", apiKey);
        httpRequest.Content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                ProviderErrors.Describe("Gemini", (int)response.StatusCode, errorBody),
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

            JsonDocument? doc = null;
            try
            {
                doc = JsonDocument.Parse(line["data: ".Length..]);
            }
            catch (JsonException)
            {
                continue;
            }

            using (doc)
            {
                var root = doc.RootElement;

                if (!root.TryGetProperty("candidates", out var candidates)) continue;
                if (candidates.GetArrayLength() == 0) continue;

                var firstCandidate = candidates[0];
                if (!firstCandidate.TryGetProperty("content", out var content)) continue;
                if (!content.TryGetProperty("parts", out var parts)) continue;
                if (parts.GetArrayLength() == 0) continue;

                if (!parts[0].TryGetProperty("text", out var textProp)) continue;
                var text = textProp.GetString();

                if (!string.IsNullOrEmpty(text))
                    yield return AiChunk.FromText(text);
            }
        }
    }
}

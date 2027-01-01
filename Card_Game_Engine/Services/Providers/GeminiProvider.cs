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

        // v0.63: an answer is whole when Gemini says why it stopped (without a "finishReason" it hasn't): a stream that just ends broke off
        string? stop = null, model = null;
        await foreach (JsonElement? said in AnswerStream.Events(response, Label, ct))
        {
            if (said.In("error") is { } error) throw ProviderErrors.InTheMiddle(Label, error);
            if (said.In("promptFeedback").Word("blockReason") is { } blocked) throw ProviderErrors.Refused(Label, blocked);
            if (said.Word("modelVersion") is { } answers && answers != model) yield return AiChunk.Took(new AiUsage(model = answers));
            var candidate = said.In("candidates").First();
            if (candidate.In("content").In("parts").First().Word("text") is { Length: > 0 } text) yield return AiChunk.FromText(text);
            stop = candidate.Word("finishReason") ?? stop;
        }

        switch (stop)
        {
            case "STOP": break;
            case "MAX_TOKENS" or "CONTINUATION": yield return AiChunk.HitLengthLimit(); break;
            case null: throw new HttpRequestException(ProviderErrors.BrokeOff(Label));
            case "SAFETY" or "RECITATION" or "BLOCKLIST" or "PROHIBITED_CONTENT" or "SPII" or "ESCALATION": throw ProviderErrors.Refused(Label, stop);
            default: throw ProviderErrors.StoppedEarly(Label, stop);
        }
    }
}

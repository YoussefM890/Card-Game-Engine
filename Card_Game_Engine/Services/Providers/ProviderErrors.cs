using System.Text.Json;

namespace Card_Game_Engine.Services.Providers;

/// <summary>Turns an AI provider's error into a sentence the chat can show (the real reason, not raw JSON).</summary>
public static class ProviderErrors
{
    public static string Describe(string provider, int status, string body) =>
        Said(provider, status, MessageOf(body) ?? (body.Length > 300 ? body[..300] + "…" : body));

    /// <summary>v0.63: an error the provider reports in the middle of an answer, when all seemed well at first.</summary>
    /// <param name="error">Gemini's has the number the error would have had at the start ("code"), Claude's a word for it ("type").</param>
    public static HttpRequestException InTheMiddle(string provider, JsonElement? error)
    {
        var status = (int?)error.Count("code") ?? error.Word("type") switch
        {
            "overloaded_error" => 529,
            "rate_limit_error" => 429,
            "authentication_error" or "permission_error" => 401,
            _ => 500,
        };
        return new HttpRequestException(Said(provider, status, error.Word("message") ?? ""));
    }

    /// <summary>v0.63: the answer ended and nobody said why.</summary>
    public static string BrokeOff(string provider) => $"{provider}: the connection ended before the answer was whole.";

    /// <summary>v0.63: the provider doesn't let its AI go on with this.</summary>
    public static HttpRequestException Refused(string provider, string why) =>
        new($"{provider}: the AI stopped, because it may not write about something in this chat ({why}). Try it in other words.");

    /// <summary>v0.63: the AI stopped for another reason than having said all.</summary>
    public static HttpRequestException StoppedEarly(string provider, string why) => new($"{provider}: the AI stopped before its answer was whole ({why}).");

    private static string Said(string provider, int status, string message)
    {
        var kind = status switch
        {
            429 => "quota or rate limit reached",
            401 or 403 => "the API key was refused",
            503 or 529 => "it is too busy at the moment",
            >= 500 => "the service is having problems",
            _ => $"error {status}",
        };
        return $"{provider}: {kind}. {message}".Trim();
    }

    /// <summary>The "message" of a JSON error body ({"error": {"message": ...}} and similar), if there is one.</summary>
    private static string? MessageOf(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0) root = root[0];
            if (root.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String) return error.GetString();
                if (error.TryGetProperty("message", out var m)) return m.GetString();
            }

            return root.TryGetProperty("message", out var msg) ? msg.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

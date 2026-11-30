using System.Text.Json;

namespace Card_Game_Engine.Services.Providers;

/// <summary>Turns an AI provider's HTTP error into a sentence the chat can show (the real reason, not raw JSON).</summary>
public static class ProviderErrors
{
    public static string Describe(string provider, int status, string body)
    {
        var message = MessageOf(body) ?? (body.Length > 300 ? body[..300] + "…" : body);
        var kind = status switch
        {
            429 => "quota or rate limit reached",
            401 or 403 => "the API key was refused",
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

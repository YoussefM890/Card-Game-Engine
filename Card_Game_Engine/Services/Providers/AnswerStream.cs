using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Card_Game_Engine.Services.Providers;

/// <summary>v0.63: reads the answer an AI provider streams (Server-Sent Events, one JSON object in each "data:" line).</summary>
public static class AnswerStream
{
    private const int LongestStray = 20_000;

    /// <summary>
    /// The events of an answer, in order. What stands there without "data:" comes last, when it is JSON: Gemini may send an error in the
    /// middle of an answer that way. A connection that breaks is an <see cref="HttpRequestException"/>, as any error of a provider.
    /// </summary>
    public static async IAsyncEnumerable<JsonElement> Events(HttpResponseMessage response, string provider, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        var stray = new StringBuilder();
        while (await NextLine(reader, provider, ct) is { } line)
        {
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                if (Json(line["data:".Length..]) is { } said) yield return said;
            }
            else if (!IsField(line) && stray.Length < LongestStray) stray.AppendLine(line);
        }

        if (Json(stray.ToString()) is { } last) yield return last;
    }

    private static bool IsField(string line) =>
        line.StartsWith(':') || new[] { "event:", "id:", "retry:" }.Any(field => line.StartsWith(field, StringComparison.Ordinal));

    /// <summary>Null at the end of the stream. (EndOfStream would block a thread that waits for data.)</summary>
    private static async Task<string?> NextLine(StreamReader reader, string provider, CancellationToken ct)
    {
        try
        {
            return await reader.ReadLineAsync(ct);
        }
        catch (IOException e)
        {
            throw new HttpRequestException(ProviderErrors.BrokeOff(provider), e);
        }
    }

    private static JsonElement? Json(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            using var read = JsonDocument.Parse(text);
            var root = read.RootElement.ValueKind == JsonValueKind.Array && read.RootElement.GetArrayLength() > 0 ? read.RootElement[0] : read.RootElement;
            return root.ValueKind == JsonValueKind.Object ? root.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // ---- To look into an event: null when it isn't there or is something else ----

    public static JsonElement? In(this JsonElement? holder, string name) =>
        holder is { ValueKind: JsonValueKind.Object } held && held.TryGetProperty(name, out var found) && found.ValueKind != JsonValueKind.Null ? found : null;

    public static JsonElement? First(this JsonElement? list) => list is { ValueKind: JsonValueKind.Array } held && held.GetArrayLength() > 0 ? held[0] : null;

    public static string? Word(this JsonElement? holder, string name) => holder.In(name) is { ValueKind: JsonValueKind.String } word ? word.GetString() : null;

    public static long? Count(this JsonElement? holder, string name) =>
        holder.In(name) is { ValueKind: JsonValueKind.Number } count && count.TryGetInt64(out var number) ? number : null;
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: what counts in a game, in its file: one line is a text ("me.Score") that bots follow exactly, several are a
/// list of texts, and practice finds out how much each of them counts. Empty lines are left out.
/// </summary>
public sealed class WhatCountsConverter : JsonConverter<List<string>?>
{
    public override List<string>? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var lines = new List<string>();
        void Add(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Array) foreach (var item in value.EnumerateArray()) Add(item);
            else if (value.ValueKind is JsonValueKind.String or JsonValueKind.Number && value.ToString().Trim() is { Length: > 0 } line) lines.Add(line);
        }

        using var read = JsonDocument.ParseValue(ref reader);
        Add(read.RootElement);
        return lines.Count == 0 ? null : lines;
    }

    public override void Write(Utf8JsonWriter writer, List<string>? value, JsonSerializerOptions options)
    {
        if (value is not { Count: > 0 }) writer.WriteNullValue();
        else if (value.Count == 1) writer.WriteStringValue(value[0]);
        else
        {
            writer.WriteStartArray();
            foreach (var line in value) writer.WriteStringValue(line);
            writer.WriteEndArray();
        }
    }
}

/// <summary>What practice found about one line.</summary>
/// <param name="Effect">more, less (is better), none (it makes almost no difference), unclear, or broken (it doesn't work).</param>
/// <param name="Share">How much it counts, from 0 to 1 (the line that counts most).</param>
/// <param name="Says">The same in words, for the maker: "More is better, counts a lot".</param>
public sealed record LineFinding(string Line, string Effect, double Share, string Says);

/// <summary>What practice found about several lines of what counts: exactly what the bots then go by.</summary>
/// <param name="Games">Practice games that ended.</param>
/// <param name="Problem">Why practice can't tell (null: it can), in words for the maker. Bots then only look at who wins.</param>
/// <param name="Hand">The cards in hand, which bots always look at beside the lines (null: no hands differ, or a line says it already).</param>
public sealed record WhatCountsFindings(int Games, string? Problem, IReadOnlyList<LineFinding> Lines, LineFinding? Hand = null);

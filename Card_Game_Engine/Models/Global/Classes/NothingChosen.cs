using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// v0.49: a rule step (or trigger) saved with nothing chosen yet. The builder writes it as <c>"id": null</c>; before
/// v0.49 that made the whole game unreadable ("could not be converted to System.Int32"), so one half-made step lost
/// the person the game. It is read as <see cref="Id"/> wherever a game is read (the converter sits on the property,
/// so every reader agrees: checks, Simulate, a room, the names endpoints), written back as null, named by the
/// checker as a warning, and never matches nor runs when playing (no trigger or action has this id).
/// </summary>
public static class NothingChosen
{
    /// <summary>
    /// The id of a step with nothing chosen. Not negative, because a negative trigger id is one of the game's
    /// buttons; no trigger or action will ever have it.
    /// </summary>
    public const int Id = int.MaxValue;
}

/// <summary>Reads a step's id: a number, or null / empty for <see cref="NothingChosen"/> (written back as null).</summary>
public sealed class StepIdConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return NothingChosen.Id;
            case JsonTokenType.Number:
                return reader.GetInt32();
            case JsonTokenType.String:
                var text = reader.GetString();
                if (string.IsNullOrWhiteSpace(text)) return NothingChosen.Id;
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return number;
                throw new JsonException($"A step's id is a number, not \"{text}\".");
            default:
                throw new JsonException($"A step's id is a number, not {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
    {
        if (value == NothingChosen.Id) writer.WriteNullValue();
        else writer.WriteNumberValue(value);
    }
}

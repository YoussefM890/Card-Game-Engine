namespace Card_Game_Engine.Engine.Files;

/// <summary>
/// v0.57: what a file really is, told from its first bytes. Whoever sent it may say anything; a browser is only ever
/// given the type found here. No SVG: one opened at its own address could run a script on our site.
/// </summary>
public static class GameFileType
{
    public const string WebP = "image/webp", Png = "image/png", Jpeg = "image/jpeg";
    public const string Mp3 = "audio/mpeg", M4a = "audio/mp4", Wav = "audio/wav", Aac = "audio/aac";

    /// <summary>The types a kind of file may have: what every phone and browser CGE runs on can show or play.</summary>
    public static IReadOnlyList<string> Of(string? kind) => kind switch
    {
        GameFiles.Picture => new[] { WebP, Png, Jpeg },
        GameFiles.Sound or GameFiles.Music => new[] { Mp3, M4a, Wav, Aac },
        _ => Array.Empty<string>(),
    };

    /// <summary>The type of these bytes, or null when they are none of the above.</summary>
    public static string? Find(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12) return null;
        if (bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return Png;
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return Jpeg;
        if (bytes[..4].SequenceEqual("RIFF"u8))
            return bytes[8..12].SequenceEqual("WEBP"u8) ? WebP : bytes[8..12].SequenceEqual("WAVE"u8) ? Wav : null;
        if (bytes[4..8].SequenceEqual("ftyp"u8)) return M4a;
        if (bytes[..3].SequenceEqual("ID3"u8)) return Mp3;
        // the start of a sound frame: eleven ones, then which layer (MP3 is layer III; none at all is AAC)
        if (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0)
            return (bytes[1] & 0x06) switch { 0x02 => Mp3, 0x00 when (bytes[1] & 0xF0) == 0xF0 => Aac, _ => null };
        return null;
    }
}

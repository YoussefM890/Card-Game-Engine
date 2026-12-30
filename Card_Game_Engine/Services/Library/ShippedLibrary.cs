using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Card_Game_Engine.Services.Library;

/// <summary>One game of the app's own files.</summary>
/// <param name="Replaces">Versions made on the page (by their content) that this one takes over from: a repair made for exactly them.</param>
public sealed record ShippedGame(string Id, LibraryDraft Draft, string Added, string Updated, IReadOnlyList<string> Replaces);

/// <summary>
/// v0.62: the Library as the app's own files have it (assets/library): what a new database is filled with, and what is shown
/// when there is none. The live Library is the database; see <see cref="LibraryStore"/>.
/// </summary>
public sealed partial class ShippedLibrary
{
    private readonly string _assets;

    /// <param name="assets">The folder "assets" as this server hands it out.</param>
    public ShippedLibrary(string assets) => _assets = assets;

    /// <summary>The source copy while the app is being built, the built one otherwise.</summary>
    public static ShippedLibrary Of(string contentRoot) => new(
        new[] { Path.Combine(contentRoot, "ClientApp", "src", "assets"), Path.Combine(contentRoot, "wwwroot", "assets") }
            .FirstOrDefault(Directory.Exists) ?? Path.Combine(contentRoot, "wwwroot", "assets"));

    /// <summary>The bytes of one of the app's own files ("assets/game-files/..."), or null.</summary>
    public byte[]? File(string? address)
    {
        if (address == null || !Address().IsMatch(address)) return null;
        var path = Path.Combine(_assets, Path.Combine(address.Split('/')[1..]));
        return System.IO.File.Exists(path) ? System.IO.File.ReadAllBytes(path) : null;
    }

    /// <summary>Whether the app has a file of its own at this address (a card's picture: "assets/cards/...").</summary>
    public bool Has(string address) => Address().IsMatch(address) && System.IO.File.Exists(Path.Combine(_assets, Path.Combine(address.Split('/')[1..])));

    /// <summary>Every game of the app's files. One that can't be read is left out and told.</summary>
    /// <param name="keep">Takes a picture's bytes and says its hash.</param>
    public IEnumerable<ShippedGame> Games(Func<byte[], string?> keep, Action<string> tell)
    {
        var index = Path.Combine(_assets, "library", "index.json");
        if (!System.IO.File.Exists(index)) yield break;
        foreach (var entry in (JsonNode.Parse(System.IO.File.ReadAllText(index)) as JsonArray ?? new JsonArray()).OfType<JsonObject>())
        {
            ShippedGame? game = null;
            try
            {
                game = Read(entry, keep);
            }
            catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or NullReferenceException or FormatException)
            {
                tell($"The Library game \"{entry["id"]}\" of the app's files was left out: {e.Message}");
            }

            if (game != null) yield return game;
        }
    }

    private ShippedGame Read(JsonObject entry, Func<byte[], string?> keep)
    {
        var folder = Path.Combine(_assets, "library");
        var file = System.IO.File.ReadAllText(Path.Combine(folder, Path.GetFileName(entry["file"]!.GetValue<string>())));
        var pictures = Texts(entry["pictures"]).Select(p => Path.Combine(folder, "pictures", Path.GetFileName(p)))
            .Where(System.IO.File.Exists).Select(p => keep(System.IO.File.ReadAllBytes(p))).OfType<string>().ToList();
        var draft = new LibraryDraft(entry["title"]!.GetValue<string>(), entry["description"]?.GetValue<string>() ?? "", Texts(entry["tags"]),
            (JsonObject)JsonNode.Parse(file, documentOptions: new JsonDocumentOptions { MaxDepth = 64 })!, pictures);
        return new ShippedGame(entry["id"]!.GetValue<string>(), draft, entry["added"]?.GetValue<string>() ?? "", entry["updated"]?.GetValue<string>() ?? "",
            Texts(entry["replaces"]));
    }

    private static List<string> Texts(JsonNode? list) => (list as JsonArray)?.OfType<JsonValue>().Select(v => v.GetValue<string>()).ToList() ?? new();

    [GeneratedRegex(@"^assets/(game-files|cards)/[a-z0-9_\-]+(/[a-z0-9_\-]+)*\.[a-z0-9]{2,5}$")]
    private static partial Regex Address();
}

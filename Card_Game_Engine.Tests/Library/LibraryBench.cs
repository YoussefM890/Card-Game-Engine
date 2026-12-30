using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Services.Library;
using Card_Game_Engine.Tests.Simulation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Library;

/// <summary>A Library of its own for a test: a folder with an app's files (some of the real games) and one for the database.</summary>
public sealed class LibraryBench : IDisposable
{
    private static readonly string RealAssets = Path.GetDirectoryName(LibraryGamesTests.Folder())!;

    public string Root { get; } = Directory.CreateTempSubdirectory("cge-library-").FullName;
    public string Assets => Path.Combine(Root, "wwwroot", "assets");
    public string Folder => Path.Combine(Root, "data");
    public string File => Path.Combine(Folder, "library.db");
    public string[] Copies => Directory.GetFiles(Path.Combine(Folder, "copies"), "*.db").Order().ToArray();

    /// <param name="games">Real Library games the app of this test brings along, with the pictures and sounds they name.</param>
    public LibraryBench(params string[] games)
    {
        var library = Directory.CreateDirectory(Path.Combine(Assets, "library")).FullName;
        System.IO.File.WriteAllText(Path.Combine(Root, "wwwroot", "index.html"), "<p>the page</p>");
        TakeAsset("assets/cards/backs/war.webp"); // (Game() has it)
        var index = JsonNode.Parse(System.IO.File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "index.json")))!.AsArray();
        var mine = new JsonArray();
        foreach (var id in games)
        {
            var entry = index.Single(g => $"{g!["id"]}" == id)!.DeepClone();
            mine.Add(entry);
            System.IO.File.WriteAllText(Path.Combine(library, $"{entry["file"]}"), Text(id));
            foreach (Match address in Regex.Matches(Text(id), @"assets/(cards|game-files)/[a-z0-9_\-/]+\.[a-z0-9]+")) TakeAsset(address.Value);
        }

        System.IO.File.WriteAllText(Path.Combine(library, "index.json"), mine.ToJsonString());
    }

    /// <summary>Another text for one of the app's own games, as a push would bring it.</summary>
    public void Push(string id, Action<JsonObject> change)
    {
        var file = Path.Combine(Assets, "library", $"{id}.json");
        var game = JsonNode.Parse(System.IO.File.ReadAllText(file))!.AsObject();
        change(game);
        System.IO.File.WriteAllText(file, game.ToJsonString());
    }

    private void TakeAsset(string address)
    {
        var path = Path.Combine(address.Split('/')[1..]);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Assets, path))!);
        System.IO.File.Copy(Path.Combine(RealAssets, path), Path.Combine(Assets, path), true);
    }

    public LibraryStore Open() => new(Folder, new ShippedLibrary(Assets), NullLogger<LibraryStore>.Instance);

    private static string Text(string id) => System.IO.File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), $"{id}.json"));

    /// <summary>A game that works and names no file of its own.</summary>
    public static JsonObject Game()
    {
        var game = JsonNode.Parse(Text("war"))!.AsObject();
        game.Remove("files");
        foreach (var name in new[] { "table", "music" }) game["appearance"]!.AsObject().Remove(name); // (they are files of its own)
        return game;
    }

    public static LibraryDraft Draft(string title, JsonObject? game = null, params string[] pictures) =>
        new(title, "A test.", new[] { "luck" }, game ?? Game(), pictures);

    /// <summary>Bytes that begin like a picture (WebP), each with another number.</summary>
    public static byte[] Picture(int number, int size = 400)
    {
        var bytes = new byte[size];
        new Random(number).NextBytes(bytes);
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    public static string Hash(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    public void Dispose()
    {
        foreach (var file in Directory.GetFiles(Root, "*", SearchOption.AllDirectories)) System.IO.File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, true);
    }
}

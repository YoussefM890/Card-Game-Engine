using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.61: whether each Library game still works with the app as it is now. Nobody keeps a list of that by hand: the file is
/// read and checked like a game in the builder, once for each change of it.
/// </summary>
public class LibraryHealth
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly string _folder;
    private readonly ConcurrentDictionary<(string File, DateTime Written), Lazy<string?>> _known = new();

    public LibraryHealth(IWebHostEnvironment env) : this(Folder(env.ContentRootPath))
    {
    }

    public LibraryHealth(string folder) => _folder = folder;

    /// <summary>The Library as this server hands it out: the source copy in development, the built one otherwise.</summary>
    private static string Folder(string root) =>
        new[] { Path.Combine(root, "ClientApp", "src", "assets", "library"), Path.Combine(root, "wwwroot", "assets", "library") }
            .FirstOrDefault(Directory.Exists) ?? root;

    /// <summary>What is wrong with each game that doesn't work any more, by its id (empty: all work).</summary>
    public Dictionary<string, string> Problems()
    {
        var index = Path.Combine(_folder, "index.json");
        if (!File.Exists(index)) return new();
        var games = JsonNode.Parse(File.ReadAllText(index))!.AsArray();
        return games.AsParallel().WithDegreeOfParallelism(2)
            .Select(g => (Id: g!["id"]!.GetValue<string>(), Problem: Problem(g["file"]!.GetValue<string>())))
            .Where(g => g.Problem != null).ToDictionary(g => g.Id, g => g.Problem!);
    }

    private string? Problem(string name)
    {
        var file = Path.Combine(_folder, Path.GetFileName(name));
        if (!File.Exists(file)) return "Its file is missing.";
        return _known.GetOrAdd((file, File.GetLastWriteTimeUtc(file)), _ => new Lazy<string?>(() => Check(File.ReadAllText(file)))).Value;
    }

    /// <summary>Why a game of this file can't be played as it was meant (null: it can).</summary>
    public static string? Check(string json)
    {
        try
        {
            var game = JsonSerializer.Deserialize<CreateGame>(json, Web);
            if (game == null) return "Its file is empty.";
            return GameChecker.Check(game).FirstOrDefault(c => c.Severity == CheckSeverityEnum.Error)?.Message;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NullReferenceException or KeyNotFoundException or ArgumentException)
        {
            return "Its file can't be read any more.";
        }
    }
}

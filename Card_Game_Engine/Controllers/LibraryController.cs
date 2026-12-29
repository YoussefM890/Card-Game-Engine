using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// "Add to Library": writes a game, its pictures and its entry in index.json into the app's source
/// (ClientApp/src/assets/library), so committing ships it to everyone. Only where the server runs from the source
/// folder in Development (the PO's PC); a hosted server has no such folder and refuses.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public partial class LibraryController : ControllerBase
{
    private const int MaxPictures = 4;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions Pretty = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IWebHostEnvironment _env;

    public LibraryController(IWebHostEnvironment env)
    {
        _env = env;
    }

    /// <summary>The library folder in the app's source, or null when this server can't add games.</summary>
    private string? SourceFolder
    {
        get
        {
            if (!_env.IsDevelopment()) return null;
            var assets = Path.Combine(_env.ContentRootPath, "ClientApp", "src", "assets");
            return Directory.Exists(assets) ? Path.Combine(assets, "library") : null;
        }
    }

    [HttpGet("can-add")]
    public object CanAdd() => new { canAdd = SourceFolder != null };

    /// <summary>v0.61: what is wrong with each game that doesn't work any more, by its id (empty: all work).</summary>
    [HttpGet("problems")]
    public Task<Dictionary<string, string>> Problems([FromServices] LibraryHealth health) => Task.Run(health.Problems);

    public record AddRequest(string Title, string? Description, List<string>? Tags, JsonElement Game,
        List<string>? Pictures)
    {
        /// <summary>v0.57: the game's own files (their bytes in base64, by hash): they become files of the app.</summary>
        public Dictionary<string, string>? FileData { get; init; }
    }

    [HttpPost]
    public async Task<IActionResult> Add([FromBody] AddRequest request)
    {
        var folder = SourceFolder;
        if (folder == null) return NotFound(new { error = "Games can only be added to the library on the development server." });

        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0) return BadRequest(new { error = "Give the game a title." });

        CreateGame? game;
        try
        {
            game = request.Game.Deserialize<CreateGame>(Web);
        }
        catch (JsonException e)
        {
            return BadRequest(new { error = $"The game can't be read: {e.Message}" });
        }
        if (game == null) return BadRequest(new { error = "No game was sent." });

        var errors = GameChecker.Check(game).Where(c => c.Severity == CheckSeverityEnum.Error).ToList();
        if (errors.Count > 0)
            return BadRequest(new { error = "Fix the checker's errors first: " + string.Join(" ", errors.Select(e => e.Message)) });

        var id = Slug(title);
        Directory.CreateDirectory(Path.Combine(folder, "pictures"));

        // The game, under the library title
        var gameNode = JsonNode.Parse(request.Game.GetRawText())!.AsObject();
        gameNode["name"] = title;
        if (await WriteOwnFiles(gameNode, id, Path.Combine(folder, "..", "game-files", id), request.FileData ?? new()) is { } missing)
            return BadRequest(new { error = missing });
        await System.IO.File.WriteAllTextAsync(Path.Combine(folder, id + ".json"), gameNode.ToJsonString(Pretty));

        // Pictures (WebP data URLs from the browser): replace the game's old set
        foreach (var old in Directory.GetFiles(Path.Combine(folder, "pictures"), id + "-*.webp")) System.IO.File.Delete(old);
        var pictures = new List<string>();
        foreach (var (data, i) in (request.Pictures ?? new()).Take(MaxPictures).Select((d, i) => (d, i)))
        {
            var bytes = DataUrlBytes(data);
            if (bytes == null) continue;
            var name = $"{id}-{i + 1}.webp";
            await System.IO.File.WriteAllBytesAsync(Path.Combine(folder, "pictures", name), bytes);
            pictures.Add("pictures/" + name);
        }

        // index.json: this game's entry replaces an older one with the same id
        var indexPath = Path.Combine(folder, "index.json");
        var index = System.IO.File.Exists(indexPath)
            ? JsonNode.Parse(await System.IO.File.ReadAllTextAsync(indexPath))!.AsArray()
            : new JsonArray();
        // A game with variants says its range of players ("2 to 4 players")
        var seats = new List<int> { game.Players.Count };
        seats.AddRange((game.Variants ?? new()).Select(v => VariantGames.Of(game, v.Id).Game?.Players.Count ?? game.Players.Count));
        var entry = new JsonObject
        {
            ["id"] = id,
            ["file"] = id + ".json",
            ["title"] = title,
            ["description"] = request.Description?.Trim() ?? "",
            ["players"] = seats.Min(),
            ["teams"] = game.Teams?.Count ?? 0,
            ["tags"] = new JsonArray((request.Tags ?? new()).Select(t => (JsonNode?)t.Trim().ToLowerInvariant())
                .Where(t => t!.GetValue<string>().Length > 0).ToArray()),
            ["pictures"] = new JsonArray(pictures.Select(p => (JsonNode?)p).ToArray()),
            ["added"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["updated"] = AppVersion.Now,
        };
        if (seats.Max() > seats.Min()) entry["playersMax"] = seats.Max();
        var existing = index.Select((n, i) => (n, i)).FirstOrDefault(x => x.n?["id"]?.GetValue<string>() == id);
        if (existing.n != null)
        {
            entry["added"] = existing.n["added"]?.GetValue<string>() ?? entry["added"]!.GetValue<string>();
            index[existing.i] = entry;
        }
        else
        {
            index.Add(entry);
        }
        await System.IO.File.WriteAllTextAsync(indexPath, index.ToJsonString(Pretty));

        return Ok(new { id, replaced = existing.n != null });
    }

    /// <summary>
    /// v0.57: the game's own files are written beside the app's other assets and the game points there (src instead of
    /// hash), so a Library game has nothing to send when it is played. Says which file it can't write (null: all are there).
    /// </summary>
    private static async Task<string?> WriteOwnFiles(JsonObject game, string id, string folder, Dictionary<string, string> data)
    {
        var lists = new[] { game["files"] }.Concat((game["variants"] as JsonArray ?? new JsonArray()).Select(v => v?["changes"]?["files"]));
        foreach (var (key, file) in lists.OfType<JsonObject>().SelectMany(l => l.ToList()))
        {
            if (file is not JsonObject one || one["hash"]?.GetValue<string>() is not { } hash) continue;
            if (!GameFiles.IsId(key) || !data.TryGetValue(hash, out var base64)) return $"The file \"{key}\" isn't here. Add it again on the page Look & sound.";
            var bytes = Convert.FromBase64String(base64);
            var extension = GameFileType.Find(bytes) switch
            {
                GameFileType.WebP => "webp", GameFileType.Png => "png", GameFileType.Jpeg => "jpg",
                GameFileType.Mp3 => "mp3", GameFileType.M4a => "m4a", GameFileType.Wav => "wav", GameFileType.Aac => "aac", _ => null,
            };
            if (extension == null) return $"The file \"{key}\" is no picture or sound the app can use.";
            Directory.CreateDirectory(folder);
            await System.IO.File.WriteAllBytesAsync(Path.Combine(folder, $"{key}.{extension}"), bytes);
            one.Remove("hash");
            one["src"] = $"assets/game-files/{id}/{key}.{extension}";
        }

        return null;
    }

    private static byte[]? DataUrlBytes(string dataUrl)
    {
        var comma = dataUrl.IndexOf(',');
        if (comma < 0 || !dataUrl.StartsWith("data:image/")) return null;
        try
        {
            return Convert.FromBase64String(dataUrl[(comma + 1)..]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>"Crown & Sabotage" → "crown-sabotage".</summary>
    private static string Slug(string title)
    {
        var slug = NotSlug().Replace(title.ToLowerInvariant(), "-").Trim('-');
        return slug.Length > 0 ? slug[..Math.Min(slug.Length, 60)] : "game";
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();
}

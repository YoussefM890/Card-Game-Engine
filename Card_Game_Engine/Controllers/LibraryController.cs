using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// v0.62: the ready-made games for everyone, out of the database (<see cref="LibraryStore"/>). Nothing here changes anything, and
/// a game only the owner sees doesn't exist here. Changing: <see cref="OwnerLibraryController"/>.
/// </summary>
[ApiController]
[Route("api/library")]
public class LibraryController : ControllerBase
{
    private readonly LibraryStore _library;

    public LibraryController(LibraryStore library) => _library = library;

    /// <summary>A game as the first page lists it.</summary>
    public static object Entry(LibraryGame game) => new
    {
        game.Id, game.Current.Title, game.Current.Description, game.Current.Players, game.Current.PlayersMax, game.Current.Teams, game.Current.Tags,
        game.Current.Pictures, game.Added, Updated = game.Current.App, Version = game.Current.Number, OnlyMe = game.Everyone ? (bool?)null : true,
    };

    [HttpGet]
    public IActionResult List()
    {
        var now = _library.Now;
        return Unchanged(now.Mark) ?? Ok(now.Games.Values.Where(g => g.Everyone).Select(Entry));
    }

    /// <summary>What is wrong with each game that doesn't work any more, by its id (empty: all work).</summary>
    [HttpGet("problems")]
    public Task<Dictionary<string, string>> Problems([FromServices] LibraryHealth health) => Task.Run(() => health.Problems());

    [HttpGet("games/{id}")]
    public IActionResult Game(string id) =>
        _library.Now.ForEveryone(id) is { } game
            ? Unchanged(game.Current.Content[..16]) ?? Text(this, _library.Json(id, game.Current.Number))
            : NotFound();

    /// <summary>A picture, sound or tune. Its address is its content, so a browser keeps it for good.</summary>
    [HttpGet("files/{hash}")]
    public IActionResult File(string hash, [FromServices] OwnerAccess owner)
    {
        if (_library.FileOf(hash) is not { } found || !found.Everyone && !owner.IsOwner(HttpContext))
        {
            Response.Headers.CacheControl = "no-store";
            return NotFound();
        }

        Response.Headers.CacheControl = found.Everyone ? "public, max-age=31536000, immutable" : "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return File(found.File.Bytes, found.File.Type, enableRangeProcessing: true);
    }

    /// <summary>The browser asks each time and is told when nothing is new.</summary>
    private IActionResult? Unchanged(string mark)
    {
        var tag = $"\"{mark}\"";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.ETag = tag;
        return Request.Headers.IfNoneMatch.ToString().Split(',').Any(t => t.Trim() is var one && (one == tag || one == "W/" + tag))
            ? StatusCode(StatusCodes.Status304NotModified)
            : null;
    }

    /// <summary>A game's text goes out as it is kept (Brotli) to a browser that takes it like that.</summary>
    internal static IActionResult Text(ControllerBase from, byte[]? packed)
    {
        if (packed == null) return from.NotFound();
        from.Response.Headers.Vary = "Accept-Encoding";
        if (!from.Request.Headers.AcceptEncoding.ToString().Split(',').Any(e => e.Trim().Split(';')[0] == "br"))
            return LibraryDatabase.Unpack(packed) is { } text ? from.Content(text, "application/json") : from.NotFound();
        from.Response.Headers.ContentEncoding = "br";
        return from.File(packed, "application/json");
    }
}

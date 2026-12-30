using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.62: signing in to the owner's page (/manage). Everything under api/owner stands behind <see cref="OwnerGate"/>.</summary>
[ApiController]
[Route("api/owner")]
public class OwnerController : ControllerBase
{
    private readonly OwnerAccess _owner;

    public OwnerController(OwnerAccess owner) => _owner = owner;

    /// <summary>What this browser may do. A visitor learns only whether somebody could sign in here.</summary>
    [HttpGet("me")]
    [OpenToVisitors]
    public object Me() => new
    {
        signedIn = _owner.IsOwner(HttpContext), needsPassword = !_owner.IsMaker(HttpContext), local = _owner.IsLocal(HttpContext),
        canSignIn = _owner.HasPassword, tooShort = _owner.PasswordTooShort, app = AppVersion.Now, mark = _owner.ServerMark,
    };

    public record SignInRequest(string? Password, bool Stay);

    [HttpPost("sign-in")]
    [OpenToVisitors]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> SignIn([FromBody] SignInRequest request, [FromServices] CallerAddress caller)
    {
        var answer = await _owner.SignIn(request.Password, caller.Of(HttpContext), HttpContext.RequestAborted);
        if (answer.Token is { } token)
        {
            Response.Cookies.Append(OwnerAccess.CookieName(HttpContext), token, Cookie(request.Stay ? OwnerAccess.StaysSignedIn : null));
            return NoContent();
        }

        if (answer.Wait is { } wait)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes));
            Response.Headers.RetryAfter = $"{(int)Math.Ceiling(wait.TotalSeconds)}";
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = $"That was wrong too often. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.", minutes });
        }

        if (answer.Busy) return StatusCode(StatusCodes.Status429TooManyRequests, new { error = "Too many people are trying to sign in. Try again in a moment." });
        return Unauthorized(new { error = _owner.HasPassword ? "That is not the password." : "Nobody can sign in on this server: it has no password." });
    }

    [HttpPost("sign-out")]
    public IActionResult Leave([FromQuery] bool everywhere = false)
    {
        var name = OwnerAccess.CookieName(HttpContext);
        if (everywhere) _owner.SignOutEverywhere(); else _owner.SignOut(Request.Cookies[name]);
        Response.Cookies.Delete(name, Cookie(null));
        return NoContent();
    }

    private CookieOptions Cookie(TimeSpan? stays) => new()
    {
        HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/", MaxAge = stays, IsEssential = true,
    };
}

/// <summary>v0.62: the owner's Library: every game with all its versions, and what can be done with them.</summary>
[ApiController]
[Route("api/owner/library")]
public class OwnerLibraryController : ControllerBase
{
    private readonly LibraryStore _library;

    public OwnerLibraryController(LibraryStore library) => _library = library;

    private static object Whole(LibraryGame game) => new { game.Id, game.Everyone, game.Added, game.Offered, Current = game.Current.Number, game.Versions };

    [HttpGet]
    public object All([FromServices] OwnerAccess owner)
    {
        var (last, changed, remind) = _library.Downloads(DateTime.UtcNow);
        return new
        {
            games = _library.Now.Games.Values.Select(Whole), closed = _library.Closed, notice = _library.Notice, lastCopy = _library.LastCopy,
            app = AppVersion.Now, wrongTries = owner.Wrong, downloads = new { last, changed, remind },
        };
    }

    // ---- Everything as one file ----

    /// <summary>The whole Library as one zip. It is finished before the first byte is sent, so half of one never looks like a whole one.</summary>
    [HttpGet("everything")]
    public async Task<IActionResult> Everything()
    {
        FileStream? file = null;
        try
        {
            var at = DateTime.UtcNow;
            file = WaitingZip.Temporary();
            if (await Task.Run(() => _library.WriteEverything(file)) is { } why)
            {
                await file.DisposeAsync();
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = why });
            }

            file.Position = 0;
            Response.OnCompleted(() =>
            {
                if (!HttpContext.RequestAborted.IsCancellationRequested) _library.Downloaded(at);
                return Task.CompletedTask;
            });
            return File(file, "application/zip", $"library-{at:yyyy-MM-dd}.zip");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (file != null) await file.DisposeAsync();
            return NoRoom();
        }
    }

    /// <summary>Looks at such a file and says what putting it back would do. Changes nothing.</summary>
    [HttpPost("everything")]
    [RequestSizeLimit(WaitingZip.MaxSize)]
    public async Task<IActionResult> Look([FromServices] WaitingZip waiting)
    {
        if (_library.Closed is { } closed) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = closed });
        try
        {
            var (key, zip, why) = await waiting.Take(Request.Body, HttpContext.RequestAborted);
            if (zip == null) return BadRequest(new { error = $"{why} Nothing was changed." });
            var games = await Task.Run(() => _library.Compare(zip));
            return Ok(new { key, zip.Said.Made, zip.Said.App, all = zip.Said.Games.Count, same = zip.Said.Games.Count(g => games.All(other => other.Id != g.Id)), games });
        }
        catch (Exception e) when (e is UnauthorizedAccessException || e is IOException and not BadHttpRequestException)
        {
            return NoRoom();
        }
    }

    private IActionResult NoRoom() => StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "The server has no room for this file. Nothing was changed." });

    public record PutBackRequest(string? Key, Dictionary<string, int?>? Games);

    /// <summary>Puts games of the file that was looked at back: all the chosen ones or none.</summary>
    [HttpPost("everything/put-back")]
    public async Task<IActionResult> PutBack([FromBody] PutBackRequest request, [FromServices] WaitingZip waiting)
    {
        if (waiting.Of(request.Key) is not { } zip) return BadRequest(new { error = "The server hasn't got this file any more. Choose it once more." });
        var answer = await Task.Run(() => _library.PutBack(zip, request.Games ?? new()));
        if (answer.Kind == LibraryAnswerEnum.Done) waiting.Done(request.Key);
        return Answer(answer);
    }

    // ---- One game ----

    /// <summary>The games only the owner sees, as the first page lists them.</summary>
    [HttpGet("hidden")]
    public object Hidden() => _library.Now.Games.Values.Where(g => !g.Everyone).Select(LibraryController.Entry);

    [HttpGet("problems")]
    public Task<Dictionary<string, string>> Problems([FromServices] LibraryHealth health) => Task.Run(() => health.Problems(hidden: true));

    /// <summary>Any version of any game.</summary>
    [HttpGet("games/{id}/{number:int}")]
    public IActionResult Version(string id, int number) => LibraryController.Text(this, _library.Json(id, number));

    [HttpPut("files/{hash}")]
    [RequestSizeLimit(5_000_000)]
    public async Task<IActionResult> Send(string hash)
    {
        if (!GameFiles.IsHash(hash)) return BadRequest(new { error = "This is no file's address." });
        using var bytes = new MemoryStream();
        await Request.Body.CopyToAsync(bytes, HttpContext.RequestAborted);
        return Answer(_library.Keep(hash, bytes.ToArray()));
    }

    public record SaveRequest(string? Id, int? BasedOn, string? Title, string? Description, List<string>? Tags, string? Note, string? MadeWith,
        bool Everyone, JsonElement Game, List<string>? Pictures);

    [HttpPost("games")]
    [RequestSizeLimit(LibraryGate.MaxGame + 64 * 1024)]
    public async Task<IActionResult> Save([FromBody] SaveRequest request)
    {
        if (request.Game.ValueKind != JsonValueKind.Object) return BadRequest(new { error = "No game was sent." });
        JsonObject game;
        try
        {
            // (which of two settings with one name counts would be a guess)
            game = (JsonObject)JsonNode.Parse(request.Game.GetRawText(), documentOptions: new JsonDocumentOptions { MaxDepth = 64, AllowDuplicateProperties = false })!;
        }
        catch (JsonException e)
        {
            return BadRequest(new { error = $"The game can't be read: {e.Message}" });
        }

        var draft = new LibraryDraft(request.Title ?? "", request.Description ?? "", (request.Tags ?? new()).OfType<string>().ToList(),
            game, (request.Pictures ?? new()).OfType<string>().ToList()) { Note = request.Note, MadeWith = request.MadeWith };
        return Answer(await Task.Run(() => _library.Save(request.Id, request.BasedOn, draft, request.Everyone)));
    }

    public record ShowRequest(bool Everyone);

    [HttpPost("games/{id}/show")]
    public IActionResult Show(string id, [FromBody] ShowRequest request) => Answer(_library.Show(id, request.Everyone));

    public record UseRequest(int Number, int? BasedOn);

    [HttpPost("games/{id}/use")]
    public IActionResult Use(string id, [FromBody] UseRequest request) => Answer(_library.Use(id, request.Number, request.BasedOn));

    [HttpPost("games/{id}/keep-mine")]
    public IActionResult KeepMine(string id) => Answer(_library.KeepMine(id));

    [HttpDelete("games/{id}")]
    public IActionResult Remove(string id) => Answer(_library.Remove(id));

    [HttpPost("notice-read")]
    public IActionResult NoticeRead() => Answer(_library.NoticeRead());

    private IActionResult Answer(LibraryAnswer answer) => answer.Kind switch
    {
        LibraryAnswerEnum.Done => answer.Game == null ? NoContent() : Ok(Whole(answer.Game)),
        LibraryAnswerEnum.NotFound => NotFound(new { error = "This game or version isn't in the Library any more." }),
        LibraryAnswerEnum.Refused => BadRequest(new { error = answer.Text }),
        LibraryAnswerEnum.FilesMissing => Conflict(new { missing = answer.Missing }),
        LibraryAnswerEnum.ChangedMeanwhile => Conflict(new
        {
            error = $"{answer.Game!.Current.Title} was changed in the meantime. Look at it again before you change it.", current = answer.Game.Current.Number,
        }),
        _ => StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = answer.Text }),
    };
}

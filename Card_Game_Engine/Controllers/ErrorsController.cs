using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.62: a page of the app tells that something in it broke. Anybody can send anything here, so it is short, seldom and cleaned.</summary>
[ApiController]
[Route("api/errors")]
public class ErrorsController(AppProblems problems, CallerAddress caller) : ControllerBase
{
    /// <param name="Where">The page of the app ("create", "play").</param>
    public record PageError(string? Text, string? Stack, string? Where);

    [HttpPost]
    [RequestSizeLimit(12_000)]
    public IActionResult Post([FromBody] PageError error)
    {
        problems.FromPage(caller.Of(HttpContext), error.Text, error.Stack, error.Where);
        return NoContent();
    }
}

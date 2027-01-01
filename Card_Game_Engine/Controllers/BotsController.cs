using System.Text.Json;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// v0.58, "Let bots practise now" on the Bot goals page. Body: the game with several lines of what counts. Answers what
/// practice found about each line. It waits in the queue of thinking bots, and stops when the page stops waiting.
/// </summary>
[Route("api/[controller]")]
public class BotsController : ControllerBase
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    [HttpPost("practise")]
    public async Task<IActionResult> Practise()
    {
        try
        {
            var game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options, HttpContext.RequestAborted);
            if (game == null || game.Grid.Count == 0 && game.Width * game.Height == 0) return BadRequest(new { error = "There is no game to practise." });
            var found = await BotThinking.Practise(game, HttpContext.RequestAborted);
            return found == null ? BadRequest(new { error = "Practice is for several lines: a single line is followed exactly." }) : Ok(found);
        }
        catch (JsonException e)
        {
            return BadRequest(new { error = $"The game JSON can't be read: {e.Message}" });
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return BadRequest(new { error = $"The game can't be set up: {e.Message}" });
        }
        catch (OperationCanceledException)
        {
            return new EmptyResult(); // (nobody waits for it any more)
        }
    }
}

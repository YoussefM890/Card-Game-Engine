using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Variables;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// Checks a game setup against the engine's fixed rules (no AI involved). It reads the body itself so an
/// incomplete game (missing descriptions...) is still checked instead of rejected by model validation.
/// </summary>
[Route("api/[controller]")]
public class CheckController : ControllerBase
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    [HttpPost]
    public async Task<IActionResult> Post()
    {
        CreateGame? game;
        try
        {
            game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options);
        }
        catch (JsonException e)
        {
            return Ok(new[] { new GameCheck(CheckSeverityEnum.Error, $"The game JSON can't be read: {e.Message}") });
        }

        return Ok(game == null ? new List<GameCheck>() : GameChecker.Check(game));
    }

    /// <summary>
    /// Every deck card with the value of each card variable, worked out by the engine (the builder's
    /// "Show values" table). Problems are listed instead of failing the whole request.
    /// </summary>
    [HttpPost("card-values")]
    public async Task<IActionResult> CardValues()
    {
        CreateGame? game;
        try
        {
            game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options);
        }
        catch (JsonException e)
        {
            return BadRequest(new { problems = new[] { $"The game JSON can't be read: {e.Message}" } });
        }

        return Ok(game == null ? new CardValuesResult(new(), new(), new()) : CardValueReport.For(game));
    }
}

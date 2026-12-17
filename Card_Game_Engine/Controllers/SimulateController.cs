using System.Text.Json;
using Card_Game_Engine.Engine.Simulation;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// Simulate (builder Test page): plays the game many times with random bots on the server and returns the report.
/// Body: the game, as Save &amp; play sends it (its <c>tests</c> included). Query: games, maxMoves, timeLimit, vary
/// (v0.41: Vary the options). The options picked on the Test page come as the options' starting values.
/// </summary>
[Route("api/[controller]")]
public class SimulateController : ControllerBase
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>One run at a time on the server: a run uses half the processor cores.</summary>
    private static readonly SemaphoreSlim OneRun = new(1, 1);

    [HttpPost]
    public async Task<IActionResult> Post([FromQuery] int games = 200, [FromQuery] int maxMoves = 2000,
        [FromQuery] int timeLimit = 60, [FromQuery] bool vary = false, [FromQuery] string? variant = null)
    {
        CreateGame? game;
        try
        {
            game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options);
        }
        catch (JsonException e)
        {
            return BadRequest(new { error = $"The game JSON can't be read: {e.Message}" });
        }

        if (game == null || game.Grid.Count == 0 && game.Width * game.Height == 0)
            return BadRequest(new { error = "There is no game to simulate." });

        // One of the game's variants (v0.43): that variant's game is what is played
        if (!string.IsNullOrWhiteSpace(variant))
        {
            var (variantGame, problems, _) = Card_Game_Engine.Engine.Variants.VariantGames.Of(game, variant);
            if (variantGame == null) return BadRequest(new { error = string.Join(" ", problems) });
            game = variantGame;
        }

        // v0.49: a name a variable and a column share, written without saying whose ([Side]): not played
        if (Card_Game_Engine.Engine.Names.UnclearNames.In(game).FirstOrDefault() is { } unclear)
            return BadRequest(new { error = $"{unclear.Where}: {Card_Game_Engine.Engine.Names.UnclearNames.Message(unclear)}" });

        if (!await OneRun.WaitAsync(TimeSpan.Zero))
            return Conflict(new { error = "Another simulation is running. Try again when it's done." });
        try
        {
            var options = new SimulationOptions(games, maxMoves, timeLimit, vary);
            var report = await Task.Run(() => Simulator.Run(game, options, HttpContext.RequestAborted));
            return Ok(report);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return BadRequest(new { error = $"The game can't be set up: {e.Message}" });
        }
        finally
        {
            OneRun.Release();
        }
    }
}

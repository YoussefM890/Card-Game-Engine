using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// v0.54 (Create with AI writes code, on trial behind a switch): a game written as code and code read back into
/// the game. Nothing a person sees uses it yet: the AI chat does, when a request asks for code.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CodeController : ControllerBase
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public record WriteRequest(JsonObject? Game);

    /// <param name="Game">The game file the answer is laid over (its ways to play included); null: a new game.</param>
    /// <param name="Code">The answer: a whole game, a change, or a way to play.</param>
    public record ApplyRequest(JsonObject? Game, string? Code);

    /// <summary>A game as code, as the AI is shown it (no pictures, no ways to play: the request names them).</summary>
    [HttpPost("write")]
    public IActionResult Write([FromBody] WriteRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        try
        {
            var (code, _) = CodeWriter.WriteWithLines(request.Game, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false });
            return Ok(new { code });
        }
        catch (JsonException e)
        {
            return Ok(new { code = (string?)null, problem = $"The game can't be read: {e.Message}" });
        }
    }

    /// <summary>An answer in code laid over a game: the whole file it gives, or its problems by line.</summary>
    [HttpPost("apply")]
    public IActionResult Apply([FromBody] ApplyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code)) return BadRequest("No code was sent.");
        var result = CodeChanges.Apply(request.Game, request.Code);
        return Ok(new
        {
            file = result.File, kind = result.Kind, wayId = result.WayId, notes = result.Notes,
            problems = result.Problems.Select(p => new { line = p.Line, message = p.Message, text = p.ToString() }),
        });
    }

    /// <summary>The checker on a game, each message with the line of the game's code it is about (0: the whole game).</summary>
    [HttpPost("check")]
    public IActionResult Check([FromBody] WriteRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        CreateGame? game;
        IReadOnlyDictionary<string, int> lines;
        try
        {
            game = request.Game.Deserialize<CreateGame>(Web);
            (_, lines) = CodeWriter.WriteWithLines(request.Game, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false });
        }
        catch (JsonException e)
        {
            return Ok(new[] { new { severity = CheckSeverityEnum.Error, message = $"The game can't be read: {e.Message}", line = 0 } });
        }

        var checks = game == null ? new List<GameCheck>() : GameChecker.Check(game);
        return Ok(checks.Select(c => new { severity = c.Severity, message = c.Message, line = CodeWriter.LineOf(lines, c.At) ?? 0 }));
    }

    /// <summary>The code form's reference, written from the engine (what the AI is told about every step and setting).</summary>
    [HttpGet("reference")]
    public ContentResult Reference() => Content(CodeReference.Text, "text/plain");
}

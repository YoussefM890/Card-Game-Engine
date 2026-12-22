using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Boards;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.54, the board step of Create with AI: the boards the AI described, made for every seat.</summary>
[ApiController]
[Route("api/[controller]")]
public class BoardController : ControllerBase
{
    /// <param name="Facts">The game's facts (places, players, turn order).</param>
    /// <param name="Boards">One player's side and the middle, one to three times.</param>
    /// <param name="Shown">The boards the person saw before (width, height, grid, startingPosition).</param>
    public record MakeRequest(JsonObject? Facts, JsonNode? Boards, List<JsonObject>? Shown = null);

    /// <param name="Board">The accepted board as a game file with nothing else in it: width, height, players, grid.</param>
    /// <param name="Game">The AI's answer as JSON, or...</param>
    /// <param name="Code">...as code.</param>
    public record LayRequest(JsonObject? Board, JsonObject? Game, string? Code);

    /// <summary>A game the AI wrote, put on the board the person accepted.</summary>
    [HttpPost("lay")]
    public IActionResult Lay([FromBody] LayRequest request)
    {
        if (request.Board == null) return BadRequest("No board was sent.");
        var (file, problems) = request.Code != null ? FixedBoard.LayCode(request.Board, request.Code)
            : FixedBoard.Lay(request.Board, request.Game ?? new JsonObject());
        return Ok(new { file, problems });
    }

    /// <summary>The accepted board as the lines of code the AI's answer goes under.</summary>
    [HttpPost("code")]
    public IActionResult Code([FromBody] LayRequest request) =>
        request.Board == null ? BadRequest("No board was sent.") : Ok(new { code = FixedBoard.Code(request.Board) });

    /// <param name="Board">A board as a game file holds it (width, height, players, grid, startingPosition).</param>
    /// <param name="Change">Only what changes in it.</param>
    /// <param name="Shown">The boards the person saw before.</param>
    public record ChangeRequest(JsonObject? Board, JsonNode? Change, List<JsonObject>? Shown = null);

    /// <summary>A board the person was shown or edited by hand, with what they asked the AI to change done on it.</summary>
    [HttpPost("change")]
    public IActionResult Change([FromBody] ChangeRequest request)
    {
        if (request.Board == null) return BadRequest("No board was sent.");
        var changed = BoardChanges.Apply(request.Board, request.Change);
        var (board, problems) = changed;
        var repeated = board != null && (request.Shown ?? new()).Any(s => BoardRequest.Seen(s) == BoardRequest.Seen(board));
        if (repeated) problems.Add(BoardRequest.SameAgain);
        return Ok(new { board = repeated ? null : board, problems, repeated, looks = changed.Looks, names = changed.Names });
    }

    [HttpPost("make")]
    public ActionResult<BoardsMade> Make([FromBody] MakeRequest request) => BoardRequest.Make(request.Facts, request.Boards, request.Shown);
}

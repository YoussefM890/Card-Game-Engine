using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Variants;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// Game variants (v0.43, see <see cref="VariantMerge"/>): the builder edits one full game at a time and saves a
/// variant as its differences, so it asks here for a variant's full game and for the differences of an edited one.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class VariantsController : ControllerBase
{
    /// <param name="Game">The game file, variants included.</param>
    /// <param name="Variant">The variant's id; empty for the game itself.</param>
    public record ResolveRequest(JsonObject? Game, string? Variant);

    /// <param name="Game">The game itself (no variant laid over it).</param>
    /// <param name="Other">The full game of the variant, as edited.</param>
    /// <param name="Cells">The cells moved between the two boards (old number: new number).</param>
    public record DiffRequest(JsonObject? Game, JsonObject? Other, Dictionary<int, int>? Cells);

    /// <summary>The full game of one variant, with what a person should check.</summary>
    [HttpPost("resolve")]
    public IActionResult Resolve([FromBody] ResolveRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        var result = VariantMerge.Resolve(request.Game, request.Variant);
        return Ok(new { game = result.Game, problems = result.Problems, warnings = result.Warnings, places = result.Places });
    }

    /// <summary>What differs between the game and a variant's full game; the game comes back with the ids it was given.</summary>
    [HttpPost("diff")]
    public IActionResult Diff([FromBody] DiffRequest request)
    {
        if (request.Game == null || request.Other == null) return BadRequest("Two games are needed: the game and the variant's.");
        var result = VariantMerge.Diff(request.Game, request.Other, request.Cells);
        return Ok(new { changes = result.Changes, game = result.Game, problems = result.Problems });
    }
}

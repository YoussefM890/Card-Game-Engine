using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// A game's named things (v0.48, see <see cref="NameUses"/> and <see cref="NameChanges"/>): where each is used,
/// renaming one everywhere, duplicating a variable or a function. The builder's buttons and the AI's commands
/// both come here.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class NamesController : ControllerBase
{
    /// <summary>Every named thing of the game with the places that use it.</summary>
    [HttpPost("uses")]
    public IActionResult Uses([FromBody] JsonObject game) => Ok(NameUses.Of(game));

    /// <param name="Game">The game file, with its ways to play (they follow the rename).</param>
    /// <param name="Kind">One of <see cref="NameKinds"/>.</param>
    /// <param name="Of">A column's table, a choice's variable.</param>
    public record ChangeRequest(JsonObject? Game, string? Kind, string? From, string? To, string? Of);

    /// <summary>The game with the thing renamed and every place that names it following, or why it can't be.</summary>
    [HttpPost("rename")]
    public IActionResult Rename([FromBody] ChangeRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        var result = NameChanges.Rename(request.Game, request.Kind ?? "", request.From ?? "", request.To ?? "", request.Of);
        return Ok(new { game = result.Game, problems = result.Problems, unsure = result.Unsure, changed = result.Changed });
    }

    /// <summary>The game with a copy of the variable or function, named To, right after it.</summary>
    [HttpPost("duplicate")]
    public IActionResult Duplicate([FromBody] ChangeRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        var result = NameChanges.Duplicate(request.Game, request.Kind ?? "", request.From ?? "", request.To ?? "");
        return Ok(new { game = result.Game, problems = result.Problems, unsure = result.Unsure, changed = result.Changed });
    }
}

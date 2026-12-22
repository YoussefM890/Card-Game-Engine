using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// Moving cells on a game's board (v0.43, see <see cref="CellMoves"/>): the builder sends the game and where
/// cells go, and gets the game back with every mention of them following.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CellsController : ControllerBase
{
    /// <param name="Game">The game file. With its variants when the game itself is moved; without them for one variant's game.</param>
    /// <param name="Moves">For each cell that moves, its new number (on the new board).</param>
    /// <param name="Width">A new board width (cells keep their row and column).</param>
    public record MoveRequest(JsonObject? Game, Dictionary<int, int>? Moves, int? Width, int? Height);

    /// <summary>The game with its cells moved, or why it can't be done; with the places a person should check.</summary>
    [HttpPost("move")]
    public IActionResult Move([FromBody] MoveRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        // The game itself of a file with variants: every variant is kept right too (v0.43)
        var result = request.Game["variants"] is JsonArray { Count: > 0 }
            ? Card_Game_Engine.Engine.Variants.VariantMerge.MoveCells(request.Game, request.Moves ?? new(), request.Width, request.Height)
            : CellMoves.Apply(request.Game, request.Moves ?? new(), request.Width, request.Height);
        return Ok(new
        {
            game = result.Game, problems = result.Problems, unsure = result.Unsure, places = result.Places,
            plain = PlainCells(result.Game),
        });
    }

    /// <param name="Change">One change a person makes on the Board page (<see cref="BoardEdit"/>).</param>
    public record EditRequest(JsonObject? Game, BoardChange? Change);

    /// <summary>The game with that change to its board, or why it can't be done; in words, for the person (v0.54).</summary>
    [HttpPost("edit")]
    public IActionResult Edit([FromBody] EditRequest request)
    {
        if (request.Game == null || request.Change == null) return BadRequest("No game or no change was sent.");
        var (result, said, selected, took) = BoardEdit.Apply(request.Game, request.Change);
        return Ok(new { game = result.Game, problems = result.Problems, unsure = result.Unsure, places = result.Places, said, selected, took });
    }

    /// <summary>The cells of the moved board that nothing uses and that are not marked as not used (a bigger
    /// board and a moved cell leave such cells): whoever moved them is told, to mark them.</summary>
    private static List<int> PlainCells(JsonObject? game)
    {
        try
        {
            var read = game?.Deserialize<global::CreateGame>(
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            return read == null ? new() : Card_Game_Engine.Engine.Checks.GameChecker.PlainCells(read).Plain;
        }
        catch (Exception)
        {
            return new();
        }
    }

    /// <summary>Where each cell is named, by cell number.</summary>
    [HttpPost("uses")]
    public IActionResult Uses([FromBody] JsonObject game) => Ok(CellMoves.Uses(game));
}

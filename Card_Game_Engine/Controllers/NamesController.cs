using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Variables;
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
    /// <summary>
    /// v0.51: every word of the formula language, for the Formula words page (group as its name: start, rule, cell,
    /// card, player, side, row, list, function, sign).
    /// </summary>
    [HttpGet("words")]
    public IActionResult Words() => Ok(Card_Game_Engine.Engine.Expressions.FormulaWords.All.Select(w => new
    {
        w.Word, Group = w.Group.ToString().ToLowerInvariant(), w.Note, w.What, w.Where, w.Example, w.Call, w.Picture,
        w.Places, // v0.53: the page's place filters (FormulaPlaces)
    }));

    /// <summary>v0.53: the places the Formula words page filters by, in its order.</summary>
    [HttpGet("places")]
    public IActionResult Places() => Ok(Card_Game_Engine.Engine.Expressions.FormulaPlaces.All.Select(p => p.Label));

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

    /// <param name="Game">The game as the open page would apply it.</param>
    /// <param name="Text">The field's text.</param>
    /// <param name="Takes">What the box takes: number, condition, text, player, players, cells, cards (null: not told).</param>
    /// <param name="Locals">A function's inputs and names, when the field is one of its formulas.</param>
    /// <param name="Table">Optional: the table whose cell (or column formula) the field is; a name there may be a column of it.</param>
    /// <param name="Chance">v0.61: the box is worked out once, so random may be what was meant.</param>
    public record MissingRequest(JsonObject? Game, string? Text, string? Takes, List<string>? Locals, string? Table, bool Chance = false);

    /// <summary>
    /// v0.49: the names a field's text writes that name nothing, each with what it could be made as and the names it
    /// may have meant (<see cref="NameGuess"/>). Never an error for text that can't be read: the checker says that.
    /// </summary>
    [HttpPost("missing")]
    public IActionResult Missing([FromBody] MissingRequest request) =>
        Ok(new { missing = request.Game == null ? new List<MissingName>() : NameGuess.Missing(request.Game, request.Text, request.Takes, request.Locals, request.Table, request.Chance) });

    /// <param name="Game">The game as the open page would apply it.</param>
    /// <param name="Text">The field's text.</param>
    /// <param name="Caret">Where the caret is in it.</param>
    /// <param name="Table">Optional: the table whose cell or column formula the field is (what row. reads).</param>
    /// <param name="Locals">A function's inputs, when the field is one of its formulas.</param>
    /// <param name="Words">v0.51: the words the field's rule gives ("moved", "changed:player"); none outside a rule.</param>
    /// <param name="Takes">v0.57: the box takes a sound or an icon: their names are offered too.</param>
    /// <param name="Chance">v0.61: the box is worked out once (a step's, a starting value), so random(1, 6) may be offered.</param>
    public record CompleteRequest(JsonObject? Game, string? Text, int Caret, string? Table, List<string>? Locals, bool Open = false,
        List<string>? Words = null, string? Takes = null, bool Chance = false);

    /// <summary>v0.50: what the field may offer where the caret is (<see cref="NameCompletion"/>).</summary>
    [HttpPost("complete")]
    public IActionResult Complete([FromBody] CompleteRequest request) =>
        Ok(NameCompletion.At(request.Game ?? new JsonObject(), request.Text, request.Caret, request.Table, request.Locals, request.Open,
            request.Words, request.Takes, request.Chance));

    /// <summary>v0.53: the Game map: every thing of the game, its ways out, values and where it is reached from (<see cref="GameMap"/>).</summary>
    [HttpPost("map")]
    public IActionResult Map([FromBody] JsonObject game) => Ok(GameMap.Of(game));

    /// <param name="Texts">The formulas to read, each where it is written (its part's table, a function's inputs).</param>
    public record ReadRequest(JsonObject? Game, List<ReadText>? Texts);

    public record ReadText(string? Text, string? Table, List<string>? Locals, List<string>? Words = null, string? Takes = null);

    /// <summary>
    /// v0.50 (one reading of a formula): each name of each formula as the engine reads it there: its colour, what it
    /// is, what Go to opens (<see cref="NameCompletion.Read"/>). The builder draws colours, hover notes and Go to only
    /// from this, as the list as you type and the checker read the same way.
    /// </summary>
    [HttpPost("read")]
    public IActionResult Read([FromBody] ReadRequest request)
    {
        var game = request.Game ?? new JsonObject();
        return Ok((request.Texts ?? new()).Take(400).Select(t => NameCompletion.Read(game, t.Text, t.Table, t.Locals, t.Words)).ToList());
    }

    /// <summary>
    /// v0.50 (PO finding 21): one formula with each name written as the game writes it (cost is Cost). The builder
    /// asks it when the caret leaves a formula field.
    /// </summary>
    [HttpPost("spell")]
    public IActionResult Spell([FromBody] ReadRequest request)
    {
        var game = request.Game ?? new JsonObject();
        return Ok((request.Texts ?? new()).Take(50).Select(t => NameCompletion.Spell(game, t.Text, t.Table, t.Locals, t.Takes)).ToList());
    }

    public record SpellGameRequest(JsonObject? Game);

    /// <summary>v0.50 (PO finding 21): a whole game (the AI's) with every formula's names written as the game writes them.</summary>
    [HttpPost("spell-game")]
    public IActionResult SpellGame([FromBody] SpellGameRequest request)
    {
        var game = request.Game ?? new JsonObject();
        var changed = NameCompletion.SpellGame(game);
        return Ok(new { game, changed });
    }

    /// <param name="Game">The game as the open page would apply it.</param>
    /// <param name="Name">The name being typed.</param>
    /// <param name="Kind">One of <see cref="NameKinds"/>: what is being named (null: told by ExceptAt).</param>
    /// <param name="Of">A column's table, a choice's variable (null: told by ExceptAt).</param>
    /// <param name="ExceptAt">Where the thing is or goes in the file ("/variables/3", a new one "/tables/2/columns/-"): it is not counted.</param>
    public record FreeRequest(JsonObject? Game, string? Name, string? Kind, string? Of, string? ExceptAt, VariableScopeEnum? Scope = null);

    /// <summary>
    /// v0.49, one name one thing (<see cref="OneName"/>): whether the name is free for that kind of thing, and if not
    /// what has it ("the player variable Score") and where. The builder's pages and its create form ask here, so they
    /// refuse a name by the same rule as the checker and a rename.
    /// </summary>
    [HttpPost("free")]
    public IActionResult Free([FromBody] FreeRequest request)
    {
        if (request.Game == null) return BadRequest("No game was sent.");
        return Ok(OneName.Free(request.Game, request.Name ?? "", string.IsNullOrWhiteSpace(request.Kind) ? null : request.Kind, request.Of, request.ExceptAt, request.Scope));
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

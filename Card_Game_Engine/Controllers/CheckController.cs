using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Expressions;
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

    /// <summary>
    /// v0.55: what each deck card would show on its face, worked out by the engine (the Deck page's "On the card").
    /// </summary>
    [HttpPost("card-shows")]
    public async Task<IActionResult> CardShows()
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

        return game == null ? BadRequest() : Ok(Card_Game_Engine.Engine.CardShows.CardShowReport.For(game));
    }

    /// <summary>v0.58: the first thing wrong in each line of what counts for bots (null: it works).</summary>
    [HttpPost("what-counts")]
    public async Task<IActionResult> WhatCounts()
    {
        try
        {
            var game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options);
            return Ok(game == null ? new List<string?>() : GameChecker.WhatCountsProblems(game));
        }
        catch (JsonException)
        {
            return Ok(Array.Empty<string?>());
        }
    }

    /// <summary>
    /// What each of the game's own functions answers, worked out from its formula (v0.47: the builder's Functions
    /// page shows it, never asks it), and what each part worked out first gives, each with the first thing wrong in
    /// it, in the order of the game's functions.
    /// </summary>
    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    [HttpPost("function-answers")]
    public async Task<IActionResult> FunctionAnswers()
    {
        CreateGame? game;
        try
        {
            game = await JsonSerializer.DeserializeAsync<CreateGame>(Request.Body, Options);
        }
        catch (JsonException)
        {
            return Ok(Array.Empty<object>());
        }

        if (game?.Functions == null) return Ok(Array.Empty<object>());
        var schema = FormulaSchema.Of(game);
        schema.KnownNames = Expression.MultiWordNames(game.Players ?? new(), game.Teams ?? new(),
            (game.Variables ?? new()).Concat(new CardColumns(game.CardColumns).All));
        string? Words(FormulaType type) => type.Kind == FormulaKind.Unknown ? null : type.Words;
        var taken = GameChecker.TakenNames(game, new CardColumns(game.CardColumns));
        return Ok(game.Functions.Select(f =>
        {
            var (parts, answer) = Expression.FunctionPieces(f, schema);
            // Each input's and part's name, as the checker says it; a name used twice is said on every row that has it
            var all = f.Inputs.Select(i => i.Name ?? "").Concat((f.With ?? new()).Select(w => w.Name ?? "")).ToList();
            (string Text, bool Warning)? NameProblem(string name, string what)
            {
                if (string.IsNullOrWhiteSpace(name)) return ($"Give the {what} a name its formulas read it by.", false);
                if (all.Count(n => string.Equals(n.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) > 1)
                    return ($"\"{name.Trim()}\" names more than one of its inputs and parts. Give each its own name.", false);
                return GameChecker.LocalNameProblem(name, what, taken) is { } problem ? (Capital(problem.Text), problem.Warning) : null;
            }

            var inputs = f.Inputs.Select(i => NameProblem(i.Name ?? "", "input")).ToList();
            var names = (f.With ?? new()).Select(w => NameProblem(w.Name ?? "", "name")).ToList();
            // As the checker: while a name is wrong, its formulas are not judged (they read the wrong thing)
            var namesWrong = inputs.Concat(names).Any(p => p is { Warning: false });
            return new
            {
                name = f.Name.Trim(), answer = Words(answer.Type), problem = namesWrong ? null : answer.Problem,
                inputs = inputs.Select(p => p?.Text),
                parts = parts.Select((p, i) => new
                {
                    answer = Words(p.Type), problem = namesWrong ? null : p.Problem, nameProblem = names[i]?.Text,
                }),
            };
        }));
    }
}

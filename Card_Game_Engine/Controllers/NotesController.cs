using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.62: somebody writes to the owner. Anybody can send anything here, so it is short and seldom (SentNotes).</summary>
[ApiController]
[Route("api/notes")]
public class NotesController(SentNotes notes, CallerAddress caller) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(16_000)] // (2,000 letters, each as long as JSON can write it)
    public IActionResult Post([FromBody] SentNote note) => notes.Add(caller.Of(HttpContext), note) switch
    {
        NoteAnswerEnum.Kept => NoContent(),
        NoteAnswerEnum.Empty => BadRequest(new { error = "There is nothing in this note." }),
        NoteAnswerEnum.TooLong => BadRequest(new { error = $"A note can have {SentNotes.LongestNote:N0} letters." }),
        NoteAnswerEnum.TooMany => StatusCode(429, new { error = "That was a lot of notes for one day. Send this one tomorrow." }),
        NoteAnswerEnum.NotWritten => StatusCode(503, new { error = "The note could not be kept. Try again in a minute." }),
        _ => NotFound(new { error = "Notes are switched off at the moment." }),
    };
}

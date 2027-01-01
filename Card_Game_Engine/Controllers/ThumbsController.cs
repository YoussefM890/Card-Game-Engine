using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.63: a thumb under an answer of the AI, for the owner of the app (AnswerThumbs). The numbers go in the body: addresses end up in logs.</summary>
[ApiController]
[Route("api/ai/thumb")]
public class ThumbsController(AnswerThumbs thumbs, CallerAddress caller) : ControllerBase
{
    [HttpPut]
    [RequestSizeLimit(16_000)] // (1,000 letters, each as long as JSON can write it)
    public IActionResult Put([FromBody] SentThumb thumb) => thumbs.Set(caller.Of(HttpContext), thumb) switch
    {
        ThumbAnswerEnum.Kept => NoContent(),
        ThumbAnswerEnum.TooLong => BadRequest(new { error = $"A note can have {AnswerThumbs.LongestNote:N0} letters." }),
        ThumbAnswerEnum.TooMany => StatusCode(429, new { error = "That was a lot of thumbs for one day. Go on tomorrow." }),
        ThumbAnswerEnum.NotWritten => StatusCode(503, new { error = "It could not be kept. Try again in a minute." }),
        ThumbAnswerEnum.Gone => NotFound(new { error = "This answer isn't kept any more, so it can't have a thumb." }),
        _ => NotFound(new { error = "Chats aren't kept at the moment, so there are no thumbs." }),
    };
}

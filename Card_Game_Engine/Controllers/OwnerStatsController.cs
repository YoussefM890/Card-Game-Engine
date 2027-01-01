using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>v0.62: how the app is used, for its owner (/manage). Behind the gate like everything under api/owner.</summary>
[ApiController]
[Route("api/owner/stats")]
public class OwnerStatsController : ControllerBase
{
    private readonly StatsStore _stats;
    private readonly AppCounts _counts;
    private readonly AppSwitches _switches;

    public OwnerStatsController(StatsStore stats, AppCounts counts, AppSwitches switches) => (_stats, _counts, _switches) = (stats, counts, switches);

    private const long Day = 24 * 3600;
    private const int MostGames = 100;

    private static long Unix => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    /// <summary>What the file has to say about itself, with every part.</summary>
    private object File(StatsDatabase? _ = null) => new { problem = _stats.Problem, lost = _stats.Lost, bytes = _stats.Read(d => d.Bytes()), since = _stats.Read(d => d.Since()) };

    [HttpGet("now")]
    public object Now([FromQuery] long? from = null)
    {
        // (the owner's own midnight: only their browser knows it)
        var (now, day) = (Unix, from is { } given && given <= Unix && given > Unix - 2 * Day ? given : Unix - Day);
        return new
        {
            now = _counts.Moment(), learning = _counts.Learning(), rooms = _counts.Rooms(), file = File(), state = _switches.Now, problems = _stats.Read(d => d.OpenProblems()), notes = _stats.Read(d => d.OpenNotes()),
            today = new
            {
                people = _stats.Read(d => d.People(day, now + 1)), rooms = _stats.Read(d => d.RoomsMade(day, now + 1)),
                games = _stats.Read(d => d.Played(day, now + 1, 1000))?.Sum(g => g.Started) ?? 0,
            },
        };
    }

    // ---- Learn with Sam ----

    /// <summary>Who is in a chapter at this moment, and everybody who learned.</summary>
    [HttpGet("learners")]
    public object Learners() => new { here = _counts.LearnHere(), learners = _stats.Read(d => d.Learners()) ?? new(), file = File() };

    [HttpDelete("learners/{id:guid}")]
    public IActionResult DeleteLearner(Guid id) => Changed(d => d.DeleteLearner(id.ToString()));

    // ---- Games people made ----

    private const int MostMade = 1000;

    /// <param name="source">Only those made this way (AppCounts.Sources).</param>
    [HttpGet("made")]
    public object Made([FromServices] LibraryStore library, [FromQuery] int most = 50, [FromQuery] string? source = null)
    {
        var games = _stats.Read(d => d.MadeGames(Math.Clamp(most, 1, MostMade), source)) ?? new();
        var from = games.Select(g => g.Library).OfType<string>().Distinct().Where(library.Now.Games.ContainsKey).ToDictionary(id => id, id => library.Now.Games[id].Current.Title);
        return new { games, from, all = _stats.Read(d => d.CountMade(source)), file = File() };
    }

    [HttpGet("made/{hash}")]
    public IActionResult Game(string hash) => _stats.Read(d => d.GameText(hash)) is { } packed && SqliteFile.Unpack(packed) is { } text
        ? Content(text, "application/json")
        : NotFound(new { error = "This game isn't kept any more." });

    [HttpDelete("made/{hash}")]
    public IActionResult DeleteMade(string hash) => Changed(d => d.DeleteGame(hash));

    // ---- Chats with the AI ----

    /// <param name="ended">Only those that ended this way (StatsDatabase.WithGame ...).</param>
    [HttpGet("chats")]
    public object Chats([FromQuery] int most = 50, [FromQuery] string? ended = null) => new
    {
        chats = _stats.Read(d => d.SavedChats(Math.Clamp(most, 1, MostMade), ended)) ?? new(), all = _stats.Read(d => d.CountChats(ended)), saves = _switches.Now.SavesChats, days = (int)StatsStore.ChatsFor.TotalDays,
        helpful = _stats.Read(d => d.Helpful()) ?? new(), file = File(),
    };

    [HttpGet("chats/{id:long}")]
    public IActionResult Chat(long id)
    {
        if (_stats.Read(d => d.Chat(id)) is not { Count: > 0 } answers) return NotFound(new { error = "This chat isn't kept any more." });
        return Ok(new
        {
            id, answers = answers.Select(a => new
            {
                a.Id, a.At, a.Seconds, a.Phase, a.Provider, a.Payer, a.Usage, end = a.End.ToString(), a.Game, a.Error, a.Said, reply = a.Reply == null ? "" : SqliteFile.Unpack(a.Reply) ?? "(This answer can't be read any more.)", a.Thumb,
            }),
        });
    }

    /// <summary>The whole message the AI was sent for one answer (null: just what the person wrote).</summary>
    [HttpGet("chats/{id:long}/{number:long}")]
    public object Sent(long id, long number) => new { text = _stats.Read(d => d.SentFor(id, number)) is { } sent ? SqliteFile.Unpack(sent) : null };

    [HttpDelete("chats/{id:long}")]
    public IActionResult DeleteChat(long id, [FromServices] SavedChats chats) => Said(chats.Delete(id));

    // ---- What went wrong ----

    [HttpGet("problems")]
    public object Problems() => new { problems = _stats.Read(d => d.Problems()) ?? new(), file = File() };

    public record Done(bool Is);

    [HttpPut("problems/{id:long}")]
    public IActionResult IsDone(long id, [FromBody] Done done) => Changed(d => d.ProblemIsDone(id, done.Is));

    // ---- What people wrote to the owner ----

    [HttpGet("notes")]
    public object Notes() => new { notes = _stats.Read(d => d.Notes()) ?? new(), takes = _switches.Now.Notes, file = File() };

    [HttpPut("notes/{id:long}")]
    public IActionResult NoteIsDone(long id, [FromBody] Done done) => Changed(d => d.NoteIsDone(id, done.Is));

    [HttpDelete("notes/{id:long}")]
    public IActionResult DeleteNote(long id) => Changed(d => d.DeleteNote(id));

    private IActionResult Changed(Action<StatsDatabase> change) => Said(_stats.Change(change));

    private IActionResult Said(bool written) =>
        written ? NoContent() : StatusCode(503, new { error = _stats.Problem ?? "The change could not be written. Try again." });

    // ---- Switches ----

    public record Switch(bool On);
    public record Message(string? Text);

    /// <summary>A message on everybody's screen, until it is taken away (no text) or the server starts again.</summary>
    [HttpPut("message")]
    public AppState Say([FromBody] Message message)
    {
        _switches.Say(message.Text);
        return _switches.Now;
    }

    [HttpPut("ai")]
    public AppState Ai([FromBody] Switch to)
    {
        _switches.SwitchAi(to.On);
        return _switches.Now;
    }

    /// <summary>Whether chats with the AI are saved. The page where one is written says so, or no longer does, at once.</summary>
    [HttpPut("save-chats")]
    public AppState SaveChats([FromBody] Switch to)
    {
        _switches.SwitchChats(to.On);
        return _switches.Now;
    }

    /// <summary>Whether people can send the owner a note: the button comes and goes at once.</summary>
    [HttpPut("take-notes")]
    public AppState TakeNotes([FromBody] Switch to)
    {
        _switches.SwitchNotes(to.On);
        return _switches.Now;
    }

    /// <summary>Whether new rooms can be made; the open ones go on. Until the server starts again.</summary>
    [HttpPut("new-rooms")]
    public AppState NewRooms([FromBody] Switch to)
    {
        _switches.SwitchRooms(to.On);
        return _switches.Now;
    }

    /// <summary>Closes a room; the people in it are told.</summary>
    [HttpDelete("rooms/{number:long}")]
    public async Task<IActionResult> Close(long number, [FromServices] RoomsService rooms, [FromServices] GameBroadcaster broadcast)
    {
        if (_counts.IdOf(number) is not { } id || rooms.Close(id) is not { } people) return NotFound(new { error = "This room is closed already." });
        await broadcast.RoomClosed(people, "The room was closed by the owner of the app.");
        return NoContent();
    }

    /// <summary>The times to choose from, in days, and how many seconds one point of the curve stands for.</summary>
    private static readonly Dictionary<int, int> Times = new() { [1] = 300, [7] = 1800, [30] = 7200, [365] = 86400 };

    [HttpGet("over-time")]
    public IActionResult OverTime([FromQuery] int days = 1)
    {
        if (!Times.TryGetValue(days, out var step)) return BadRequest(new { error = "There is no such time." });
        var to = Unix + 1;
        var from = to - days * Day;
        // (the same time before it, to say whether it grew)
        return Ok(new
        {
            from, to, step, curve = _stats.Read(d => d.Curve(from, to, step)) ?? new(), people = _stats.Read(d => d.People(from, to)),
            before = _stats.Read(d => d.People(from - days * Day, from)), rooms = _stats.Read(d => d.RoomsMade(from, to)),
            games = _stats.Read(d => d.Played(from, to, MostGames)) ?? new(), file = File(),
        });
    }
}

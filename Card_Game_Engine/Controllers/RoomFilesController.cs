using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Services;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>
/// v0.57: a game's own files, from its host's browser to everyone in the room. Not over the hub: a tune of 5 MB there
/// would hold up every move behind it, and a browser keeps what it fetched from an address by itself.
/// A room's id can't be guessed and a file's address is its contents, so whoever has both may fetch it. Sending is only
/// for the room's host, and only what the game at the table names (<see cref="RoomFiles.Keep"/> looks at the bytes).
/// </summary>
[ApiController]
[Route("api/room-files/{roomId}/{hash}")]
public class RoomFilesController : ControllerBase
{
    private const int LongestBody = 6_000_000;

    private readonly RoomsService _rooms;
    private readonly GameBroadcaster _broadcast;
    private readonly long _maxTotal;

    public RoomFilesController(RoomsService rooms, GameBroadcaster broadcast, IConfiguration config)
    {
        _rooms = rooms;
        _broadcast = broadcast;
        _maxTotal = config.GetValue("Files:MaxTotalMb", 256) * 1_000_000L;
    }

    [HttpPut]
    [RequestSizeLimit(LongestBody)]
    public async Task<IActionResult> Send(string roomId, string hash)
    {
        // The same secret the tab connects to the hub with: only the host's tab has the host's
        var sender = PlayerIdentity.FromSecret(Request.Headers["X-Player"].ToString());
        var room = _rooms.GetRoomById(roomId);
        if (room == null || sender == null || room.GetUser(sender)?.IsRoomOwner != true) return NotFound();
        if (!GameFiles.IsHash(hash) || room.Files?.Values.FirstOrDefault(f => f.Hash == hash) is not { } file) return NotFound();
        if (Request.ContentLength > file.Size) return BadRequest();

        // One file at a time for each room, and what is on its way counts: many sent at once can't fill the server's memory
        var stop = HttpContext.RequestAborted;
        using var arriving = await room.FileBytes.Arriving(file.Size, stop);
        if (room.FileBytes.Has(hash)) return NoContent();
        if (_rooms.FileBytes() > _maxTotal) return StatusCode(StatusCodes.Status507InsufficientStorage);
        if (await Read(file.Size, stop) is not { } bytes) return BadRequest();

        // Not while another game is being loaded: its files would be told first, and then these again
        await room.Gate.WaitAsync(stop);
        try
        {
            switch (room.FileBytes.Keep(room.Files, hash, bytes))
            {
                case FileArrivalEnum.Wrong:
                    return BadRequest();
                case FileArrivalEnum.NotAsked: // the host sent another game meanwhile
                    return NotFound();
                case FileArrivalEnum.Kept:
                    await _broadcast.Files(room);
                    break;
            }
        }
        finally
        {
            room.Gate.Release();
        }

        return NoContent();
    }

    [HttpGet]
    public IActionResult Fetch(string roomId, string hash)
    {
        if (_rooms.GetRoomById(roomId)?.FileBytes.Get(hash) is not { } file)
        {
            Response.Headers.CacheControl = "no-store"; // it may still come
            return NotFound();
        }

        // Another content is another address, so what a browser has stays right for good
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return File(file.Bytes, file.Type, enableRangeProcessing: true);
    }

    /// <summary>The body, or null when it is longer than the game says the file is.</summary>
    private async Task<byte[]?> Read(int most, CancellationToken stop)
    {
        using var all = new MemoryStream(); // (as big as what really came: a sender may promise more than it sends)
        var part = new byte[64 * 1024];
        int count;
        while ((count = await Request.Body.ReadAsync(part, stop)) > 0)
        {
            if (all.Length + count > most) return null;
            all.Write(part, 0, count);
        }

        return all.ToArray();
    }
}

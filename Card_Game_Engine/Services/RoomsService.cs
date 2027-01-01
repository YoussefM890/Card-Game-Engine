using System.Collections.Concurrent;
using Card_Game_Engine.Exceptions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services;

/// <summary>
/// The open rooms and who is in them. Called from many hub calls at once and from the drop sweep
/// (<see cref="DroppedPlayersSweep"/>), so membership changes happen under one lock.
///
/// A person is identified by their user id (<see cref="PlayerIdentity"/>), not by their connection: when their
/// last connection drops they stay in the room, marked as dropped, and get everything back if they reconnect
/// within <see cref="SeatKeptFor"/>. After that they are removed as if they had left.
/// </summary>
public class RoomsService
{
    /// <summary>Most people (connections) in one room. Bots don't count.</summary>
    public const int MaxUsersPerRoom = 10;

    /// <summary>How long a dropped person keeps their place in the room.</summary>
    public static readonly TimeSpan SeatKeptFor = TimeSpan.FromMinutes(2);

    private const int NameMaxLength = 24;

    private readonly ConcurrentDictionary<string, Room> _rooms = new();
    private readonly ConcurrentDictionary<string, int> _connections = new(); // user id → open connections
    private readonly object _sync = new();
    private readonly int _maxRooms, _maxPractice;

    public RoomsService(IConfiguration config)
    {
        _maxRooms = config.GetValue("Rooms:Max", 30);
        _maxPractice = config.GetValue("Rooms:MaxPractice", 60);
    }

    /// <summary>A new room with this person as its host. They leave the one they are in, but only when there is a place for the new one.</summary>
    /// <param name="practice">
    /// v0.63: a room to practise in (<see cref="Room.Practice"/>): nobody else can join it. These have a limit of their own, so who
    /// learns never takes a room from people who play.
    /// </param>
    public string CreateRoom(string userId, string? name, bool practice = false)
    {
        lock (_sync)
        {
            // (the one they are in, when it closes as they leave)
            var mine = GetRoomByUserId(userId) is { } now && (now.GetUser(userId)!.IsRoomOwner || now.Users.Count == 1) ? now : null;
            if (_rooms.Values.Count(room => room != mine && room.Practice == practice) >= (practice ? _maxPractice : _maxRooms))
                throw new MaxRoomsReachedException("All rooms are in use right now. Try again in a few minutes.");
            RemoveUserIfInRoom(userId);

            var roomId = Guid.NewGuid().ToString();
            var room = new Room(roomId) { Practice = practice };
            room.AddUser(new User(userId, true, CleanName(name, 1)));
            _rooms[roomId] = room;
            Opened?.Invoke(room);
            return roomId;
        }
    }

    /// <summary>Adds the person to the room; someone already in it (a second tab, a rejoin) just stays.</summary>
    public void JoinRoom(string roomId, string userId, string? name)
    {
        lock (_sync)
        {
            var room = RoomFor(roomId, userId);
            if (room.GetUser(userId) != null) return;

            room.AddUser(new User(userId, false, CleanName(name, room.Users.Count + 1)));
        }
    }

    /// <summary>
    /// The room, when this person is in it or may come in; else an exception says why not. (v0.63: asked before they leave the
    /// room they are in, which would close when it is their own.)
    /// </summary>
    public Room RoomFor(string roomId, string userId)
    {
        lock (_sync)
        {
            if (!_rooms.TryGetValue(roomId, out var room)) throw new RoomDoesNotExistException(
                "This room doesn't exist any more. Ask the host for a new invite.");
            if (room.GetUser(userId) != null) return room;
            if (room.Practice) throw new PracticeRoomException();
            if (room.Users.Count >= MaxUsersPerRoom) throw new MaxUsersPerRoomException();
            return room;
        }
    }

    /// <summary>v0.62: whether this person has a page open.</summary>
    public bool IsConnected(string userId) => _connections.GetValueOrDefault(userId) > 0;

    public Room? GetRoomById(string roomId) => _rooms.GetValueOrDefault(roomId);

    /// <summary>v0.57: the games' own files the open rooms hold in memory, all together.</summary>
    public long FileBytes() => _rooms.Values.Sum(room => room.FileBytes.Bytes);

    public Room? GetRoomByUserId(string userId) =>
        _rooms.Values.FirstOrDefault(room => room.Users.Any(user => user.Id == userId));

    /// <summary>
    /// A connection opened. Returns the room the person is in (they are back), or null.
    /// </summary>
    public Room? Connected(string userId)
    {
        lock (_sync)
        {
            _connections.AddOrUpdate(userId, 1, (_, n) => n + 1);
            var room = GetRoomByUserId(userId);
            var user = room?.GetUser(userId);
            if (user != null) user.DisconnectedAt = null;
            return room;
        }
    }

    /// <summary>
    /// A connection closed. When it was the person's last one, they are marked as dropped (they keep their
    /// place for <see cref="SeatKeptFor"/>) and their room is returned so the others can be told.
    /// </summary>
    public Room? Disconnected(string userId)
    {
        lock (_sync)
        {
            var left = _connections.AddOrUpdate(userId, 0, (_, n) => Math.Max(0, n - 1));
            if (left > 0) return null;
            _connections.TryRemove(userId, out _);

            var room = GetRoomByUserId(userId);
            var user = room?.GetUser(userId);
            if (user == null) return null;
            user.DisconnectedAt = DateTime.UtcNow;
            return room;
        }
    }

    /// <summary>
    /// Removes everyone who dropped more than <see cref="SeatKeptFor"/> ago, as if they had left.
    /// Returns each room that changed, with the people removed and whether the room closed.
    /// </summary>
    public List<(Room Room, List<User> Removed, bool Closed)> RemoveDroppedPlayers(DateTime now)
    {
        var changes = new List<(Room, List<User>, bool)>();
        lock (_sync)
        {
            foreach (var room in _rooms.Values)
            {
                var expired = room.Users
                    .Where(u => u.DisconnectedAt is { } at && now - at >= SeatKeptFor).ToList();
                if (expired.Count == 0) continue;

                var closed = false;
                foreach (var user in expired) closed |= Remove(room, user);
                changes.Add((room, expired, closed));
            }
        }
        return changes;
    }

    /// <summary>The person leaves their room (Leave button or after a drop). Returns them, or null.</summary>
    public User? RemoveUserIfInRoom(string userId)
    {
        lock (_sync)
        {
            var room = GetRoomByUserId(userId);
            var user = room?.GetUser(userId);
            if (user == null) return null;
            Remove(room!, user);
            return user;
        }
    }

    /// <summary>
    /// The person changes the name the others see. An empty name changes nothing. Returns their room, or null when
    /// they aren't in one.
    /// </summary>
    public Room? Rename(string userId, string? name)
    {
        lock (_sync)
        {
            var room = GetRoomByUserId(userId);
            var user = room?.GetUser(userId);
            if (user == null) return null;
            var clean = CleanName(name, 0);
            if (!string.IsNullOrWhiteSpace(name) && clean.Length > 0) user.Name = clean;
            return room;
        }
    }

    public List<User> GetOtherUsersInTheSameRoom(string userId)
    {
        var room = GetRoomByUserId(userId);
        return room == null ? new List<User>() : room.Users.Where(user => user.Id != userId).ToList();
    }

    /// <summary>v0.62: closes a room whoever is in it. Returns the people who were, or null when it isn't there.</summary>
    public List<string>? Close(string roomId)
    {
        lock (_sync)
        {
            if (!_rooms.TryRemove(roomId, out var room)) return null;
            Closed?.Invoke(room);
            return room.Users.Select(u => u.Id).ToList();
        }
    }

    /// <summary>v0.62: who is in this room, and how many of them have a page open.</summary>
    public (string[] Ids, int Here) PeopleOf(Room room)
    {
        lock (_sync) return (room.Users.Select(u => u.Id).ToArray(), room.Users.Count(u => u.DisconnectedAt == null));
    }

    /// <summary>v0.63: whether this person is in the room and has a page open.</summary>
    public bool IsHere(Room room, string userId)
    {
        lock (_sync) return room.GetUser(userId) is { DisconnectedAt: null };
    }

    /// <summary>v0.62: what the people in this room are called.</summary>
    public string[] NamesIn(Room room)
    {
        lock (_sync) return room.Users.Select(u => u.Name).ToArray();
    }

    /// <summary>v0.62: something the server did by itself for a room failed (a bot, a timer).</summary>
    public event Action<string, Exception, Room?>? Failed;

    /// <summary>Says it in the log, and to whoever collects such things.</summary>
    public void Report(string what, Exception e, Room? room = null)
    {
        Console.WriteLine($"{what}{(room == null ? "" : $" in room {room.Id}")}: {e}");
        Failed?.Invoke(what, e, room);
    }

    /// <summary>v0.62: a room was made, with its host in it. (Heard while the rooms are held: only for something quick.)</summary>
    public event Action<Room>? Opened;

    /// <summary>v0.60: a room was closed (its host left, or nobody was left).</summary>
    public event Action<Room>? Closed;

    /// <summary>Removes one person; the room closes when the host leaves or nobody is left. True if it closed.</summary>
    private bool Remove(Room room, User user)
    {
        // v0.58: a player who leaves a running game finds their seat again when they come back
        if (room.Started && !room.Ended && room.GetPlayerIdForUser(user.Id) is { } seat && room.GetBot(seat) == null)
            room.Seats.Left(seat, user);
        room.UnassignPlayerFromUser(user.Id);
        room.RemoveUser(user);
        if (!user.IsRoomOwner && room.Users.Count > 0) return false;
        _rooms.TryRemove(room.Id, out _);
        Closed?.Invoke(room);
        return true;
    }

    /// <summary>The name a person typed, trimmed and shortened; "Player N" when they gave none.</summary>
    public static string CleanName(string? name, int number) => NameIn(name) ?? $"Player {number}";

    /// <summary>... and null when they gave none.</summary>
    public static string? NameIn(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > NameMaxLength) clean = clean[..NameMaxLength].TrimEnd();
        return clean.Length > 0 ? clean : null;
    }
}

using System.Diagnostics.CodeAnalysis;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services.Library;

namespace Card_Game_Engine.Services.Stats;

/// <summary>What a page says of its visit when it connects.</summary>
/// <param name="Page">Where it is (see <see cref="AppCounts.Pages"/>).</param>
/// <param name="Phone">A phone or tablet: it is used with a finger.</param>
/// <param name="Hours">How many hours ago this browser was here the last time (null: never). It is all it tells of itself.</param>
/// <param name="Again">This very visit was told before (the connection was lost, or the server started again).</param>
public sealed record Arrival(string? Page, bool Phone, double? Hours, bool Again);

/// <summary>Where the game came from that is about to be sent to the room.</summary>
/// <param name="Source">One of <see cref="AppCounts.Sources"/>.</param>
/// <param name="Library">The Library game it is, or was made from.</param>
/// <param name="Game">The same for each state of the same game while it is made. Known only here, while the room is open.</param>
/// <param name="Chat">The number of the saved chat it came out of (AiChatPart).</param>
public sealed record GameOrigin(string? Source, string? Library, string? Game = null, long? Chat = null);

/// <summary>A game somebody made is at a table: the number it is kept under, and where it comes from.</summary>
public sealed record MadeFrom(long Id, string Source, string? Library, long? Chat = null);

/// <summary>An open room as the owner sees it. <paramref name="Number"/> is its own: the room's id is its invitation.</summary>
public sealed record OpenRoom(long Number, DateTime Since, string? Title, string? Way, int People, int Seated, int Bots, bool Playing, bool Ended, int Games);

/// <summary>
/// v0.62: counts what goes on: who is here (how many, never who), the rooms, the games. It is told by the places where things happen and
/// only looks: a few comparisons in memory, and a line laid down for the writer (<see cref="StatsStore"/>). Nobody waits for it.
/// (v0.63: only of who learns with Sam it knows the name, when their page has told them so: <see cref="Learns"/>.)
/// </summary>
public sealed class AppCounts : BackgroundService
{
    /// <summary>The pages of the app. Who is only on the owner's page (manage) isn't counted.</summary>
    public static readonly string[] Pages = { "home", "join", Builder, Table, "keep", Manage };
    private const string Manage = "manage", Builder = "create", Table = "play";

    /// <summary>library: a ready-made game as it is; copy: made from one; ai, built (by hand), import (from a file).</summary>
    public static readonly string[] Sources = { "library", "copy", "ai", "built", "import", Look, Tutorial };

    /// <summary>The owner looks at a game somebody made: neither counted nor kept once more.</summary>
    private const string Look = "look";

    /// <summary>v0.63: a game of the tutorial, which is ours: neither counted nor kept.</summary>
    private const string Tutorial = "tutorial";

    /// <summary>Neither counted among the games played nor kept as one somebody made.</summary>
    private static bool LeftOut(string? source) => source is Look or Tutorial;

    /// <summary>Somebody who is gone for longer begins another visit.</summary>
    private static readonly TimeSpan SameVisit = TimeSpan.FromMinutes(30);

    private const int LongestTitle = 80;

    private sealed class Visit
    {
        /// <summary>0: it isn't written (told before, too many from there, or only the owner's page).</summary>
        public long Id;
        public DateTime Since, Gone;
        public bool Here = true, Phone, Hosted, Built, Changed;
        public long? Before;
        public bool Counts;
        public string Page = "home";
        public StepEnum Step;
    }

    /// <param name="practice">v0.63: somebody learns with Sam there. It is counted apart, never among the rooms where people play.</param>
    /// <param name="host">The tab that made it.</param>
    private sealed class RoomCount(long id, DateTime since, bool practice, string host)
    {
        public readonly string Host = host;

        /// <summary>v0.63: how far its host is in a chapter (null: their page said nothing yet, or that they left it), and since when in this one.</summary>
        public Learner? Learner;
        public DateTime LearnsSince = since;

        /// <summary>The number under which that is kept (null: not yet, or too many from there).</summary>
        public string? KeptAs;

        public readonly long Id = id;
        public readonly bool Practice = practice;
        public readonly DateTime Since = since;
        public int Most = 1, Games;
        public GameOrigin? Coming, From;
        public PlayCount? Play;

        /// <summary>The game somebody made that is at the table, and the numbers of all that were in this room.</summary>
        public long? Made;
        public readonly Dictionary<string, long> MadeHere = new();

        /// <summary>How many of the game's notes were looked at.</summary>
        public int Notes;

        /// <summary>What was at the table after the last change (so nobody looks into a game while it is played).</summary>
        public (string? Title, string? Way, int Seated, int Bots, bool Ended) Table;
    }

    private sealed class PlayCount(long id, int number, DateTime since)
    {
        public readonly long Id = id;
        public readonly int Number = number;
        public readonly DateTime Since = since;
        public int People, Bots;
        public bool Ended;
    }

    private readonly RoomsService _rooms;
    private readonly StatsStore _stats;
    private readonly LibraryStore? _library;
    private readonly AppProblems? _problems;
    private readonly TimeProvider _clock;
    private readonly PerAddress _visitsFrom, _learnersFrom;
    private readonly Dictionary<string, Visit> _visits = new(); // by the tab's user id, only in memory
    private readonly Dictionary<string, RoomCount> _open = new(); // by the room's id
    private readonly object _sync = new(); // held for a moment only, never while anything is written or sent
    private long _lastId;
    private int _chats;
    private int _mostPeople, _mostRooms, _mostPlaying, _mostBuilding, _mostChats;

    public AppCounts(RoomsService rooms, StatsStore stats, LibraryStore? library = null, TimeProvider? clock = null, AppProblems? problems = null)
    {
        (_rooms, _stats, _library, _clock, _problems) = (rooms, stats, library, clock ?? TimeProvider.System, problems);
        (_visitsFrom, _learnersFrom) = (new PerAddress(120, TimeSpan.FromHours(1), _clock), new PerAddress(120, TimeSpan.FromHours(1), _clock));
        // (numbers that go on after a new start of the server, without asking the file)
        _lastId = new DateTimeOffset(Now).ToUnixTimeSeconds() << 20;
        rooms.Opened += Opened;
        rooms.Closed += Closed;
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    private static long Unix(DateTime at) => new DateTimeOffset(at).ToUnixTimeSeconds();
    private static int Seconds(TimeSpan time) => (int)Math.Clamp(time.TotalSeconds, 0, int.MaxValue);

    // ---- People ----

    /// <summary>A page is connected and says where it is.</summary>
    /// <param name="user">The tab: known only here, while it is open.</param>
    /// <param name="address">Only to stop somebody who makes up visits.</param>
    public void Here(string user, string address, Arrival arrival)
    {
        var page = Pages.Contains(arrival.Page) ? arrival.Page! : "home";
        lock (_sync)
        {
            if (_visits.TryGetValue(user, out var known))
            {
                known.Here = true;
            }
            else
            {
                var hours = arrival.Hours is { } since and >= 0 and < 24 * 366 * 20 ? since : (double?)null;
                known = _visits[user] = new Visit
                {
                    Since = Now, Phone = arrival.Phone, Counts = !arrival.Again && _visitsFrom.Allows(address),
                    // (to the hour: enough to know a new visitor from one who came back, and no trace of one browser through the file)
                    Before = hours is { } h ? Unix(Now.AddHours(-h)) / 3600 * 3600 : null,
                };
            }

            Goes(known, page);
        }
    }

    /// <summary>A page of the app was opened in this tab.</summary>
    public void At(string user, string? page)
    {
        if (!Pages.Contains(page)) return;
        lock (_sync)
            if (_visits.TryGetValue(user, out var visit)) Goes(visit, page!);
    }

    private void Goes(Visit visit, string page)
    {
        visit.Page = page;
        if (page == Manage) return;
        if (visit is { Counts: true, Id: 0 })
        {
            visit.Id = ++_lastId;
            var row = new VisitRow(visit.Id, Unix(Now), visit.Before, visit.Phone);
            _stats.Later(d => d.Add(row));
        }

        if (page == Builder) visit.Built = visit.Changed = true;
        Peak();
    }

    /// <summary>The tab's last connection is gone (it may come back).</summary>
    public void Gone(string user)
    {
        lock (_sync)
            if (_visits.TryGetValue(user, out var visit)) (visit.Here, visit.Gone, visit.Changed) = (false, Now, true);
    }

    /// <summary>Somebody in this room came so far in their visit.</summary>
    private void Came(IEnumerable<string> users, StepEnum step, bool host = false)
    {
        foreach (var user in users)
        {
            if (!_visits.TryGetValue(user, out var visit) || visit.Step >= step && !(host && !visit.Hosted)) continue;
            if (visit.Step < step) visit.Step = step;
            visit.Hosted |= host;
            visit.Changed = true;
        }
    }

    // ---- Rooms and games ----

    private void Opened(Room room)
    {
        lock (_sync)
        {
            var open = _open[room.Id] = new RoomCount(++_lastId, Now, room.Practice, room.Users[0].Id);
            Came(room.Users.Select(u => u.Id), StepEnum.Room, host: true);
            Peak();
            var at = Unix(open.Since);
            if (!open.Practice) _stats.Later(d => d.AddRoom(open.Id, at));
        }
    }

    private void Closed(Room room)
    {
        lock (_sync)
        {
            if (!_open.Remove(room.Id, out var open)) return;
            Over(open.Play);
            var (seconds, most, games) = (Seconds(Now - open.Since), open.Most, open.Games);
            if (!open.Practice) _stats.Later(d => d.RoomClosed(open.Id, seconds, most, games));
        }
    }

    /// <summary>The game that is sent to this room next comes from there.</summary>
    public void ComesFrom(Room room, GameOrigin origin)
    {
        lock (_sync)
            if (_open.TryGetValue(room.Id, out var open)) open.Coming = origin;
    }

    /// <summary>Whether the game that is about to be loaded is one somebody made (so its text is wanted).</summary>
    public bool IsMade(Room room)
    {
        lock (_sync) return _open.TryGetValue(room.Id, out var open) && open.Coming?.Source is not "library" && !LeftOut(open.Coming?.Source);
    }

    /// <summary>Another game is at the table. Returns where it comes from when somebody made it.</summary>
    public MadeFrom? Loaded(Room room)
    {
        lock (_sync)
        {
            if (!_open.TryGetValue(room.Id, out var open)) return null;
            (open.From, open.Coming, open.Made, open.Notes) = (open.Coming, null, null, 0);
            if (open.From?.Source is "library" || LeftOut(open.From?.Source)) return null;
            var game = open.From?.Game is { Length: > 0 and <= 60 } same ? same : room.GameName ?? "";
            if (!open.MadeHere.TryGetValue(game, out var id))
            {
                id = ++_lastId;
                if (open.MadeHere.Count < 200) open.MadeHere[game] = id;
            }

            open.Made = id;
            return new MadeFrom(id, SourceOf(open), open.From?.Library is { } from && _library?.Now.Games.ContainsKey(from) == true ? from : null, open.From?.Chat);
        }
    }

    /// <summary>
    /// Call after every change of a room, while its gate is held: whether its game has started, ended or was begun anew.
    /// </summary>
    public void Seen(Room room)
    {
        var (users, _) = _rooms.PeopleOf(room); // (before the lock below: a room is opened and closed the other way round)
        lock (_sync)
        {
            if (!_open.TryGetValue(room.Id, out var open)) return;
            open.Most = Math.Max(open.Most, users.Length);
            var (people, bots) = Seats(room);
            var (title, library) = TitleOf(room, open);
            open.Table = (room.SavedGame == null ? null : title, WayOf(room), people, bots, room.Ended);
            if (open.Notes != room.Notes.Count) Heard(room, open, title, library);
            var play = open.Play;
            if (play != null && (!room.Started || play.Number != room.GameNumber))
            {
                Over(play);
                play = open.Play = null;
            }

            if (play == null)
            {
                if (!room.Started) return;
                play = open.Play = new PlayCount(++_lastId, room.GameNumber, Now);
                (play.People, play.Bots) = (people, bots);
                open.Games++;
                Came(users, StepEnum.Start);
                Peak();
                var row = new PlayRow(play.Id, Unix(play.Since), title, SourceOf(open), library, WayOf(room), play.People, play.Bots, open.Made);
                var id = open.Id;
                if (!LeftOut(row.Source)) _stats.Later(d => d.Add(row, id));
            }

            if (play.Ended == room.Ended) return;
            play.Ended = room.Ended;
            if (room.Ended)
            {
                (play.People, play.Bots) = (Math.Max(play.People, people), Math.Max(play.Bots, bots));
                Came(users, StepEnum.End);
            }

            // (Undo can bring a game back that had ended)
            Say(play, room.Ended ? PlayEndEnum.Finished : PlayEndEnum.Running);
        }
    }

    /// <summary>What the game told its host that didn't work. (Not what it only suspects: those are hints for who makes it.)</summary>
    private void Heard(Room room, RoomCount open, string title, string? library)
    {
        var from = open.Notes > room.Notes.Count ? 0 : open.Notes; // (another game: its notes begin anew)
        open.Notes = room.Notes.Count;
        if (_problems == null || LeftOut(open.From?.Source)) return;
        foreach (var note in room.Notes.Skip(from).Where(n => !n.Check)) _problems.Add(AppProblems.Rule, note.Text, game: title, library: library, names: room.Users.Select(u => u.Name).ToList());
    }

    /// <summary>The game is gone from the table: when it hadn't ended, it was left.</summary>
    private void Over(PlayCount? play)
    {
        if (play is { Ended: false }) Say(play, PlayEndEnum.Left);
    }

    private void Say(PlayCount play, PlayEndEnum state)
    {
        var (id, seconds, people, bots) = (play.Id, Seconds(Now - play.Since), play.People, play.Bots);
        _stats.Later(d => d.PlayIs(id, state, seconds, people, bots));
    }

    private static (int People, int Bots) Seats(Room room) =>
        (room.UserPlayerAssociations.Select(a => a.UserId).Distinct().Count(), room.Bots.Count(b => room.GetUserIdForPlayer(b.PlayerId) == null));

    private (string Title, string? Library) TitleOf(Room room, RoomCount open)
    {
        if (open.From is { Source: "library", Library: { } id } && _library?.Now.Games.GetValueOrDefault(id) is { } game) return (Short(game.Current.Title), id);
        return (Short(room.GameName is { Length: > 0 } name ? name : "Untitled game"), null);
    }

    private static string SourceOf(RoomCount open) => Sources.Contains(open.From?.Source) ? open.From!.Source! : "built";

    private static string? WayOf(Room room) =>
        room.VariantId is { } way && room.GameFile?.Variants?.FirstOrDefault(v => v.Id == way)?.Name is { Length: > 0 } name ? Short(name) : null;

    [return: NotNullIfNotNull(nameof(text))]
    private static string? Short(string? text) => text is { Length: > LongestTitle } ? text[..LongestTitle] : text;

    // ---- Learn with Sam (v0.63) ----

    /// <summary>The tutorial's page in this room says how far its host is (null: they left the chapter). It is known while the room is open, and kept when it has a number.</summary>
    /// <param name="address">Only to stop somebody who makes up people.</param>
    public void Learns(Room room, string address, LearnReport? report)
    {
        var who = report == null ? null : Learner.Of(report);
        if (who == null && report != null) return;
        lock (_sync)
        {
            if (!_open.TryGetValue(room.Id, out var open) || open.Learner == who) return; // (nothing new)
            if (who?.Chapter != open.Learner?.Chapter) open.LearnsSince = Now;
            open.Learner = who;
            if (who?.Id == null || open.KeptAs != who.Id && !_learnersFrom.Allows(address)) return;
            open.KeptAs = who.Id;
            var at = Unix(Now);
            _stats.Later(d => d.Save(who, at), 200 + who.Finished.Length);
        }
    }

    /// <summary>
    /// Who is in a chapter at this moment, the newest first: on its two pages, in a room to practise in (also when their page said nothing yet)
    /// or, in the last chapter, in a real one.
    /// </summary>
    public List<LearnsNow> LearnHere()
    {
        List<(string Room, string Host, Learner? Who, long Since)> all;
        lock (_sync)
            all = _open.Where(o => (o.Value.Practice || o.Value.Learner != null) && (!_visits.TryGetValue(o.Value.Host, out var visit) || visit.Page is Builder or Table))
                .OrderByDescending(o => o.Value.Id).Select(o => (o.Key, o.Value.Host, o.Value.Learner, Unix(o.Value.LearnsSince))).ToList();
        // (not under the lock, as in Seen)
        return all.Where(o => _rooms.GetRoomById(o.Room) is { } room && _rooms.IsHere(room, o.Host))
            .Select(o => new LearnsNow(o.Who?.Id, o.Who?.Name, o.Who?.Chapter, o.Who?.Step ?? 0, o.Who?.Steps ?? 0, o.Since)).ToList();
    }

    /// <summary>How many that are.</summary>
    public int Learning() => LearnHere().Count;

    // ---- AI chats ----

    /// <summary>An AI is answering, until this is disposed of.</summary>
    public IDisposable ChatRuns()
    {
        lock (_sync)
        {
            _chats++;
            Peak();
        }

        return new Ending(() =>
        {
            lock (_sync) _chats--;
        });
    }

    private sealed class Ending(System.Action end) : IDisposable
    {
        private System.Action? _end = end;
        public void Dispose() => Interlocked.Exchange(ref _end, null)?.Invoke();
    }

    // ---- Now ----

    /// <summary>How much is going on at this moment.</summary>
    public Moment Moment()
    {
        lock (_sync) return Count();
    }

    private Moment Count()
    {
        int people = 0, building = 0, rooms = 0, playing = 0;
        foreach (var visit in _visits.Values)
        {
            if (!visit.Here || visit.Page == Manage) continue;
            people++;
            if (visit.Page == Builder) building++;
        }

        foreach (var open in _open.Values.Where(o => !o.Practice))
        {
            rooms++;
            if (open.Play is { Ended: false }) playing++;
        }

        return new Moment(Unix(Now), people, rooms, playing, building, _chats);
    }

    /// <summary>The most at once since the last row, so a short visit is seen too.</summary>
    private void Peak()
    {
        var now = Count();
        (_mostPeople, _mostRooms, _mostPlaying, _mostBuilding, _mostChats) = (Math.Max(_mostPeople, now.People), Math.Max(_mostRooms, now.Rooms),
            Math.Max(_mostPlaying, now.Playing), Math.Max(_mostBuilding, now.Building), Math.Max(_mostChats, now.Chats));
    }

    /// <summary>The open rooms, the newest first.</summary>
    public List<OpenRoom> Rooms()
    {
        List<(string Id, OpenRoom Room)> open;
        lock (_sync)
            open = _open.Where(o => !o.Value.Practice).OrderByDescending(o => o.Value.Since).Select(o => (o.Key, new OpenRoom(o.Value.Id, o.Value.Since, o.Value.Table.Title, o.Value.Table.Way, 0,
                o.Value.Table.Seated, o.Value.Table.Bots, o.Value.Play is { Ended: false }, o.Value.Table.Ended, o.Value.Games))).ToList();
        return open.Select(o => _rooms.GetRoomById(o.Id) is { } room ? o.Room with { People = _rooms.PeopleOf(room).Here } : null).OfType<OpenRoom>().ToList();
    }

    /// <summary>The id of the room with this number (null: it is closed).</summary>
    public string? IdOf(long number)
    {
        lock (_sync) return _open.FirstOrDefault(o => o.Value.Id == number).Key;
    }

    // ---- Every minute ----

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        _stats.Start();
        using var minute = new PeriodicTimer(TimeSpan.FromMinutes(1), _clock);
        try
        {
            while (await minute.WaitForNextTickAsync(stop)) Tick();
        }
        catch (OperationCanceledException)
        {
            // The server stops
        }

        lock (_sync)
        {
            Tick();
            foreach (var open in _open.Values) if (open.Play is { Ended: false } play) Say(play, PlayEndEnum.Cut);
        }
    }

    /// <summary>One row for the minute that went by, and how far each visit has come.</summary>
    public void Tick()
    {
        lock (_sync)
        {
            Peak();
            var now = Count();
            var row = new Moment(now.At, _mostPeople, _mostRooms, _mostPlaying, _mostBuilding, _mostChats);
            (_mostPeople, _mostRooms, _mostPlaying, _mostBuilding, _mostChats) = (now.People, now.Rooms, now.Playing, now.Building, now.Chats);
            _stats.Later(d => d.Add(row));

            foreach (var (user, visit) in _visits)
            {
                if (visit.Id != 0 && (visit.Here || visit.Changed))
                {
                    var (id, step, hosted, built, seconds) = (visit.Id, visit.Step, visit.Hosted, visit.Built, Seconds((visit.Here ? Now : visit.Gone) - visit.Since));
                    _stats.Later(d => d.Visit(id, step, hosted, built, seconds));
                    visit.Changed = false;
                }

                if (!visit.Here && Now - visit.Gone > SameVisit) _visits.Remove(user); // (allowed while going through it, since .NET Core 3)
            }
        }
    }
}

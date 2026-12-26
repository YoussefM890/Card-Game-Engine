namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>What happened to a seat during a game (v0.58), as the trigger "A seat changes hands" tells rules.</summary>
public enum SeatChangeEnum
{
    /// <summary>The player left (or didn't come back after losing the connection).</summary>
    Left = 0,

    /// <summary>A person sits there again: the same one, or somebody else.</summary>
    Back = 1,

    /// <summary>A bot plays on for the player who left.</summary>
    Bot = 2,
}

/// <param name="ByBot">A bot plays it until they come back.</param>
public sealed record KeptSeat(int PlayerId, string UserId, string Name, bool ByBot);

/// <summary>
/// v0.58: what the app itself tells the others at the table, in every game: a bot plays on, or a person sits down.
/// (Whom the table waits for stands there by itself, see <see cref="KeptSeats.All"/>.)
/// </summary>
/// <param name="UserId">Whom it is about: they aren't told.</param>
/// <param name="Again">The person sat there before.</param>
public sealed record SeatNews(int PlayerId, SeatChangeEnum What, string UserId, string Name, bool Again = false)
{
    public string Text(string seat) => What == SeatChangeEnum.Bot ? $"A bot plays {seat} until {Name} is back."
        : Again ? $"{Name} is back and plays {seat} again."
        : $"{Name} plays {seat} now.";
}

/// <summary>
/// v0.58: the seats of players who left during a game. Each is kept for them: the game waits at it, the host may let a
/// bot play on, and when they come back it is theirs again. What happened is told to the rules in order, once they are
/// free to run (<see cref="Changes"/>). Safe to use from any thread: people leave while a game is being played.
/// </summary>
public sealed class KeptSeats
{
    private readonly object _sync = new();
    private readonly List<KeptSeat> _seats = new();
    private readonly Queue<(int PlayerId, SeatChangeEnum What)> _changes = new();
    private readonly Queue<SeatNews> _news = new();

    public List<KeptSeat> All
    {
        get { lock (_sync) return _seats.ToList(); }
    }

    public KeptSeat? Of(int playerId) => All.FirstOrDefault(s => s.PlayerId == playerId);

    public KeptSeat? For(string userId) => All.FirstOrDefault(s => s.UserId == userId);

    /// <summary>The next thing the rules haven't been told; null: nothing.</summary>
    public (int PlayerId, SeatChangeEnum What)? NextChange()
    {
        lock (_sync) return _changes.TryDequeue(out var change) ? change : null;
    }

    /// <summary>The next thing the others at the table haven't been told; null: nothing.</summary>
    public SeatNews? NextNews()
    {
        lock (_sync) return _news.TryDequeue(out var news) ? news : null;
    }

    public void Left(int playerId, User user)
    {
        lock (_sync)
        {
            _seats.RemoveAll(s => s.PlayerId == playerId || s.UserId == user.Id);
            _seats.Add(new KeptSeat(playerId, user.Id, user.Name, false));
            _changes.Enqueue((playerId, SeatChangeEnum.Left));
        }
    }

    public void PlayedByBot(int playerId)
    {
        lock (_sync)
        {
            var at = _seats.FindIndex(s => s.PlayerId == playerId);
            if (at < 0 || _seats[at].ByBot) return;
            _seats[at] = _seats[at] with { ByBot = true };
            _changes.Enqueue((playerId, SeatChangeEnum.Bot));
            _news.Enqueue(new SeatNews(playerId, SeatChangeEnum.Bot, _seats[at].UserId, _seats[at].Name));
        }
    }

    /// <summary>The bot that played on was taken away: the game waits for the player again.</summary>
    public void BotGone(int playerId)
    {
        lock (_sync)
        {
            var at = _seats.FindIndex(s => s.PlayerId == playerId);
            if (at >= 0) _seats[at] = _seats[at] with { ByBot = false };
        }
    }

    /// <summary>A person sits in the seat: it is kept for nobody any more.</summary>
    /// <param name="playing">A game is being played, so the others are told who plays the seat now.</param>
    public void Taken(int playerId, User? user, bool playing)
    {
        lock (_sync)
        {
            var kept = _seats.Find(s => s.PlayerId == playerId);
            _seats.RemoveAll(s => s.PlayerId == playerId);
            if (kept != null) _changes.Enqueue((playerId, SeatChangeEnum.Back));
            if (playing && user != null) _news.Enqueue(new SeatNews(playerId, SeatChangeEnum.Back, user.Id, user.Name, kept?.UserId == user.Id));
        }
    }

    /// <summary>
    /// A new game starts: a seat a bot plays on stays the player's to come back to; one that is simply empty now was
    /// left empty by the host.
    /// </summary>
    public void GameStarts()
    {
        lock (_sync)
        {
            _seats.RemoveAll(s => !s.ByBot);
            _changes.Clear();
            _news.Clear();
        }
    }

    /// <summary>Another game, or other players: seats that are gone are kept for nobody.</summary>
    public void Only(IEnumerable<int> playerIds)
    {
        var there = playerIds.ToHashSet();
        lock (_sync)
        {
            _seats.RemoveAll(s => !there.Contains(s.PlayerId));
            _changes.Clear();
            _news.Clear();
        }
    }
}
